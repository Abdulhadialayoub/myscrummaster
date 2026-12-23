import { useCallback, useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import {
  Activity,
  AlertTriangle,
  BookOpen,
  ChevronLeft,
  ChevronRight,
  Download,
  FolderKanban,
  GitPullRequest,
  HelpCircle,
  KeyRound,
  ListTodo,
  LogOut,
  Map as MapIcon,
  Menu,
  RefreshCw,
  Settings,
  ShieldAlert,
  ShieldCheck,
  X,
} from 'lucide-react';
import { AdminPanel } from './components/AdminPanel';
import { AuthView, type AuthScreenMode } from './components/AuthView';
import { BrandLogo } from './components/BrandLogo';
import { DevOpsStreamPanel } from './components/DevOpsStreamPanel';
import { DocsContent } from './components/DocsPage';
import { DownloadsAndSetupPanel } from './components/DownloadsAndSetupPanel';
import { HelpContent } from './components/HelpPage';
import { LandingPage } from './components/LandingPage';
import { LiveRadarPanel } from './components/LiveRadarPanel';
import { OverlapTesterPanel } from './components/OverlapTesterPanel';
import { ProfilePanel } from './components/ProfilePanel';
import { ProjectMapPanel } from './components/ProjectMapPanel';
import { ProjectPlanPanel } from './components/ProjectPlanPanel';
import { ProjectsPanel } from './components/ProjectsPanel';
import { PublicLayout, type PublicPageKey } from './components/PublicLayout';
import { SoundToggleButton } from './components/SoundToggleButton';
import { ThemeToggleButton } from './components/ThemeToggleButton';
import { TokensPanel } from './components/TokensPanel';
import { AuroraBackground } from './components/reactbits/AuroraBackground';
import { CustomSelect } from './components/reactbits/CustomSelect';
import { ShinyText } from './components/reactbits/ShinyText';
import { ToastStack, type ToastItem } from './components/reactbits/ToastStack';
import { api, ApiError } from './lib/api';
import { getInitials } from './lib/format';
import { createBrainHubConnection } from './lib/signalr';
import {
  playActivitySound,
  playConflictSound,
  playMemberJoinedSound,
  playNotificationSound,
  playSuccessSound,
} from './lib/sound';
import {
  normalizeActivityStatus,
  type AuthResponseDto,
  type ContextItemDto,
  type DeveloperActivitySummaryDto,
  type PatSummaryDto,
  type PlanItemDto,
  type ProjectSummaryDto,
  type UserProfileDto,
} from './lib/types';

type TabKey =
  | 'radar'
  | 'plan'
  | 'map'
  | 'overlap'
  | 'devops'
  | 'projects'
  | 'tokens'
  | 'profile'
  | 'admin'
  | 'downloads'
  | 'docs'
  | 'help';

type ViewMode = PublicPageKey | 'auth' | 'dashboard';

const TOKEN_STORAGE_KEY = 'msm_access_token';
const REPO_STORAGE_KEY = 'msm_active_repo';
const PROJECT_STORAGE_KEY = 'msm_active_project_id';
const TAB_STORAGE_KEY = 'msm_active_tab';

const VALID_TABS: ReadonlySet<TabKey> = new Set([
  'radar',
  'plan',
  'map',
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

function readStoredTab(): TabKey {
  const saved = localStorage.getItem(TAB_STORAGE_KEY);
  if (saved === 'security') return 'profile';
  return saved && VALID_TABS.has(saved as TabKey) ? (saved as TabKey) : 'radar';
}

function resolveViewFromPath(pathname: string, hasToken: boolean): ViewMode {
  const normalized = pathname.toLowerCase().replace(/\/+$/, '') || '/';
  if (normalized === '/download') return 'download';
  if (normalized === '/docs') return 'docs';
  if (normalized === '/help') return 'help';
  if (normalized === '/login' || normalized === '/forgot-password' || normalized === '/reset-password') {
    return 'auth';
  }
  if (normalized === '/app') return hasToken ? 'dashboard' : 'auth';
  return hasToken ? 'dashboard' : 'home';
}

function resolveAuthModeFromPath(pathname: string): AuthScreenMode {
  const normalized = pathname.toLowerCase().replace(/\/+$/, '') || '/';
  if (normalized === '/forgot-password') return 'forgot';
  if (normalized === '/reset-password') return 'reset';
  return 'login';
}

function pathForAuthMode(mode: AuthScreenMode): string {
  if (mode === 'forgot') return '/forgot-password';
  if (mode === 'reset') return '/reset-password';
  return '/login';
}

function pathForView(mode: ViewMode): string {
  switch (mode) {
    case 'download':
      return '/download';
    case 'docs':
      return '/docs';
    case 'help':
      return '/help';
    case 'auth':
      return '/login';
    case 'dashboard':
      return '/app';
    default:
      return '/';
  }
}

interface SidebarTabDef {
  key: TabKey;
  label: string;
  subtitle: string;
  icon: typeof Activity;
  badge?: number | string;
}

export default function App() {
  const [token, setToken] = useState<string | null>(() => localStorage.getItem(TOKEN_STORAGE_KEY));
  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [authChecking, setAuthChecking] = useState<boolean>(
    Boolean(localStorage.getItem(TOKEN_STORAGE_KEY))
  );
  const [view, setViewState] = useState<ViewMode>(() =>
    resolveViewFromPath(window.location.pathname, Boolean(localStorage.getItem(TOKEN_STORAGE_KEY)))
  );
  const [authMode, setAuthMode] = useState<AuthScreenMode>(() =>
    resolveAuthModeFromPath(window.location.pathname)
  );

  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  const [projects, setProjects] = useState<ProjectSummaryDto[]>([]);
  const [projectsLoaded, setProjectsLoaded] = useState(false);
  const [selectedProjectId, setSelectedProjectId] = useState<string | null>(() =>
    localStorage.getItem(PROJECT_STORAGE_KEY)
  );
  const selectedProjectIdRef = useRef<string | null>(selectedProjectId);
  selectedProjectIdRef.current = selectedProjectId;
  const [repositoryName, setRepositoryName] = useState<string>(
    () => localStorage.getItem(REPO_STORAGE_KEY) || ''
  );
  const [activeTab, setActiveTabState] = useState<TabKey>(() => readStoredTab());
  const [hubState, setHubState] = useState<'connected' | 'reconnecting' | 'disconnected'>('disconnected');

  const [developers, setDevelopers] = useState<DeveloperActivitySummaryDto[]>([]);
  const [planItems, setPlanItems] = useState<PlanItemDto[]>([]);
  const [events, setEvents] = useState<ContextItemDto[]>([]);
  const [pats, setPats] = useState<PatSummaryDto[]>([]);
  const [loadingData, setLoadingData] = useState(false);
  const [loadingProjects, setLoadingProjects] = useState(false);
  const [loadingPlan, setLoadingPlan] = useState(false);
  const [dataError, setDataError] = useState<string | null>(null);
  const [authError, setAuthError] = useState<string | null>(null);
  const [authRetryTick, setAuthRetryTick] = useState(0);
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const tabContentRef = useRef<HTMLDivElement>(null);
  const knownConflictsRef = useRef<Set<string>>(new Set());
  const hasInitializedConflictsRef = useRef<boolean>(false);
  const knownActiveDevsRef = useRef<Set<string>>(new Set());
  const hasInitializedActiveDevsRef = useRef<boolean>(false);
  const projectsReqIdRef = useRef(0);
  const planReqIdRef = useRef(0);
  const dashboardReqIdRef = useRef(0);
  const lastPlanSoundAtRef = useRef(0);

  const setActiveTab = useCallback((nextTab: TabKey) => {
    setActiveTabState(nextTab);
    localStorage.setItem(TAB_STORAGE_KEY, nextTab);
  }, []);

  const dismissToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const notify = useCallback((message: string, tone: 'success' | 'error' | 'info' = 'info') => {
    if (tone === 'success') {
      playSuccessSound();
    }
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
    setToasts((prev) => [...prev.slice(-3), { id, message, tone }]);
    window.setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 3500);
  }, []);

  const navigateView = useCallback((nextView: ViewMode) => {
    setViewState(nextView);
    if (nextView === 'auth') {
      setAuthMode('login');
    }
    const targetPath = pathForView(nextView);
    if (window.location.pathname !== targetPath) {
      window.history.pushState(null, '', targetPath);
    }
    window.scrollTo({ top: 0, behavior: 'instant' as ScrollBehavior });
  }, []);

  useEffect(() => {
    function handlePopState() {
      const hasTok = Boolean(localStorage.getItem(TOKEN_STORAGE_KEY));
      setViewState(resolveViewFromPath(window.location.pathname, hasTok));
      setAuthMode(resolveAuthModeFromPath(window.location.pathname));
      window.scrollTo({ top: 0, behavior: 'instant' as ScrollBehavior });
    }

    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, []);

  useEffect(() => {
    if (!mobileMenuOpen) return;

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    function handleKeyDown(e: KeyboardEvent) {
      if (e.key === 'Escape') {
        setMobileMenuOpen(false);
      }
    }

    function handleResize() {
      if (window.innerWidth >= 1024) {
        setMobileMenuOpen(false);
      }
    }

    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('resize', handleResize);
    return () => {
      document.body.style.overflow = previousOverflow;
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('resize', handleResize);
    };
  }, [mobileMenuOpen]);

  useEffect(() => {
    const el = tabContentRef.current;
    if (!el || view !== 'dashboard') return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        el,
        { opacity: 0, y: 8 },
        { opacity: 1, y: 0, duration: 0.25, ease: 'power2.out', clearProps: 'transform' }
      );
    }, tabContentRef);

    return () => ctx.revert();
  }, [activeTab, view]);

  const resetWorkspaceState = useCallback(() => {
    localStorage.removeItem(PROJECT_STORAGE_KEY);
    localStorage.removeItem(REPO_STORAGE_KEY);
    localStorage.removeItem(TAB_STORAGE_KEY);
    selectedProjectIdRef.current = null;
    setSelectedProjectId(null);
    setRepositoryName('');
    setProjects([]);
    setProjectsLoaded(false);
    setPlanItems([]);
    setDevelopers([]);
    setEvents([]);
    setPats([]);
    setDataError(null);
    setActiveTabState('radar');
  }, []);

  const handleLogout = useCallback(() => {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    resetWorkspaceState();
    setToken(null);
    setUser(null);
    navigateView('home');
  }, [navigateView, resetWorkspaceState]);

  const loadProjects = useCallback(
    async (preferredId?: string) => {
      if (!token) return;
      const reqId = ++projectsReqIdRef.current;
      setLoadingProjects(true);
      try {
        const list = await api.listProjects(token);
        if (reqId !== projectsReqIdRef.current) return;
        setProjects(list);

        if (list.length > 0) {
          const currentId = selectedProjectIdRef.current;
          const match =
            (preferredId ? list.find((p) => p.id === preferredId) : undefined) ??
            (currentId ? list.find((p) => p.id === currentId) : undefined) ??
            list[0];

          selectedProjectIdRef.current = match.id;
          setSelectedProjectId(match.id);
          localStorage.setItem(PROJECT_STORAGE_KEY, match.id);
          setRepositoryName(match.repositoryName);
          localStorage.setItem(REPO_STORAGE_KEY, match.repositoryName);
        } else {
          selectedProjectIdRef.current = null;
          setSelectedProjectId(null);
          setRepositoryName('');
          localStorage.removeItem(PROJECT_STORAGE_KEY);
          localStorage.removeItem(REPO_STORAGE_KEY);
          setPlanItems([]);
          setDevelopers([]);
          setEvents([]);
        }
      } catch (err) {
        if (reqId !== projectsReqIdRef.current) return;
        setDataError(
          err instanceof ApiError ? err.message : 'Unable to reach the server while loading projects.'
        );
      } finally {
        if (reqId === projectsReqIdRef.current) {
          setLoadingProjects(false);
          setProjectsLoaded(true);
        }
      }
    },
    [token]
  );

  const loadPlanItems = useCallback(async () => {
    if (!token || !selectedProjectId || !projects.some((p) => p.id === selectedProjectId)) {
      setPlanItems([]);
      return;
    }
    const reqId = ++planReqIdRef.current;
    setLoadingPlan(true);
    try {
      const items = await api.listPlanItems(token, selectedProjectId);
      if (reqId !== planReqIdRef.current) return;
      setPlanItems(items);
    } catch (err) {
      if (reqId !== planReqIdRef.current) return;
      setDataError(
        err instanceof ApiError ? err.message : 'An error occurred while loading the project plan.'
      );
    } finally {
      if (reqId === planReqIdRef.current) {
        setLoadingPlan(false);
      }
    }
  }, [token, selectedProjectId, projects]);

  const loadDashboardData = useCallback(async () => {
    if (!token) return;
    const reqId = ++dashboardReqIdRef.current;
    setLoadingData(true);
    setDataError(null);
    try {
      const activeRepo = repositoryName.trim();
      if (!activeRepo) {
        const tokenList = await api.listTokens(token);
        if (reqId !== dashboardReqIdRef.current) return;
        setDevelopers([]);
        setEvents([]);
        setPlanItems([]);
        setPats(tokenList);
        return;
      }

      const [activityRes, contextRes, tokenList] = await Promise.all([
        api.getActivity(token, activeRepo),
        api.getContext(token, {
          repositoryName: activeRepo,
          query: '',
          maxItems: 20,
        }),
        api.listTokens(token),
      ]);
      if (reqId !== dashboardReqIdRef.current) return;
      setDevelopers(activityRes.activeDevelopers);
      setEvents(contextRes.historicalContext);
      setPats(tokenList);
      await loadPlanItems();
    } catch (err) {
      if (reqId !== dashboardReqIdRef.current) return;
      setDataError(
        err instanceof ApiError
          ? err.message
          : 'Failed to load dashboard data. Please check your connection and try again.'
      );
    } finally {
      if (reqId === dashboardReqIdRef.current) {
        setLoadingData(false);
      }
    }
  }, [token, repositoryName, loadPlanItems]);

  const userRef = useRef(user);
  userRef.current = user;
  const loadDashboardDataRef = useRef(loadDashboardData);
  loadDashboardDataRef.current = loadDashboardData;
  const loadProjectsRef = useRef(loadProjects);
  loadProjectsRef.current = loadProjects;
  const notifyRef = useRef(notify);
  notifyRef.current = notify;

  useEffect(() => {
    if (!token) {
      setAuthError(null);
      setAuthChecking(false);
      return;
    }

    let cancelled = false;
    setAuthChecking(true);
    setAuthError(null);
    api
      .getMe(token)
      .then((profile) => {
        if (!cancelled) {
          setUser(profile);
          setAuthError(null);
          setAuthChecking(false);
        }
      })
      .catch((err) => {
        if (cancelled) return;
        if (err instanceof ApiError && (err.status === 401 || err.status === 403)) {
          handleLogout();
        } else {
          setAuthError(
            err instanceof ApiError
              ? err.message
              : 'Unable to connect to the server. Your session is preserved—please check your connection and try again.'
          );
        }
        setAuthChecking(false);
      });

    return () => {
      cancelled = true;
    };
  }, [token, authRetryTick, handleLogout]);

  useEffect(() => {
    if (token && user && view === 'dashboard') {
      void loadProjects();
    }
  }, [token, user, view, loadProjects]);

  useEffect(() => {
    if (token && user && view === 'dashboard' && projectsLoaded) {
      void loadDashboardData();
    }
  }, [token, user, view, projectsLoaded, loadDashboardData]);

  useEffect(() => {
    const repo = repositoryName.trim();
    if (!token || !user?.id || !repo || view !== 'dashboard') {
      setHubState('disconnected');
      return;
    }

    let disposed = false;
    const connection = createBrainHubConnection(token, repo, {
      onStateChange: (nextState) => {
        if (!disposed) setHubState(nextState);
      },
      onActivityUpdated: (updated) => {
        if (disposed) return;
        setDevelopers((prev) => {
          const idx = prev.findIndex(
            (d) =>
              d.developerEmail.toLowerCase() === updated.developerEmail.toLowerCase() &&
              d.repositoryName.toLowerCase() === updated.repositoryName.toLowerCase()
          );
          if (idx === -1) return [updated, ...prev];
          const next = [...prev];
          next[idx] = updated;
          return next;
        });
      },
      onTaskClaimed: (claim) => {
        if (disposed) return;
        const currentUser = userRef.current;
        const isOther =
          !currentUser || claim.developerEmail.toLowerCase() !== currentUser.email.toLowerCase();
        if (isOther) {
          playActivitySound();
          notifyRef.current(
            `${claim.developerName || claim.developerEmail} claimed a new task: ${claim.summary}`,
            'info'
          );
        }
        void loadDashboardDataRef.current();
      },
      onDevOpsEvent: (item) => {
        if (disposed) return;
        playNotificationSound();
        notifyRef.current(`DevOps event: ${item.title}`, 'info');
        setEvents((prev) => [item, ...prev].slice(0, 30));
      },
      onPlanItemUpdated: (updatedItem) => {
        if (disposed) return;
        if (selectedProjectIdRef.current && updatedItem.projectId !== selectedProjectIdRef.current) {
          return;
        }
        const now = Date.now();
        if (now - lastPlanSoundAtRef.current >= 800) {
          lastPlanSoundAtRef.current = now;
          playSuccessSound();
        }
        setPlanItems((prev) => {
          const idx = prev.findIndex((p) => p.id === updatedItem.id);
          if (idx === -1) return [updatedItem, ...prev];
          const next = [...prev];
          next[idx] = updatedItem;
          return next;
        });
      },
      onMemberJoined: (memberEvent) => {
        if (disposed) return;
        const currentUser = userRef.current;
        const actor = memberEvent.member.displayName || memberEvent.member.email;
        const isSelf =
          currentUser && memberEvent.member.email.toLowerCase() === currentUser.email.toLowerCase();
        if (!isSelf) {
          playMemberJoinedSound();
          notifyRef.current(`${actor} joined "${memberEvent.projectName}".`, 'success');
        }
        void loadProjectsRef.current(selectedProjectIdRef.current ?? undefined);
      },
    });

    connection
      .start()
      .then(async () => {
        if (disposed) return;
        setHubState('connected');
        await connection.invoke('JoinRepository', repo);
      })
      .catch(() => {
        if (!disposed) setHubState('disconnected');
      });

    return () => {
      disposed = true;
      void connection.stop();
    };
  }, [token, user?.id, repositoryName, view]);

  // Reset baseline conflict & active developer sets when switching project/repository or logging out
  useEffect(() => {
    hasInitializedConflictsRef.current = false;
    knownConflictsRef.current = new Set();
    hasInitializedActiveDevsRef.current = false;
    knownActiveDevsRef.current = new Set();
  }, [repositoryName, token]);

  // Detect brand-new live file conflicts across active teammates and alert with sound + toast
  useEffect(() => {
    if (!token || !user || !projectsLoaded || loadingData) return;

    const fileMap = new Map<string, { displayPath: string; owners: Set<string> }>();
    for (const dev of developers) {
      if (normalizeActivityStatus(dev.status) === 'Stale') continue;
      const ownerKey = dev.developerEmail.toLowerCase();

      for (const f of dev.modifiedFiles) {
        const lower = f.relativePath.trim().toLowerCase();
        if (!lower) continue;
        const entry = fileMap.get(lower) ?? { displayPath: f.relativePath, owners: new Set<string>() };
        entry.owners.add(ownerKey);
        fileMap.set(lower, entry);
      }

      for (const p of dev.plannedFiles) {
        const lower = p.trim().toLowerCase();
        if (!lower) continue;
        const entry = fileMap.get(lower) ?? { displayPath: p, owners: new Set<string>() };
        entry.owners.add(ownerKey);
        fileMap.set(lower, entry);
      }
    }

    const currentConflictKeys = new Set<string>();
    const newlyDetectedPaths: string[] = [];
    for (const [lower, info] of fileMap.entries()) {
      if (info.owners.size > 1) {
        currentConflictKeys.add(lower);
        if (hasInitializedConflictsRef.current && !knownConflictsRef.current.has(lower)) {
          newlyDetectedPaths.push(info.displayPath);
        }
      }
    }

    const currentActiveKeys = new Set<string>();
    const newlyActiveNames: string[] = [];
    for (const dev of developers) {
      if (normalizeActivityStatus(dev.status) !== 'Active') continue;
      const key = `${dev.developerEmail.toLowerCase()}|${dev.repositoryName.toLowerCase()}`;
      currentActiveKeys.add(key);
      const isSelf = dev.developerEmail.toLowerCase() === user.email.toLowerCase();
      if (hasInitializedActiveDevsRef.current && !knownActiveDevsRef.current.has(key) && !isSelf) {
        newlyActiveNames.push(dev.developerName || dev.developerEmail);
      }
    }

    knownConflictsRef.current = currentConflictKeys;
    knownActiveDevsRef.current = currentActiveKeys;
    if (!hasInitializedConflictsRef.current) {
      hasInitializedConflictsRef.current = true;
      hasInitializedActiveDevsRef.current = true;
      return;
    }

    if (newlyDetectedPaths.length > 0) {
      playConflictSound();
      const summary =
        newlyDetectedPaths.length === 1
          ? newlyDetectedPaths[0]
          : `${newlyDetectedPaths[0]} (+${newlyDetectedPaths.length - 1} more files)`;
      notify(`Live conflict detected: ${summary}`, 'error');
    } else if (newlyActiveNames.length > 0) {
      playActivitySound();
      const label =
        newlyActiveNames.length === 1
          ? newlyActiveNames[0]
          : `${newlyActiveNames[0]} (+${newlyActiveNames.length - 1} more)`;
      notify(`${label} started actively coding.`, 'info');
    }
  }, [developers, token, user, projectsLoaded, loadingData, notify]);

  function handleAuthenticated(auth: AuthResponseDto) {
    resetWorkspaceState();
    setAuthError(null);
    localStorage.setItem(TOKEN_STORAGE_KEY, auth.accessToken);
    setToken(auth.accessToken);
    setUser(auth.user);
    navigateView('dashboard');
  }

  function handleSelectProject(project: ProjectSummaryDto) {
    if (project.id === selectedProjectIdRef.current) return;
    selectedProjectIdRef.current = project.id;
    setSelectedProjectId(project.id);
    localStorage.setItem(PROJECT_STORAGE_KEY, project.id);
    setLoadingData(true);
    setDevelopers([]);
    setEvents([]);
    setPlanItems([]);
    setRepositoryName(project.repositoryName);
    localStorage.setItem(REPO_STORAGE_KEY, project.repositoryName);
  }

  if (authChecking) {
    return (
      <div
        aria-busy="true"
        aria-label="Verifying session"
        className="flex min-h-screen bg-[#09090B] text-zinc-100"
      >
        <aside className="hidden w-60 shrink-0 border-r border-white/[0.07] bg-[#0C0C0E] p-4 lg:block">
          <div className="animate-pulse space-y-6">
            <div className="flex items-center gap-2.5">
              <div className="h-8 w-8 rounded-lg bg-white/[0.07]" />
              <div className="space-y-1.5">
                <div className="h-3.5 w-24 rounded bg-white/[0.08]" />
                <div className="h-2.5 w-16 rounded bg-white/[0.05]" />
              </div>
            </div>
            <div className="h-9 rounded-lg bg-white/[0.05]" />
            <div className="space-y-2">
              {[0, 1, 2, 3, 4, 5].map((i) => (
                <div key={i} className="h-8 rounded-lg bg-white/[0.04]" />
              ))}
            </div>
          </div>
        </aside>

        <div className="flex min-w-0 flex-1 flex-col">
          <header className="border-b border-white/[0.06] px-5 py-4 sm:px-8">
            <div className="flex animate-pulse items-center justify-between">
              <div className="space-y-1.5">
                <div className="h-4 w-36 rounded bg-white/[0.08]" />
                <div className="h-3 w-52 rounded bg-white/[0.05]" />
              </div>
              <div className="h-8 w-24 rounded-lg bg-white/[0.06]" />
            </div>
          </header>

          <main className="flex-1 space-y-5 px-5 py-6 sm:px-8">
            <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
              {[0, 1, 2, 3].map((i) => (
                <div key={i} className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-4">
                  <div className="h-3 w-24 rounded bg-white/[0.07]" />
                  <div className="mt-3 h-7 w-12 rounded bg-white/[0.09]" />
                </div>
              ))}
            </div>
            <div className="grid gap-5 xl:grid-cols-12">
              <div className="h-56 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] xl:col-span-8" />
              <div className="h-56 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] xl:col-span-4" />
            </div>
          </main>
        </div>
      </div>
    );
  }

  if (token && !user && authError && view === 'dashboard') {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#09090B] px-4 text-zinc-100">
        <div className="w-full max-w-md rounded-xl border border-white/[0.08] bg-[#111113] p-6 text-center">
          <AlertTriangle className="mx-auto mb-3 h-7 w-7 text-amber-400" />
          <h1 className="text-base font-semibold text-zinc-100">Unable to connect to the server</h1>
          <p className="mt-2 text-sm text-zinc-400">{authError}</p>
          <div className="mt-5 flex items-center justify-center gap-2.5">
            <button
              type="button"
              onClick={() => setAuthRetryTick((n) => n + 1)}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Try Again
            </button>
            <button
              type="button"
              onClick={handleLogout}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.1] px-3.5 py-2 text-xs font-medium text-zinc-300 transition hover:border-white/[0.2] hover:text-white"
            >
              <LogOut className="h-3.5 w-3.5" />
              Sign Out
            </button>
          </div>
        </div>
      </div>
    );
  }

  const isAuthenticated = Boolean(token && user);

  if (view === 'home') {
    return (
      <LandingPage
        isAuthenticated={isAuthenticated}
        onNavigatePage={(page) => navigateView(page)}
        onEnterDashboard={() => navigateView('dashboard')}
        onOpenAuth={() => navigateView('auth')}
      />
    );
  }

  if (view === 'download') {
    return (
      <PublicLayout
        activePage="download"
        isAuthenticated={isAuthenticated}
        onNavigatePage={(page) => navigateView(page)}
        onEnterDashboard={() => navigateView('dashboard')}
        onOpenAuth={() => navigateView('auth')}
      >
        <div className="py-12 md:py-16">
          <div data-page-stagger="" className="mb-8 max-w-2xl">
            <h1 className="text-2xl font-semibold tracking-tight text-zinc-50 sm:text-3xl">
              CLI, Windows System Tray &amp; IDE Setup
            </h1>
            <p className="mt-2 text-sm text-zinc-400">
              Install <code className="font-mono text-zinc-200">msm.exe</code>{' '}
              and the system tray companion <code className="font-mono text-zinc-200">msm-tray.exe</code> in a single command—no .NET SDK required.
            </p>
          </div>
          <div data-page-stagger="">
            <DownloadsAndSetupPanel
              isAuthenticated={isAuthenticated}
              authToken={token}
              onOpenAuth={() => navigateView('auth')}
              onOpenTokens={
                isAuthenticated
                  ? () => {
                      setActiveTab('tokens');
                      navigateView('dashboard');
                    }
                  : undefined
              }
              onTokenCreated={isAuthenticated ? () => void loadDashboardData() : undefined}
            />
          </div>
        </div>
      </PublicLayout>
    );
  }

  if (view === 'docs') {
    return (
      <PublicLayout
        activePage="docs"
        isAuthenticated={isAuthenticated}
        onNavigatePage={(page) => navigateView(page)}
        onEnterDashboard={() => navigateView('dashboard')}
        onOpenAuth={() => navigateView('auth')}
      >
        <div className="py-12 md:py-16">
          <div data-page-stagger="" className="mb-8 max-w-2xl">
            <h1 className="text-2xl font-semibold tracking-tight text-zinc-50 sm:text-3xl">
              Documentation &amp; Architecture Guide
            </h1>
            <p className="mt-2 text-sm text-zinc-400">
              Quickstart guide, 100% read-only Git privacy guarantee, 8 MCP tools, and CLI reference.
            </p>
          </div>
          <div data-page-stagger="">
            <DocsContent
              onOpenDownloads={() => navigateView('download')}
              onOpenHelp={() => navigateView('help')}
            />
          </div>
        </div>
      </PublicLayout>
    );
  }

  if (view === 'help') {
    return (
      <PublicLayout
        activePage="help"
        isAuthenticated={isAuthenticated}
        onNavigatePage={(page) => navigateView(page)}
        onEnterDashboard={() => navigateView('dashboard')}
        onOpenAuth={() => navigateView('auth')}
      >
        <div className="py-12 md:py-16">
          <div data-page-stagger="" className="mb-8 max-w-2xl">
            <h1 className="text-2xl font-semibold tracking-tight text-zinc-50 sm:text-3xl">
              Help Center &amp; FAQ
            </h1>
            <p className="mt-2 text-sm text-zinc-400">
              Quick answers for setup, Git privacy, IDE MCP integration, and database verification.
            </p>
          </div>
          <div data-page-stagger="">
            <HelpContent
              onOpenDownloads={() => navigateView('download')}
              onOpenDocs={() => navigateView('docs')}
            />
          </div>
        </div>
      </PublicLayout>
    );
  }

  if (view === 'auth' || !token || !user) {
    return (
      <AuthView
        initialMode={authMode}
        onModePathChange={(nextMode) => {
          setAuthMode(nextMode);
          const nextPath = pathForAuthMode(nextMode);
          if (window.location.pathname !== nextPath) {
            window.history.pushState(null, '', nextPath);
          }
        }}
        onAuthenticated={handleAuthenticated}
        onBackToLanding={() => navigateView('home')}
      />
    );
  }

  const tabGroups: { title: string; items: SidebarTabDef[] }[] = [
    {
      title: 'WORKSPACE',
      items: [
        {
          key: 'radar',
          label: 'Live Team Radar',
          subtitle: 'Active branches, touched files, and conflict status across your team',
          icon: Activity,
          badge: developers.length > 0 ? developers.length : undefined,
        },
        {
          key: 'plan',
          label: 'Project Plan',
          subtitle: 'Shared sprint board — read directly by AI agents over MCP',
          icon: ListTodo,
          badge: planItems.length > 0 ? planItems.length : undefined,
        },
        {
          key: 'map',
          label: 'Project Map',
          subtitle: 'Milestones, sections, and who is working on each task right now',
          icon: MapIcon,
        },
        {
          key: 'overlap',
          label: 'Overlap & Tasks',
          subtitle: 'Parallel work analysis and task claiming (msm_claim_task)',
          icon: ShieldAlert,
        },
        {
          key: 'devops',
          label: 'Azure DevOps Stream',
          subtitle: 'Repository push and Pull Request activity timeline',
          icon: GitPullRequest,
          badge: events.length > 0 ? events.length : undefined,
        },
      ],
    },
    {
      title: 'MANAGEMENT',
      items: [
        {
          key: 'projects',
          label: 'Projects & Team',
          subtitle: 'Workspaces for your repositories, team members, and invite codes',
          icon: FolderKanban,
          badge: projects.length > 0 ? projects.length : undefined,
        },
        {
          key: 'tokens',
          label: 'Tokens (PAT)',
          subtitle: 'Create and manage personal access tokens for CLI and MCP',
          icon: KeyRound,
          badge: pats.filter((p) => !p.isRevoked).length || undefined,
        },
        ...(user.role === 'Admin'
          ? [
              {
                key: 'admin' as TabKey,
                label: 'System Admin',
                subtitle: 'All users, global roles, and platform projects',
                icon: ShieldCheck,
              },
            ]
          : []),
      ],
    },
    {
      title: 'TOOLS & SUPPORT',
      items: [
        {
          key: 'downloads',
          label: 'CLI & Tray',
          subtitle: 'msm.exe, Windows System Tray, and multi-IDE MCP setup',
          icon: Download,
        },
        {
          key: 'docs',
          label: 'Documentation',
          subtitle: 'MCP tool reference, CLI commands, and privacy guarantee',
          icon: BookOpen,
        },
        {
          key: 'help',
          label: 'Help & FAQ',
          subtitle: 'Troubleshooting, network/DB checks, and frequently asked questions',
          icon: HelpCircle,
        },
      ],
    },
  ];

  const allTabs = tabGroups.flatMap((g) => g.items);
  const resolvedTab: TabKey = activeTab === 'admin' && user.role !== 'Admin' ? 'radar' : activeTab;
  const activeMeta: SidebarTabDef =
    resolvedTab === 'profile'
      ? {
          key: 'profile',
          label: 'Profile & Security',
          subtitle: 'Account details, Authenticator 2FA, and password management',
          icon: Settings,
        }
      : (allTabs.find((t) => t.key === resolvedTab) ?? allTabs[0]);

  const renderSidebarContent = (collapsed: boolean) => (
    <div className="relative flex h-full flex-col">
      {/* Floating Edge Toggle (Desktop only) */}
      <button
        type="button"
        onClick={() => setSidebarCollapsed((c) => !c)}
        title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        className="hidden lg:flex absolute -right-3 top-5 z-30 h-6 w-6 items-center justify-center rounded-full border border-white/[0.12] bg-[#111113] text-zinc-400 shadow-md transition hover:border-white/[0.25] hover:text-white"
      >
        {collapsed ? <ChevronRight className="h-3.5 w-3.5" /> : <ChevronLeft className="h-3.5 w-3.5" />}
      </button>

      {/* Brand (click to view public landing page) */}
      <div
        className={`flex items-center border-b border-white/[0.06] py-3.5 ${
          collapsed ? 'justify-center px-2' : 'justify-between gap-2 px-4'
        }`}
      >
        <button
          type="button"
          title="Go to landing page"
          onClick={() => {
            navigateView('home');
            setMobileMenuOpen(false);
          }}
          className="group flex min-w-0 items-center gap-2.5 text-left transition hover:opacity-90"
        >
          <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.12] bg-white/[0.04] text-zinc-100 transition group-hover:border-white/[0.22]">
            <BrandLogo className="h-4 w-4" />
          </div>
          {!collapsed && (
            <div className="min-w-0">
              <div className="truncate text-sm font-semibold tracking-tight text-zinc-100">
                MyScrumMaster
              </div>
              <div className="truncate text-[11px]">
                <ShinyText text="Project Brain" />
              </div>
            </div>
          )}
        </button>

        <button
          type="button"
          onClick={() => setMobileMenuOpen(false)}
          className="rounded-lg border border-white/[0.08] p-1.5 text-zinc-400 hover:text-white lg:hidden"
        >
          <X className="h-4 w-4" />
        </button>
      </div>

      {/* Active Project Selector */}
      {!collapsed && (
        <div className="border-b border-white/[0.06] px-3.5 py-3">
          <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
            <span>Active Project</span>
            <button
              type="button"
              onClick={() => {
                setActiveTab('projects');
                setMobileMenuOpen(false);
              }}
              className="text-zinc-400 transition hover:text-zinc-100"
            >
              Manage
            </button>
          </div>

          {projects.length > 0 ? (
            <CustomSelect
              size="sm"
              surface="base"
              ariaLabel="Active Project"
              value={selectedProjectId ?? ''}
              onChange={(val) => {
                const found = projects.find((p) => p.id === val);
                if (found) handleSelectProject(found);
              }}
              options={projects.map((p) => ({
                value: p.id,
                label: p.name,
                description: p.repositoryName,
                badge: p.currentUserRole,
              }))}
            />
          ) : (
            <button
              type="button"
              onClick={() => {
                setActiveTab('projects');
                setMobileMenuOpen(false);
              }}
              className="flex w-full items-center justify-between gap-2 rounded-lg border border-dashed border-white/[0.12] bg-[#09090B] px-2.5 py-2 text-left text-xs text-zinc-400 transition hover:border-white/[0.22] hover:text-zinc-100"
            >
              <span className="truncate">No project selected · Create / Join</span>
              <FolderKanban className="h-3.5 w-3.5 shrink-0 text-zinc-500" />
            </button>
          )}
        </div>
      )}

      {/* Categorized Navigation */}
      <nav
        data-lenis-prevent=""
        className={`msm-scrollbar-sidebar overscroll-contain min-h-0 flex-1 space-y-4 overflow-y-auto py-3 ${collapsed ? 'px-2' : 'px-3'}`}
      >
        {tabGroups.map((group) => (
          <div key={group.title} className="space-y-1">
            {!collapsed && (
              <div className="px-2.5 pb-1 text-[10px] font-medium tracking-wider text-zinc-600 uppercase">
                {group.title}
              </div>
            )}
            {group.items.map((tab) => {
              const Icon = tab.icon;
              const active = resolvedTab === tab.key;
              return (
                <button
                  key={tab.key}
                  type="button"
                  title={collapsed ? tab.label : undefined}
                  onClick={() => {
                    setActiveTab(tab.key);
                    setMobileMenuOpen(false);
                  }}
                  className={`flex items-center text-[13px] font-medium transition ${
                    collapsed
                      ? 'mx-auto h-9 w-9 justify-center rounded-lg'
                      : 'w-full justify-between gap-2.5 rounded-lg px-2.5 py-2'
                  } ${
                    active
                      ? 'bg-white/[0.09] text-white'
                      : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-100'
                  }`}
                >
                  <span className="flex min-w-0 items-center gap-2.5">
                    <Icon className={`h-4 w-4 shrink-0 ${active ? 'text-white' : 'text-zinc-500'}`} />
                    {!collapsed && <span className="truncate">{tab.label}</span>}
                  </span>
                  {!collapsed && tab.badge !== undefined && (
                    <span className="tabular-nums rounded-md bg-white/[0.06] px-1.5 py-0.5 text-[10px] text-zinc-300">
                      {tab.badge}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        ))}
      </nav>

      {/* Bottom Account Controls */}
      <div className={`space-y-2 border-t border-white/[0.06] ${collapsed ? 'p-2.5' : 'p-3'}`}>
        {collapsed ? (
          <button
            type="button"
            title="Profile & Security"
            onClick={() => {
              setActiveTab('profile');
              setMobileMenuOpen(false);
            }}
            className={`mx-auto flex h-9 w-9 items-center justify-center rounded-lg border text-xs font-semibold transition ${
              resolvedTab === 'profile'
                ? 'border-white/[0.22] bg-white/[0.10] text-white'
                : 'border-white/[0.07] bg-[#09090B] text-zinc-200 hover:border-white/[0.16] hover:text-white'
            }`}
          >
            {getInitials(user.displayName || user.email)}
          </button>
        ) : (
          <button
            type="button"
            onClick={() => {
              setActiveTab('profile');
              setMobileMenuOpen(false);
            }}
            className={`group flex w-full items-center justify-between gap-2 rounded-lg border px-2.5 py-2 text-left text-xs transition ${
              resolvedTab === 'profile'
                ? 'border-white/[0.22] bg-white/[0.08]'
                : 'border-white/[0.07] bg-[#09090B] hover:border-white/[0.16]'
            }`}
          >
            <div className="min-w-0 flex-1">
              <div className="flex items-center gap-1.5">
                <span className="truncate font-medium text-zinc-100">
                  {user.displayName || user.email}
                </span>
                <span className="shrink-0 rounded bg-white/[0.07] px-1.5 py-0.5 text-[10px] font-medium text-zinc-300">
                  {user.role}
                </span>
              </div>
              <div className="mt-0.5 truncate font-mono text-[10px] text-zinc-500">{user.email}</div>
            </div>
            <Settings
              className={`h-3.5 w-3.5 shrink-0 transition ${
                resolvedTab === 'profile'
                  ? 'text-zinc-100'
                  : 'text-zinc-500 group-hover:text-zinc-200'
              }`}
            />
          </button>
        )}

        <button
          type="button"
          title={collapsed ? 'Sign Out' : undefined}
          onClick={handleLogout}
          className={`flex items-center rounded-lg border border-white/[0.07] text-xs text-zinc-400 transition hover:border-red-500/25 hover:bg-red-500/[0.08] hover:text-red-400 ${
            collapsed ? 'mx-auto h-9 w-9 justify-center' : 'w-full gap-2 px-2.5 py-2'
          }`}
        >
          <LogOut className="h-3.5 w-3.5 shrink-0" />
          {!collapsed && <span>Sign Out</span>}
        </button>
      </div>
    </div>
  );

  return (
    <div className="relative flex min-h-screen text-zinc-100">
      <AuroraBackground variant="dashboard" />

      {/* Desktop Collapsible Left Sidebar */}
      <aside
        data-lenis-prevent=""
        className={`sticky top-0 z-30 hidden h-screen shrink-0 overflow-visible border-r border-white/[0.07] bg-[#0C0C0E] transition-all duration-200 lg:block ${
          sidebarCollapsed ? 'w-[68px]' : 'w-60'
        }`}
      >
        {renderSidebarContent(sidebarCollapsed)}
      </aside>

      {/* Mobile Slide-In Sidebar */}
      {mobileMenuOpen && (
        <div role="dialog" aria-modal="true" aria-label="Navigation Menu" className="fixed inset-0 z-50 flex lg:hidden">
          <div
            onClick={() => setMobileMenuOpen(false)}
            aria-hidden="true"
            className="fixed inset-0 bg-black/75 backdrop-blur-sm"
          />
          <aside
            data-lenis-prevent=""
            className="relative z-10 h-full w-64 border-r border-white/[0.08] bg-[#0C0C0E]"
          >
            {renderSidebarContent(false)}
          </aside>
        </div>
      )}

      {/* Fluid Full-Width Content Shell (no huge left/right void) */}
      <div className="relative z-10 flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-20 border-b border-white/[0.06] bg-[#09090B]/80 backdrop-blur-md">
          <div className="flex w-full items-center justify-between gap-4 px-5 py-3.5 sm:px-8">
            <div className="flex min-w-0 items-center gap-3">
              <button
                type="button"
                onClick={() => setMobileMenuOpen(true)}
                aria-label="Open menu"
                className="rounded-lg border border-white/[0.08] bg-[#111113] p-2 text-zinc-300 hover:text-white lg:hidden"
              >
                <Menu className="h-4 w-4" />
              </button>
              <div className="min-w-0">
                <h1 className="truncate text-sm font-semibold tracking-tight text-zinc-100 sm:text-base">
                  {activeMeta.label}
                </h1>
                <p className="hidden truncate text-xs text-zinc-500 sm:block">{activeMeta.subtitle}</p>
              </div>
            </div>

            <div className="flex items-center gap-2">
              <span
                title={!repositoryName.trim() ? 'No active project selected' : `SignalR: ${hubState}`}
                className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.08] bg-[#111113] px-2 py-1 text-[11px] text-zinc-300"
              >
                <span className="relative flex h-1.5 w-1.5 shrink-0">
                  {hubState === 'connected' && (
                    <span className="msm-pulse-ring absolute inline-flex h-full w-full rounded-full bg-emerald-400" />
                  )}
                  <span
                    className={`relative inline-flex h-1.5 w-1.5 rounded-full ${
                      hubState === 'connected'
                        ? 'bg-emerald-400'
                        : hubState === 'reconnecting'
                          ? 'bg-amber-400'
                          : 'bg-zinc-600'
                    }`}
                  />
                </span>
                <span className="hidden sm:inline">
                  {!repositoryName.trim()
                    ? 'No project'
                    : hubState === 'connected'
                      ? 'Live'
                      : hubState === 'reconnecting'
                        ? 'Reconnecting'
                        : 'Offline'}
                </span>
              </span>
              {repositoryName.trim() && (
                <span className="hidden rounded-md border border-white/[0.08] bg-[#111113] px-2.5 py-1 font-mono text-xs text-zinc-300 md:inline-block">
                  {repositoryName}
                </span>
              )}
              <button
                type="button"
                onClick={() => void loadDashboardData()}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${loadingData ? 'animate-spin' : ''}`} />
                <span className="hidden sm:inline">Refresh</span>
              </button>
              <SoundToggleButton />
              <ThemeToggleButton />
            </div>
          </div>
        </header>

        <main className="w-full flex-1 px-5 py-6 sm:px-8">
          {dataError && (
            <div className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-red-500/25 bg-red-500/[0.07] px-4 py-3 text-xs text-red-300">
              <div className="flex min-w-0 items-center gap-2">
                <AlertTriangle className="h-4 w-4 shrink-0 text-red-400" />
                <span className="min-w-0">{dataError}</span>
              </div>
              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={() => {
                    void loadProjects();
                    void loadDashboardData();
                  }}
                  className="rounded-md border border-red-500/30 bg-red-500/10 px-2.5 py-1 font-medium text-red-200 transition hover:bg-red-500/20"
                >
                  Try Again
                </button>
                <button
                  type="button"
                  onClick={() => setDataError(null)}
                  aria-label="Dismiss error"
                  className="rounded-md p-1 text-red-400 transition hover:bg-red-500/10 hover:text-red-200"
                >
                  <X className="h-3.5 w-3.5" />
                </button>
              </div>
            </div>
          )}

          <div key={resolvedTab} ref={tabContentRef}>
            {resolvedTab === 'radar' && (
              <LiveRadarPanel
                projectName={projects.find((p) => p.id === selectedProjectId)?.name}
                memberCount={projects.find((p) => p.id === selectedProjectId)?.memberCount}
                repositoryName={repositoryName}
                hubState={hubState}
                developers={developers}
                planItems={planItems}
                events={events}
                loading={loadingData}
                onNavigateTab={(tab) => setActiveTab(tab)}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'projects' && (
              <ProjectsPanel
                token={token}
                userRole={user.role}
                projects={projects}
                loadingProjects={loadingProjects}
                selectedProjectId={selectedProjectId}
                onSelectProject={handleSelectProject}
                onProjectsChanged={(preferredId) => void loadProjects(preferredId)}
                onNavigateTab={(tab) => setActiveTab(tab)}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'plan' && (
              <ProjectPlanPanel
                token={token}
                projectId={selectedProjectId}
                projectName={projects.find((p) => p.id === selectedProjectId)?.name}
                items={planItems}
                loading={loadingData || loadingPlan}
                onRefresh={() => void loadPlanItems()}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'map' && (
              <ProjectMapPanel
                projectId={selectedProjectId}
                projectName={projects.find((p) => p.id === selectedProjectId)?.name}
                items={planItems}
                developers={developers}
                loading={loadingData || loadingPlan}
                onOpenPlan={() => setActiveTab('plan')}
              />
            )}
            {resolvedTab === 'overlap' && (
              <OverlapTesterPanel
                token={token}
                user={user}
                repositoryName={repositoryName}
                developers={developers}
                onClaimed={() => void loadDashboardData()}
              />
            )}
            {resolvedTab === 'devops' && (
              <DevOpsStreamPanel
                token={token}
                projectId={selectedProjectId}
                repositoryName={repositoryName}
                events={events}
                loading={loadingData}
                onRefresh={() => void loadDashboardData()}
              />
            )}
            {resolvedTab === 'tokens' && (
              <TokensPanel
                token={token}
                tokens={pats}
                loadingList={loadingData}
                onRefresh={() => void loadDashboardData()}
                onOpenDownloads={() => setActiveTab('downloads')}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'profile' && (
              <ProfilePanel
                token={token}
                user={user}
                projectCount={projects.length}
                activePatCount={pats.filter((p) => !p.isRevoked).length}
                onUserUpdated={setUser}
                onOpenTokens={() => setActiveTab('tokens')}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'admin' && user.role === 'Admin' && (
              <AdminPanel token={token} currentUserId={user.id} onNotify={notify} />
            )}
            {resolvedTab === 'downloads' && (
              <DownloadsAndSetupPanel
                isAuthenticated={true}
                authToken={token}
                onOpenTokens={() => setActiveTab('tokens')}
                onTokenCreated={() => void loadDashboardData()}
              />
            )}
            {resolvedTab === 'docs' && (
              <DocsContent
                onOpenDownloads={() => setActiveTab('downloads')}
                onOpenHelp={() => setActiveTab('help')}
              />
            )}
            {resolvedTab === 'help' && (
              <HelpContent
                onOpenDownloads={() => setActiveTab('downloads')}
                onOpenDocs={() => setActiveTab('docs')}
              />
            )}
          </div>
        </main>

        <footer className="border-t border-white/[0.06] bg-[#0B0B0D] px-5 py-3.5 sm:px-8">
          <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-zinc-500">
            <span>© 2026 MyScrumMaster · AI Team Project Brain</span>
            <span>
              Active Project:{' '}
              <span className="font-medium text-zinc-300">
                {projects.find((p) => p.id === selectedProjectId)?.name || 'No project selected'}
              </span>
            </span>
          </div>
        </footer>
      </div>

      <ToastStack toasts={toasts} onDismiss={dismissToast} />
    </div>
  );
}
