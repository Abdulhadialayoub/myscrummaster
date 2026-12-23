import { afterEach, expect, it, vi } from 'vitest';

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.resetModules();
});

async function requestedUrl() {
  const fetchMock = vi.fn().mockResolvedValue(new Response('{}'));
  vi.stubGlobal('fetch', fetchMock);
  const { api } = await import('./api');
  await api.getMe('token');
  return fetchMock.mock.calls[0][0];
}

it('sends requests to the same site when no API address is set', async () => {
  vi.stubEnv('VITE_API_URL', '');
  expect(await requestedUrl()).toBe('/api/auth/me');
});

it('sends requests to the API address when the website is hosted elsewhere', async () => {
  vi.stubEnv('VITE_API_URL', 'https://api.example.com/');
  expect(await requestedUrl()).toBe('https://api.example.com/api/auth/me');
  expect((await import('./serverUrl')).serverOrigin).toBe('https://api.example.com');
});
