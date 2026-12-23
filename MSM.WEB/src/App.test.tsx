import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import App from './App';
import { TAB_STORAGE_KEY, TOKEN_STORAGE_KEY } from './lib/navigation';
import type { BrainHubCallbacks } from './lib/signalr';
import { developer, errorReply, mockApi, planItem, project, projectDetail, user } from './test/helpers';

let hub: BrainHubCallbacks;
vi.mock('./lib/signalr', () => ({
  createBrainHubConnection: (_token: string, _repo: string, callbacks: BrainHubCallbacks) => {
    hub = callbacks;
    return { start: async () => undefined, invoke: async () => undefined, stop: async () => undefined };
  },
}));

const routes = {
  'GET /api/auth/me': user,
  'GET /api/auth/tokens': [],
  'GET /api/projects': [project],
  'GET /api/projects/p1': projectDetail(),
  'GET /api/projects/p1/plan': [planItem({ title: 'Login page' })],
  'GET /api/brain/activity': { generatedAtUtc: '', activeDevelopers: [developer('Ann', ['src/Auth.cs'])] },
  'POST /api/brain/context': { repositoryName: 'shop', query: '', relevantActiveWork: [], historicalContext: [] },
};

describe('App session', () => {
  beforeEach(() => {
    localStorage.setItem(TOKEN_STORAGE_KEY, 'session');
    history.replaceState(null, '', '/app');
  });

  it('signs out when the session has expired', async () => {
    mockApi({ 'GET /api/auth/me': () => errorReply(401) });
    render(<App />);
    await waitFor(() => expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull());
    expect(location.pathname).toBe('/');
  });

  it('keeps the session while the server is down and recovers with Try Again', async () => {
    let down = true;
    mockApi({ ...routes, 'GET /api/auth/me': () => (down ? errorReply(503) : user) });
    render(<App />);
    const retry = await screen.findByRole('button', { name: 'Try Again' });
    expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBe('session');

    down = false;
    await userEvent.click(retry);
    expect((await screen.findAllByText('Login page')).length).toBeGreaterThan(0);
  });

  it('opens the tab that was open before a reload', async () => {
    localStorage.setItem(TAB_STORAGE_KEY, 'plan');
    mockApi(routes);
    render(<App />);
    expect(await screen.findByRole('button', { name: 'Import Markdown' })).toBeTruthy();
  });

  it('shows live plan changes and warns about a new conflict without a reload', async () => {
    mockApi(routes);
    render(<App />);
    await screen.findAllByText('Login page');

    act(() => hub.onPlanItemUpdated(planItem({ title: 'Live task' })));
    act(() => hub.onPlanItemUpdated(planItem({ title: 'Other project task', projectId: 'p2' })));
    expect(screen.getAllByText('Live task').length).toBeGreaterThan(0);
    expect(screen.queryByText('Other project task')).toBeNull();

    act(() => hub.onActivityUpdated(developer('Bob', ['src/Auth.cs'])));
    expect(await screen.findByText('Live conflict detected: src/Auth.cs')).toBeTruthy();
  });
});
