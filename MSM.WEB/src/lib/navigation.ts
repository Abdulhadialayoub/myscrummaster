import type { AuthScreenMode } from '../components/AuthView';
import type { PublicPageKey } from '../components/PublicLayout';

export type TabKey =
  | 'radar'
  | 'plan'
  | 'map'
  | 'chat'
  | 'overlap'
  | 'devops'
  | 'projects'
  | 'tokens'
  | 'profile'
  | 'admin'
  | 'downloads'
  | 'docs'
  | 'help';

export type ViewMode = PublicPageKey | 'auth' | 'dashboard' | 'mindmap';

export const TOKEN_STORAGE_KEY = 'msm_access_token';
export const REPO_STORAGE_KEY = 'msm_active_repo';
export const PROJECT_STORAGE_KEY = 'msm_active_project_id';
export const TAB_STORAGE_KEY = 'msm_active_tab';

const VALID_TABS: ReadonlySet<TabKey> = new Set([
  'radar',
  'plan',
  'map',
  'chat',
  'overlap',
  'devops',
  'projects',
  'tokens',
  'profile',
  'admin',
  'downloads',
  'docs',
  'help',
]);

export function readStoredTab(): TabKey {
  const saved = localStorage.getItem(TAB_STORAGE_KEY);
  if (saved === 'security') return 'profile';
  return saved && VALID_TABS.has(saved as TabKey) ? (saved as TabKey) : 'radar';
}

export function resolveViewFromPath(pathname: string, hasToken: boolean): ViewMode {
  const normalized = pathname.toLowerCase().replace(/\/+$/, '') || '/';
  if (normalized === '/download') return 'download';
  if (normalized === '/docs') return 'docs';
  if (normalized === '/updates') return 'updates';
  if (normalized === '/help') return 'help';
  if (normalized === '/login' || normalized === '/forgot-password' || normalized === '/reset-password') {
    return 'auth';
  }
  if (normalized === '/app' || normalized === '/connect') return hasToken ? 'dashboard' : 'auth';
  if (normalized === '/map') return hasToken ? 'mindmap' : 'auth';
  return hasToken ? 'dashboard' : 'home';
}

export function resolveAuthModeFromPath(pathname: string): AuthScreenMode {
  const normalized = pathname.toLowerCase().replace(/\/+$/, '') || '/';
  if (normalized === '/forgot-password') return 'forgot';
  if (normalized === '/reset-password') return 'reset';
  return 'login';
}

export function pathForAuthMode(mode: AuthScreenMode): string {
  if (mode === 'forgot') return '/forgot-password';
  if (mode === 'reset') return '/reset-password';
  return '/login';
}

export function pathForView(mode: ViewMode): string {
  switch (mode) {
    case 'download':
      return '/download';
    case 'docs':
      return '/docs';
    case 'updates':
      return '/updates';
    case 'help':
      return '/help';
    case 'auth':
      return '/login';
    case 'dashboard':
      return '/app';
    case 'mindmap':
      return '/map';
    default:
      return '/';
  }
}
