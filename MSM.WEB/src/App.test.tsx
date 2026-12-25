import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import App from './App';
import { TAB_STORAGE_KEY, TOKEN_STORAGE_KEY } from './lib/navigation';
import type { TeamHubCallbacks } from './lib/signalr';
import { developer, errorReply, mockApi, planItem, project, projectDetail, user } from './test/helpers';

let hub: TeamHubCallbacks;
let startHub: () => Promise<void>;
vi.mock('./lib/signalr', () => ({
  createTeamHubConnection: (_token: string, _repo: string, callbacks: TeamHubCallbacks) => {
    hub = callbacks;
    return { start: () => startHub(), invoke: async () => undefined, stop: async () => undefined };
  },
}));

const routes = {
  'GET /api/auth/me': user,
  'GET /api/auth/tokens': [],
  'GET /api/projects': [project],
  'GET /api/projects/p1': projectDetail(),
  'GET /api/projects/p1/plan': [planItem({ title: 'Login page' })],
  'GET /api/team/activity': { generatedAtUtc: '', activeDevelopers: [developer('Ann', ['src/Auth.cs'])] },
  'POST /api/team/context': { repositoryName: 'shop', query: '', relevantActiveWork: [], historicalContext: [] },
};

describe('App session', () => {
  beforeEach(() => {
    startHub = async () => undefined;
    localStorage.setItem(TOKEN_STORAGE_KEY, 'session');
    history.replaceState(null, '', '/app');
  });

  it('signs out when the session has expired', async () => {
    mockApi({ 'GET /api/auth/me': () => errorReply(401) });
    render(<App />);
    await waitFor(() => expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull());
    expect(location.pathname).toBe('/');
  });

  it('tells a person at once that their account was disabled', async () => {
    let disabled = false;
    mockApi({
      ...routes,
      'GET /api/auth/me': () => (disabled ? errorReply(401, { errorCode: 'AUTH_ACCOUNT_DISABLED' }) : user),
    });
    render(<App />);
    await screen.findAllByText('Login page');

    disabled = true;
    startHub = async () => {
      throw new Error('Failed to complete negotiation with the server');
    };
    act(() => hub.onStateChange('disconnected'));
    expect((await screen.findByRole('alert')).textContent).toBe(
      'This account has been disabled. Contact your administrator.'
    );
    expect(localStorage.getItem(TOKEN_STORAGE_KEY)).toBeNull();
    expect(location.pathname).toBe('/login');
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

  it('says when live updates stop, and loads the missed changes after it connects again', async () => {
    let title = 'Login page';
    mockApi({ ...routes, 'GET /api/projects/p1/plan': () => [planItem({ title })] });
    render(<App />);
    await screen.findAllByText('Login page');
    expect(screen.queryByText('Connecting to the server again...')).toBeNull();

    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let attempts = 0;
      startHub = async () => {
        if (++attempts === 1) throw new Error('still down');
      };
      act(() => hub.onStateChange('disconnected'));
      expect(await screen.findByText('Connecting to the server again...')).toBeTruthy();

      title = 'Missed task';
      await act(() => vi.advanceTimersByTimeAsync(5000));
      expect((await screen.findAllByText('Missed task')).length).toBeGreaterThan(0);
      expect(attempts).toBe(2);
      expect(screen.queryByText('Connecting to the server again...')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('opens the tab that was open before a reload', async () => {
    localStorage.setItem(TAB_STORAGE_KEY, 'plan');
    mockApi(routes);
    render(<App />);
    expect(await screen.findByRole('button', { name: 'Import Markdown' })).toBeTruthy();
  });

  it('gives the Super Admin only the admin page and no project data', async () => {
    localStorage.setItem(TAB_STORAGE_KEY, 'plan');
    const calls = mockApi({
      'GET /api/auth/me': { ...user, role: 'Admin' },
      'GET /api/admin/overview': {
        totalUsers: 0, adminCount: 1, totalProjects: 0, activeLiveDevelopers: 0, users: [], projects: [],
      },
    });
    render(<App />);
    expect(await screen.findByText('Users (0)')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /Project Plan|Live Team Radar|Tokens/ })).toBeNull();
    expect(calls.some((c) => c.route.includes('/api/projects'))).toBe(false);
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
