import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { errorReply, mockApi, project, projectDetail, user } from '../test/helpers';
import { ProjectsPanel } from './ProjectsPanel';

const projects = [project];

async function renderProjects(role: string, routes: Parameters<typeof mockApi>[0] = {}) {
  const calls = mockApi({ 'GET /api/projects/p1': projectDetail(role), ...routes });
  const onProjectsChanged = vi.fn();
  render(
    <ProjectsPanel
      token="session"
      user={role === 'Owner' ? user : { ...user, id: 'u2', email: 'ann@example.test' }}
      projects={projects}
      selectedProjectId="p1"
      onSelectProject={() => undefined}
      onProjectsChanged={onProjectsChanged}
    />
  );
  await screen.findByText('Ann Dev');
  return { calls, onProjectsChanged };
}

const button = (name: string | RegExp) => screen.queryByRole('button', { name });

describe('ProjectsPanel', () => {
  it.each([
    ['Owner', true, true],
    ['Maintainer', true, false],
    ['Member', false, false],
  ])('%s: can manage members %s, can delete the project %s', async (role, manage, remove) => {
    await renderProjects(role);
    expect(Boolean(button('Add Member'))).toBe(manage);
    expect(Boolean(button('Remove Ann Dev'))).toBe(manage);
    expect(Boolean(button('Delete Project'))).toBe(remove);
    expect(button('Remove Owner One')).toBeNull();
  });

  it('removes a member only after confirmation', async () => {
    const { calls } = await renderProjects('Owner', { 'DELETE /api/projects/p1/members/m2': undefined });
    await userEvent.click(button('Remove Ann Dev')!);
    await userEvent.click(button('Cancel')!);
    await userEvent.click(button('Remove Ann Dev')!);
    expect(calls.some((c) => c.route.startsWith('DELETE'))).toBe(false);
    await userEvent.click(button('Remove')!);
    expect(calls.map((c) => c.route)).toContain('DELETE /api/projects/p1/members/m2');
  });

  it('leaves the project after confirmation', async () => {
    const { calls, onProjectsChanged } = await renderProjects('Member', { 'DELETE /api/projects/p1/members/m2': undefined });
    await userEvent.click(button('Leave Project')!);
    expect(calls.some((c) => c.route.startsWith('DELETE'))).toBe(false);
    await userEvent.click(button('Leave')!);
    await waitFor(() => expect(onProjectsChanged).toHaveBeenCalledWith());
    expect(calls.map((c) => c.route)).toContain('DELETE /api/projects/p1/members/m2');
  });

  it('does not let the only Owner leave', async () => {
    await renderProjects('Owner');
    expect((button('Leave Project') as HTMLButtonElement).disabled).toBe(true);
  });

  it('deletes the project only after confirmation', async () => {
    const { calls, onProjectsChanged } = await renderProjects('Owner', { 'DELETE /api/projects/p1': undefined });
    await userEvent.click(button('Delete Project')!);
    expect(calls.some((c) => c.route.startsWith('DELETE'))).toBe(false);
    await userEvent.click(button('Delete Permanently')!);
    await waitFor(() => expect(onProjectsChanged).toHaveBeenCalledWith());
  });

  it('joins with a code, and keeps the drawer open when the code is wrong', async () => {
    let attempts = 0;
    const { onProjectsChanged } = await renderProjects('Owner', {
      'POST /api/projects/join': () =>
        ++attempts === 1
          ? errorReply(404, { errorCode: 'PROJECT_INVALID_INVITE_CODE' })
          : { ...projectDetail('Member'), id: 'p2', name: 'Second' },
    });
    await userEvent.click(button('Join with Invite Code')!);
    await userEvent.type(screen.getByPlaceholderText('MSM-XXXX-XXXX'), 'MSM-TEST-CODE');
    await userEvent.click(button('Join Project')!);
    expect(await screen.findByText('The invite code is invalid or has expired.')).toBeTruthy();

    await userEvent.click(button('Join Project')!);
    expect(await screen.findByText("Joined project 'Second'.")).toBeTruthy();
    expect(onProjectsChanged).toHaveBeenCalledWith('p2');
    expect(screen.queryByRole('dialog')).toBeNull();
  });
});
