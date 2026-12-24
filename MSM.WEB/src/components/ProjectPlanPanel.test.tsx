import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { errorReply, mockApi, planItem, projectDetail } from '../test/helpers';
import { ProjectPlanPanel } from './ProjectPlanPanel';

const login = planItem({ title: 'Login page' });

function renderPlan(routes: Parameters<typeof mockApi>[0] = {}) {
  const calls = mockApi({ 'GET /api/projects/p1': projectDetail(), ...routes });
  const onRefresh = vi.fn();
  const onNotify = vi.fn();
  render(
    <ProjectPlanPanel
      token="session"
      projectId="p1"
      items={[login, planItem({ title: 'Invoice PDF' })]}
      onRefresh={onRefresh}
      messagesKey=""
      onNotify={onNotify}
    />
  );
  return { calls, onRefresh, onNotify };
}

/** The board column that currently shows the card. */
const columnOf = (title: string) =>
  ['To Do', 'In Progress', 'In Review', 'Done'].find((label) =>
    screen
      .getAllByText(label)
      .some((el) => el.parentElement?.parentElement?.contains(screen.getByText(title)))
  );

function drag(title: string, columnLabel: string) {
  const dataTransfer = { getData: () => title, setData: () => undefined };
  fireEvent.dragStart(screen.getByText(title), { dataTransfer });
  fireEvent.drop(screen.getAllByText(columnLabel).at(-1)!, { dataTransfer });
}

describe('ProjectPlanPanel', () => {
  it('saves a dragged card in its new column', async () => {
    const { calls, onRefresh } = renderPlan({ 'PATCH /api/projects/p1/plan/Login page': login });
    expect(columnOf('Login page')).toBe('To Do');
    drag('Login page', 'In Progress');
    expect(columnOf('Login page')).toBe('In Progress');
    await waitFor(() => expect(onRefresh).toHaveBeenCalled());
    expect(calls.at(-1)?.body).toEqual({ status: 1 });
  });

  it('puts the card back when saving fails', async () => {
    const { onNotify } = renderPlan({
      'PATCH /api/projects/p1/plan/Login page': () => errorReply(403, { errorCode: 'PROJECT_ACCESS_DENIED' }),
    });
    drag('Login page', 'Done');
    await waitFor(() => expect(onNotify).toHaveBeenCalledWith(expect.stringContaining('permission'), 'error'));
    expect(columnOf('Login page')).toBe('To Do');
  });

  it('filters cards by search', async () => {
    renderPlan();
    await userEvent.type(screen.getByPlaceholderText(/search/i), 'invoice');
    expect(screen.queryByText('Login page')).toBeNull();
    expect(screen.getByText('Invoice PDF')).toBeTruthy();
  });

  it('tidies an uploaded plan, and gives the original text back', async () => {
    renderPlan();
    await userEvent.click(screen.getByRole('button', { name: 'Import Markdown' }));
    const original = 'Intro text\n## Phase 1\n1. Order API (High)';
    await userEvent.upload(document.querySelector<HTMLInputElement>('input[type=file]')!, new File([original], 'plan.md'));
    const editor = screen.getByPlaceholderText<HTMLTextAreaElement>(/Milestone: Login/);
    await waitFor(() => expect(editor.value).toBe('## Milestone: Phase 1\n- [ ] [High] Order API'));
    expect(screen.getByText('Intro text')).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Undo' }));
    expect(editor.value).toBe(original);
  });

  it('imports a Markdown plan and closes the drawer', async () => {
    const { calls, onRefresh } = renderPlan({ 'POST /api/projects/p1/plan/import-markdown': [login] });
    await userEvent.click(screen.getByRole('button', { name: 'Import Markdown' }));
    fireEvent.change(screen.getByPlaceholderText(/Milestone: Login/), { target: { value: '- [ ] Login page' } });
    await userEvent.click(screen.getByRole('button', { name: 'Sync 1 Task to Plan' }));

    expect(await screen.findByText('Synced 1 task from Markdown plan.')).toBeTruthy();
    expect(calls.at(-1)?.body).toEqual({ markdown: '- [ ] Login page' });
    expect(onRefresh).toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).toBeNull();
  });
});
