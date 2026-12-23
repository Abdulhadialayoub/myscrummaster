/** Set only when the website is hosted apart from the API. Empty means the API is on the same address. */
export const apiBase = (import.meta.env.VITE_API_URL ?? '').trim().replace(/\/+$/, '');

/** The address of the API to show to people, for example in CLI commands. */
export const serverOrigin =
  apiBase || (window.location.port === '5173' ? 'http://localhost:5126' : window.location.origin);
