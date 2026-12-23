/** Sent by the tray app when it opens the browser to sign in. */
export interface ConnectRequest {
  port: number;
  state: string;
  challenge: string;
  device: string;
}

/** Null unless the page is /connect with everything the tray app sends. */
export function readConnectRequest(pathname: string, search: string): ConnectRequest | null {
  if (pathname.toLowerCase().replace(/\/+$/, '') !== '/connect') return null;
  const query = new URLSearchParams(search);
  const port = Number(query.get('port'));
  const state = query.get('state') ?? '';
  const challenge = query.get('challenge') ?? '';
  const device = (query.get('device') ?? '').trim().slice(0, 80);
  if (!Number.isInteger(port) || port < 1024 || port > 65535 || !state || !challenge || !device) return null;
  return { port, state, challenge, device };
}

/** The answer only ever goes to this computer. */
export function callbackUrl(request: ConnectRequest, answer: { code: string } | { error: string }): string {
  return `http://127.0.0.1:${request.port}/callback?${new URLSearchParams({ ...answer, state: request.state })}`;
}
