import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it } from 'vitest';
import { errorReply, mockApi, projectDetail } from '../test/helpers';
import { TeamChatPanel } from './TeamChatPanel';

const message = (text: string) => ({
  id: text,
  projectId: 'p1',
  projectName: 'Shop',
  authorEmail: 'ann@example.test',
  authorName: 'Ann Dev',
  text,
  createdAtUtc: '2026-01-01T00:00:00Z',
  mentions: [] as { start: number; length: number; emails: string[] }[],
});

const panel = (refreshKey: string) => <TeamChatPanel token="session" projectId="p1" refreshKey={refreshKey} />;

it('sends with Enter, keeps the text when sending fails, and reloads on a live message', async () => {
  const stored = [message('First')];
  let fail = true;
  const calls = mockApi({
    'GET /api/projects/p1/messages': () => stored,
    'POST /api/projects/p1/messages': ({ text }: { text: string }) => {
      if (fail) return errorReply(500);
      stored.push(message(text));
      return stored.at(-1);
    },
  });
  const { rerender } = render(panel('a'));
  await screen.findByText('First');
  const box = screen.getByLabelText<HTMLTextAreaElement>('Message');

  await userEvent.type(box, 'Hello{Shift>}{Enter}{/Shift}team{Enter}');
  await screen.findByRole('alert');
  expect(box.value).toBe('Hello\nteam');

  fail = false;
  await userEvent.type(box, '{Enter}');
  await waitFor(() => expect(box.value).toBe(''));
  expect(calls.filter((c) => c.route.startsWith('POST')).at(-1)?.body).toEqual({ text: 'Hello\nteam' });
  expect(screen.getByRole('log').textContent).toContain('Hello');

  stored.push(message('From Bob'));
  rerender(panel('b'));
  await screen.findByText('From Bob');
});

it('offers the members after an @, writes the chosen name, and highlights mentions', async () => {
  const calls = mockApi({
    'GET /api/projects/p1/messages': [
      { ...message('Ask @Ann Dev first'), mentions: [{ start: 4, length: 8, emails: ['ann@example.test'] }] },
    ],
    'GET /api/projects/p1': projectDetail(),
    'POST /api/projects/p1/messages': ({ text }: { text: string }) => message(text),
  });
  render(panel('a'));
  expect((await screen.findByText('@Ann Dev')).tagName).toBe('STRONG');
  const box = screen.getByLabelText<HTMLTextAreaElement>('Message');

  await userEvent.type(box, 'Hi @');
  expect(await screen.findAllByRole('option')).toHaveLength(2);
  await userEvent.type(box, '{Escape}');
  expect(screen.queryByRole('listbox')).toBeNull();

  await userEvent.type(box, 'dev');
  await userEvent.click(await screen.findByRole('option', { name: /Ann Dev/ }));
  expect(box.value).toBe('Hi @Ann Dev ');
  await userEvent.type(box, '@own{Enter}');
  expect(box.value).toBe('Hi @Ann Dev @Owner One ');
  await userEvent.type(box, 'mail me@');
  expect(screen.queryByRole('listbox')).toBeNull();

  await userEvent.type(box, '{Enter}');
  await waitFor(() => expect(box.value).toBe(''));
  expect(calls.find((c) => c.route.startsWith('POST'))?.body).toEqual({ text: 'Hi @Ann Dev @Owner One mail me@' });
});
