import { useCallback, useEffect, useState } from 'react';
import { flushSync } from 'react-dom';

export type ThemeMode = 'dark' | 'light';

const THEME_STORAGE_KEY = 'msm_theme';
const THEME_EVENT_NAME = 'msm-theme-change';

function readInitialTheme(): ThemeMode {
  if (typeof window === 'undefined') return 'dark';
  const datasetTheme = document.documentElement.dataset.theme;
  if (datasetTheme === 'light' || datasetTheme === 'dark') {
    return datasetTheme;
  }
  try {
    return localStorage.getItem(THEME_STORAGE_KEY) === 'light' ? 'light' : 'dark';
  } catch {
    return 'dark';
  }
}

function commitTheme(theme: ThemeMode) {
  if (typeof document !== 'undefined') {
    const root = document.documentElement;
    root.dataset.theme = theme;
    root.classList.remove('dark', 'light');
    root.classList.add(theme);
    root.style.colorScheme = theme;
  }

  try {
    localStorage.setItem(THEME_STORAGE_KEY, theme);
  } catch {
    // Ignore when storage access is restricted.
  }

  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent<ThemeMode>(THEME_EVENT_NAME, { detail: theme }));
  }
}

export function applyTheme(theme: ThemeMode, animate = false) {
  if (
    animate &&
    typeof document !== 'undefined' &&
    typeof window !== 'undefined' &&
    !window.matchMedia('(prefers-reduced-motion: reduce)').matches &&
    typeof document.startViewTransition === 'function'
  ) {
    try {
      document.startViewTransition(() => {
        flushSync(() => {
          commitTheme(theme);
        });
      });
      return;
    } catch {
      // Fall back to instant switch in unsupported environments.
    }
  }

  commitTheme(theme);
}

export function useTheme() {
  const [theme, setThemeState] = useState<ThemeMode>(readInitialTheme);

  useEffect(() => {
    function handleThemeChange(event: Event) {
      const next = (event as CustomEvent<ThemeMode>).detail;
      if (next === 'light' || next === 'dark') {
        setThemeState(next);
      }
    }

    function handleStorage(event: StorageEvent) {
      if (event.key === THEME_STORAGE_KEY) {
        const next: ThemeMode = event.newValue === 'light' ? 'light' : 'dark';
        applyTheme(next);
        setThemeState(next);
      }
    }

    window.addEventListener(THEME_EVENT_NAME, handleThemeChange);
    window.addEventListener('storage', handleStorage);
    return () => {
      window.removeEventListener(THEME_EVENT_NAME, handleThemeChange);
      window.removeEventListener('storage', handleStorage);
    };
  }, []);

  const setTheme = useCallback((next: ThemeMode) => {
    applyTheme(next, true);
    if (typeof window === 'undefined') {
      setThemeState(next);
    }
  }, []);

  const toggleTheme = useCallback(() => {
    const next: ThemeMode = theme === 'dark' ? 'light' : 'dark';
    applyTheme(next, true);
    if (typeof window === 'undefined') {
      setThemeState(next);
    }
  }, [theme]);

  return {
    theme,
    isLight: theme === 'light',
    setTheme,
    toggleTheme,
  };
}
