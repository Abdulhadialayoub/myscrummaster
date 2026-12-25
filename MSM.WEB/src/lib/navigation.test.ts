import { describe, expect, it } from 'vitest';
import { readStoredTab, resolveViewFromPath, TAB_STORAGE_KEY } from './navigation';

describe('navigation', () => {
  it.each([
    ['/app', false, 'auth'],
    ['/app/', true, 'dashboard'],
    ['/', false, 'home'],
    ['/', true, 'dashboard'],
    ['/DOCS', false, 'docs'],
    ['/updates/', true, 'updates'],
    ['/reset-password', true, 'auth'],
  ])('opens %s (signed in: %s) as %s', (path, signedIn, view) => {
    expect(resolveViewFromPath(path, signedIn)).toBe(view);
  });

  it.each([
    ['plan', 'plan'],
    ['security', 'profile'],
    ['removed-tab', 'radar'],
  ])('restores the stored tab %s as %s', (stored, tab) => {
    localStorage.setItem(TAB_STORAGE_KEY, stored);
    expect(readStoredTab()).toBe(tab);
  });
});
