import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import type { ProjectDiagramDto } from '../lib/types';
import { mockApi, planItem } from '../test/helpers';
import { ProjectMapTabs } from './ProjectMapTabs';

// jsdom cannot measure text, which Mermaid needs to draw.
vi.mock('mermaid', () => ({
  default: {
    initialize: () => undefined,
    render: async (_: string, source: string) => ({ svg: `<svg><text>${source.split(': ')[1]}</text></svg>` }),
  },
}));

it('adds a diagram, shows the status of its tasks, and deletes it after a second click', async () => {
  let stored: ProjectDiagramDto[] = [];
  const calls = mockApi({
    'GET /api/projects/p1/diagrams': () => stored,
    'POST /api/projects/p1/diagrams': (body: Pick<ProjectDiagramDto, 'title' | 'kind' | 'source'>) => {
      stored = [{ ...body, id: 'd1', projectId: 'p1', updatedAtUtc: '2026-01-01T00:00:00Z' }];
      return stored[0];
    },
    'DELETE /api/projects/p1/diagrams/d1': () => {
      stored = [];
    },
  });
  render(
    <ProjectMapTabs
      token="session"
      refreshKey="a"
      onNotify={() => undefined}
      projectId="p1"
      items={[planItem({ title: 'Pay the order', status: 1 })]}
      developers={[]}
      onOpenPlan={() => undefined}
    />
  );

  await userEvent.click(screen.getByRole('button', { name: 'Sequence' }));
  await screen.findByText('No Sequence diagrams yet');
  await userEvent.click(screen.getByRole('button', { name: 'New Diagram' }));
  await userEvent.type(screen.getByLabelText('Name'), 'Checkout');
  const text = screen.getByLabelText('Diagram text (Mermaid)');
  await userEvent.clear(text);
  await userEvent.type(text, 'sequenceDiagram A->>B: Pay the order');
  await userEvent.click(screen.getByRole('button', { name: 'Save Diagram' }));

  await screen.findByRole('heading', { name: 'Checkout' });
  expect(calls.find((c) => c.route.startsWith('POST'))?.body).toEqual({
    title: 'Checkout',
    kind: 1,
    source: 'sequenceDiagram A->>B: Pay the order',
  });
  await userEvent.click(await screen.findByRole('button', { name: /Pay the order\s*In Progress/ }));
  await screen.findByText('Edit in Project Plan');
  await userEvent.keyboard('{Escape}');

  await userEvent.click(screen.getByRole('button', { name: 'Delete Checkout' }));
  expect(stored).toHaveLength(1);
  await userEvent.click(screen.getByRole('button', { name: 'Delete diagram' }));
  await waitFor(() => expect(screen.queryByRole('heading', { name: 'Checkout' })).toBeNull());
});
