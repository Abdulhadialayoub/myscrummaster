import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import type { AdminUserSummaryDto } from '../lib/types';
import { errorReply, mockApi } from '../test/helpers';
import { AdminPanel } from './AdminPanel';

const account = (n: number, changes: Partial<AdminUserSummaryDto> = {}): AdminUserSummaryDto => ({
  id: `u${n}`,
  email: `user${n}@example.test`,
  displayName: `User ${n}`,
  role: 'Developer',
  hasPassword: true,
  projectCount: 0,
  createdAtUtc: '2026-01-01T12:00:00Z',
  lastSeenAtUtc: '2026-01-01T00:00:00Z',
  disabledAtUtc: null,
  ...changes,
});

async function renderPanel(routes: Parameters<typeof mockApi>[0] = {}) {
  const users = [
    account(1, { role: 'Admin' }),
    account(2, { disabledAtUtc: '2026-01-02T00:00:00Z' }),
    ...Array.from({ length: 9 }, (_, i) => account(i + 3)),
    account(12, { createdAtUtc: '2026-01-05T12:00:00Z' }),
  ];
  const overview = { totalUsers: 12, adminCount: 1, totalProjects: 0, activeLiveDevelopers: 0, users, projects: [] };
  const calls = mockApi({
    'GET /api/admin/overview': overview,
    'GET /api/admin/activity-retention': { hours: 72 },
    ...routes,
  });
  const onNotify = vi.fn();
  render(<AdminPanel token="session" currentUserId="u1" onNotify={onNotify} />);
  await screen.findByRole('button', { name: 'Delete User 3' });
  return { calls, onNotify };
}

const click = (name: string) => userEvent.click(screen.getByRole('button', { name }));

it('pages the users and shows how many there are', async () => {
  await renderPanel();
  expect(screen.getByText('Showing 1–10 of 12 users')).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Delete User 12' })).toBeNull();
  await userEvent.click(within(screen.getByRole('navigation', { name: 'User pages' })).getByRole('button', { name: 'Next' }));
  expect(screen.getByText('Showing 11–12 of 12 users')).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Delete User 12' })).toBeTruthy();

  await userEvent.type(screen.getByLabelText('Search users'), 'user3@');
  expect(screen.getByText('Showing 1–1 of 1 user')).toBeTruthy();
});

it('asks before disabling, enables directly, and offers nothing on your own account', async () => {
  const { calls } = await renderPanel({
    'PATCH /api/admin/users/u3/status': account(3),
    'PATCH /api/admin/users/u2/status': account(2),
  });
  expect(screen.queryByRole('button', { name: 'Disable User 1' })).toBeNull();
  expect(screen.queryByRole('button', { name: 'Delete User 1' })).toBeNull();

  await click('Disable User 3');
  expect(calls.some((c) => c.route.startsWith('PATCH'))).toBe(false);
  await click('Disable User');
  await waitFor(() => expect(calls.find((c) => c.route.endsWith('u3/status'))?.body).toEqual({ disabled: true }));

  await click('Enable User 2');
  await waitFor(() => expect(calls.find((c) => c.route.endsWith('u2/status'))?.body).toEqual({ disabled: false }));
});

it('explains why a project owner cannot be deleted', async () => {
  const { onNotify } = await renderPanel({
    'DELETE /api/admin/users/u3': () => errorReply(409, { errorCode: 'USER_OWNS_PROJECT' }),
  });
  await click('Delete User 3');
  await click('Delete User');
  await waitFor(() => expect(onNotify).toHaveBeenCalledWith(expect.stringContaining('only owner'), 'error'));
});

it('shows the temporary password of a new user', async () => {
  const temporaryPassword = 'shown-once';
  const { calls } = await renderPanel({
    'POST /api/admin/users': { user: account(20), temporaryPassword },
  });
  await click('Add User');
  await userEvent.type(screen.getByLabelText('Email'), 'user20@example.test');
  await click('Create User');
  expect(await screen.findByText(temporaryPassword)).toBeTruthy();
  expect(calls.find((c) => c.route === 'POST /api/admin/users')?.body).toEqual({
    email: 'user20@example.test',
    displayName: '',
    role: 'Developer',
  });
});

it('logs how many accounts were created each day and the total up to that day', async () => {
  await renderPanel();
  const log = within(screen.getByRole('region', { name: 'Sign-up Log' }));
  const headings = log.getAllByRole('heading', { level: 3 }).map((h) => h.parentElement?.textContent);
  expect(headings).toEqual(['Jan 05, 20261 new · 12 total', 'Jan 01, 202611 new · 11 total']);
  expect(log.getAllByRole('listitem')).toHaveLength(10);
  await userEvent.click(log.getByRole('button', { name: 'Next' }));
  expect(log.getAllByRole('listitem')).toHaveLength(2);

  await userEvent.type(log.getByLabelText('Search sign-ups'), 'jan 05');
  expect(log.getAllByRole('listitem')).toHaveLength(1);
  expect(log.getByText('User 12')).toBeTruthy();
});

it('asks before keeping activity for a shorter time, and saves a longer time directly', async () => {
  const { calls } = await renderPanel({ 'PUT /api/admin/activity-retention': { hours: 168 } });
  const saves = () => calls.filter((c) => c.route.startsWith('PUT')).map((c) => c.body);
  const choose = async (name: string) => {
    await userEvent.click(await screen.findByLabelText('Keep activity for'));
    await userEvent.click(screen.getByRole('option', { name }));
  };

  await choose('24 hours');
  expect(saves()).toEqual([]);
  await click('Cancel');

  await choose('7 days');
  await waitFor(() => expect(saves()).toEqual([{ hours: 168 }]));

  await choose('24 hours');
  await click('Delete Old Activity');
  await waitFor(() => expect(saves()).toEqual([{ hours: 168 }, { hours: 24 }]));
});

it('deletes old activity now only after confirmation', async () => {
  const { calls, onNotify } = await renderPanel({ 'POST /api/admin/activity-cleanup': { deleted: 4 } });
  await userEvent.click(await screen.findByRole('button', { name: 'Clean Up Now' }));
  expect(calls.some((c) => c.route.startsWith('POST'))).toBe(false);
  await click('Delete Now');
  await waitFor(() => expect(onNotify).toHaveBeenCalledWith('Old activity deleted: 4.', 'success'));
});
