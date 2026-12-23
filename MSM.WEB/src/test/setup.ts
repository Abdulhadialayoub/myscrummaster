import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';

beforeEach(() => {
  // jsdom has neither; reduced motion also keeps animations out of the tests.
  window.matchMedia = (query: string) =>
    ({ matches: query.includes('reduced-motion'), addEventListener() {}, removeEventListener() {} }) as unknown as MediaQueryList;
  window.scrollTo = () => undefined;
  vi.stubGlobal('fetch', () => Promise.reject(new Error('Use mockApi() to answer API calls in tests.')));
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  localStorage.clear();
  history.replaceState(null, '', '/');
});
