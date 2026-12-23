import { expect, test } from 'vitest';
import { callbackUrl, readConnectRequest } from './connectRequest';

const SEARCH = '?port=50123&state=s1&challenge=c1&device=My%20PC';

test('reads the request of the tray app and answers only to this computer', () => {
  const request = readConnectRequest('/connect/', SEARCH);
  expect(request).toEqual({ port: 50123, state: 's1', challenge: 'c1', device: 'My PC' });
  expect(callbackUrl(request!, { code: 'a b' })).toBe('http://127.0.0.1:50123/callback?code=a+b&state=s1');
});

test('ignores other pages and broken requests', () => {
  expect(readConnectRequest('/app', SEARCH)).toBeNull();
  expect(readConnectRequest('/connect', '')).toBeNull();
  expect(readConnectRequest('/connect', SEARCH.replace('50123', '80@evil.test'))).toBeNull();
});
