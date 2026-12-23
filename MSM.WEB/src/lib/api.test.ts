import { describe, expect, it, vi } from 'vitest';
import { errorReply, mockApi } from '../test/helpers';
import { api } from './api';

const failWith = (status: number, body?: unknown) => {
  mockApi({ 'GET /api/projects': () => errorReply(status, body) });
  return expect(api.listProjects('session')).rejects;
};

describe('api requests', () => {
  it('sends the session token and JSON body', async () => {
    const calls = mockApi({ 'POST /api/projects/join': { id: 'p1' } });
    await api.joinProjectByCode('session', 'MSM-TEST-CODE');
    expect(calls).toEqual([
      { route: 'POST /api/projects/join', body: { inviteCode: 'MSM-TEST-CODE' }, authorization: 'Bearer session' },
    ]);
  });

  it('accepts an empty success response', async () => {
    mockApi({ 'DELETE /api/projects/p1': undefined });
    await expect(api.deleteProject('session', 'p1')).resolves.toBeUndefined();
  });

  it('turns a known error code into a clear message', () =>
    failWith(409, { errorCode: 'PROJECT_REPOSITORY_TAKEN', detail: 'raw server text' }).toMatchObject({
      status: 409,
      errorCode: 'PROJECT_REPOSITORY_TAKEN',
      message: expect.stringContaining('already linked to another project'),
    }));

  it('shows the first field message of a validation error', () =>
    failWith(400, {
      errorCode: 'VALIDATION_ERROR',
      title: 'Invalid',
      errors: { Name: ['Name is too short.'] },
    }).toMatchObject({ message: 'Name is too short.' }));

  it.each([
    [403, 'permission'],
    [429, 'Too many requests'],
    [500, 'Unable to reach the server'],
    [503, 'currently unavailable'],
  ])('explains an empty HTTP %i response', (status, text) =>
    failWith(status).toMatchObject({ message: expect.stringContaining(text) })
  );

  it('explains a lost connection', async () => {
    vi.stubGlobal('fetch', () => Promise.reject(new TypeError('Failed to fetch')));
    await expect(api.listProjects('session')).rejects.toMatchObject({ status: 0, errorCode: 'NETWORK_ERROR' });
  });
});
