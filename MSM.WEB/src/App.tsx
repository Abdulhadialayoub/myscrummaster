import { useCallback, useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import { AlertTriangle, X } from 'lucide-react';
import { AdminPanel } from './components/AdminPanel';
import { AuthView, type AuthScreenMode } from './components/AuthView';
import { ConnectDevicePage } from './components/ConnectDevicePage';
import { DashboardHeader } from './components/dashboard/DashboardHeader';
import { DashboardSidebar } from './components/dashboard/DashboardSidebar';
import { ADMIN_TAB_GROUPS, buildTabGroups, PROFILE_TAB } from './components/dashboard/dashboardTabs';
import { ConnectionNotice } from './components/dashboard/ConnectionNotice';
import { DevOpsStreamPanel } from './components/DevOpsStreamPanel';
import { DocsContent } from './components/DocsPage';
import { DownloadsAndSetupPanel } from './components/DownloadsAndSetupPanel';
import { HelpContent } from './components/HelpPage';
import { LandingPage } from './components/LandingPage';
import { LiveRadarPanel } from './components/LiveRadarPanel';
import { MindMapPage } from './components/MindMapPage';
import { OverlapTesterPanel } from './components/OverlapTesterPanel';
import { ProfilePanel } from './components/ProfilePanel';
import { ProjectMapTabs } from './components/ProjectMapTabs';
import { ProjectPlanPanel } from './components/ProjectPlanPanel';
import { ProjectsPanel } from './components/ProjectsPanel';
import { PublicPages } from './components/PublicPages';
import { StartScreen } from './components/StartScreen';
import { TeamChatPanel } from './components/TeamChatPanel';
import { TokensPanel } from './components/TokensPanel';
import { AuroraBackground } from './components/reactbits/AuroraBackground';
import { ToastStack, type ToastItem } from './components/reactbits/ToastStack';
import { useLiveUpdates } from './hooks/useLiveUpdates';
import { useTeamAlerts } from './hooks/useTeamAlerts';
import { api, ApiError } from './lib/api';
import { readConnectRequest } from './lib/connectRequest';
import { isSuperAdmin } from './lib/roles';
import {
  pathForAuthMode,
  pathForView,
  PROJECT_STORAGE_KEY,
  readStoredTab,
  REPO_STORAGE_KEY,
  resolveAuthModeFromPath,
  resolveViewFromPath,
  TAB_STORAGE_KEY,
  TOKEN_STORAGE_KEY,
  type TabKey,
  type ViewMode,
} from './lib/navigation';
import { playSound } from './lib/sound';
import type {
  AuthResponseDto,
  ContextItemDto,
  DeveloperActivitySummaryDto,
  NotifyFn,
  PatSummaryDto,
  PlanItemDto,
  ProjectSummaryDto,
  UserProfileDto,
} from './lib/types';

/** Lets the logo finish drawing. The dashboard loads its data meanwhile. */
const START_SCREEN_MS = 900;

export default function App() {
  const [token, setToken] = useState<string | null>(() => localStorage.getItem(TOKEN_STORAGE_KEY));
  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [authChecking, setAuthChecking] = useState<boolean>(
    Boolean(localStorage.getItem(TOKEN_STORAGE_KEY))
  );
  const [view, setViewState] = useState<ViewMode>(() =>
    resolveViewFromPath(window.location.pathname, Boolean(localStorage.getItem(TOKEN_STORAGE_KEY)))
  );
  const [starting, setStarting] = useState(
    () =>
      authChecking &&
      (view === 'dashboard' || view === 'mindmap') &&
      !window.matchMedia('(prefers-reduced-motion: reduce)').matches
  );
  const [authMode, setAuthMode] = useState<AuthScreenMode>(() =>
    resolveAuthModeFromPath(window.location.pathname)
  );

  // Kept in memory so it survives signing in, which changes the address.
  const [connectRequest] = useState(() => readConnectRequest(window.location.pathname, window.location.search));

  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  const [projects, setProjects] = useState<ProjectSummaryDto[]>([]);
  const [projectsLoaded, setProjectsLoaded] = useState(false);
  const [selectedProjectId, setSelectedProjectId] = useState<string | null>(
    () =>
      (view === 'mindmap' && new URLSearchParams(window.location.search).get('project')) ||
      localStorage.getItem(PROJECT_STORAGE_KEY)
  );
  const selectedProjectIdRef = useRef<string | null>(selectedProjectId);
  selectedProjectIdRef.current = selectedProjectId;
  const [repositoryName, setRepositoryName] = useState<string>(
    () => localStorage.getItem(REPO_STORAGE_KEY) || ''
  );
  const [activeTab, setActiveTabState] = useState<TabKey>(() => readStoredTab());

  const [developers, setDevelopers] = useState<DeveloperActivitySummaryDto[]>([]);
  const [planItems, setPlanItems] = useState<PlanItemDto[]>([]);
  const [events, setEvents] = useState<ContextItemDto[]>([]);
  const [pats, setPats] = useState<PatSummaryDto[]>([]);
  const [loadingData, setLoadingData] = useState(false);
  const [loadingProjects, setLoadingProjects] = useState(false);
  const [loadingPlan, setLoadingPlan] = useState(false);
  const [dataError, setDataError] = useState<string | null>(null);
  const [authError, setAuthError] = useState<string | null>(null);
  const [signOutReason, setSignOutReason] = useState<string | null>(null);
  const [authRetryTick, setAuthRetryTick] = useState(0);
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const tabContentRef = useRef<HTMLDivElement>(null);
  const projectsReqIdRef = useRef(0);
  const planReqIdRef = useRef(0);
  const dashboardReqIdRef = useRef(0);

  useEffect(() => {
    const timer = window.setTimeout(() => setStarting(false), START_SCREEN_MS);
    return () => window.clearTimeout(timer);
  }, []);

  const setActiveTab = useCallback((nextTab: TabKey) => {
    setActiveTabState(nextTab);
    localStorage.setItem(TAB_STORAGE_KEY, nextTab);
  }, []);

  const dismissToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const notify = useCallback<NotifyFn>((message, tone = 'info') => {
    if (tone === 'success') {
      playSound('additions');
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

  const usesProjects = user !== null && !isSuperAdmin(user.role);
  const loadsProjectData = usesProjects && (view === 'dashboard' || view === 'mindmap');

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
          if (err.errorCode === 'AUTH_ACCOUNT_DISABLED') {
            setSignOutReason(err.message);
            navigateView('auth');
          }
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
  }, [token, authRetryTick, handleLogout, navigateView]);

  useEffect(() => {
    if (token && loadsProjectData) {
      void loadProjects();
    }
  }, [token, loadsProjectData, loadProjects]);

  useEffect(() => {
    if (token && loadsProjectData && projectsLoaded) {
      void loadDashboardData();
    }
  }, [token, loadsProjectData, projectsLoaded, loadDashboardData]);

  const [latestMessageId, setLatestMessageId] = useState('');
  const [diagramChanges, setDiagramChanges] = useState(0);
  const hubState = useLiveUpdates({
    token,
    user,
    repositoryName,
    enabled: loadsProjectData,
    // The dashboard is usually open in another tab and already plays them.
    silent: view === 'mindmap',
    selectedProjectIdRef,
    setDevelopers,
    setEvents,
    setPlanItems,
    reloadDashboard: loadDashboardData,
    reloadProjects: loadProjects,
    onUnauthorized: () => setAuthRetryTick((n) => n + 1),
    onDiagramsChanged: () => setDiagramChanges((count) => count + 1),
    onMessage: (message) => setLatestMessageId(message.id),
    isReading: (message) =>
      view === 'dashboard' && activeTab === 'chat' && !message.planItemId && message.projectId === selectedProjectId,
    notify,
  });
  const messagesKey = `${hubState}:${latestMessageId}`;

  useTeamAlerts({
    token,
    user,
    repositoryName,
    developers,
    ready: projectsLoaded && !loadingData && view !== 'mindmap',
    notify,
  });

  function handleAuthenticated(auth: AuthResponseDto) {
    resetWorkspaceState();
    setAuthError(null);
    setSignOutReason(null);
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

  if (authChecking || starting) return <StartScreen />;

  if (token && !user && authError && (view === 'dashboard' || view === 'mindmap')) {
    return (
      <StartScreen
        error={authError}
        onRetry={() => setAuthRetryTick((n) => n + 1)}
        onSignOut={handleLogout}
      />
    );
  }

  const isAuthenticated = Boolean(token && user);

  if (connectRequest && token && user) {
    return (
      <>
        <AuroraBackground variant="dashboard" />
        <ConnectDevicePage
          request={connectRequest}
          token={token}
          user={user}
          onSwitchAccount={() => {
            handleLogout();
            navigateView('auth');
          }}
        />
      </>
    );
  }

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

  if (view === 'download' || view === 'docs' || view === 'updates' || view === 'help') {
    return (
      <PublicPages
        page={view}
        isAuthenticated={isAuthenticated}
        onNavigatePage={navigateView}
        onEnterDashboard={() => navigateView('dashboard')}
        onOpenAuth={() => navigateView('auth')}
      />
    );
  }

  if (view === 'auth' || !token || !user) {
    return (
      <AuthView
        initialMode={authMode}
        initialError={signOutReason}
        onModePathChange={(nextMode) => {
          setAuthMode(nextMode);
          const nextPath = pathForAuthMode(nextMode);
          if (window.location.pathname !== nextPath) {
            window.history.pushState(null, '', nextPath);
          }
        }}
        onAuthenticated={handleAuthenticated}
        onBackToLanding={() => {
          setSignOutReason(null);
          navigateView('home');
        }}
      />
    );
  }

  const activeTokenCount = pats.filter((p) => !p.isRevoked).length;
  const selectedProject = projects.find((p) => p.id === selectedProjectId);

  if (view === 'mindmap' && usesProjects) {
    return (
      <MindMapPage
        projectName={selectedProject?.name}
        items={planItems}
        developers={developers}
        loading={!projectsLoaded || loadingData || loadingPlan}
        error={dataError}
        onRetry={() => {
          void loadProjects();
          void loadDashboardData();
        }}
        onBack={() => navigateView('dashboard')}
        onOpenPlan={() => {
          setActiveTab('plan');
          navigateView('dashboard');
        }}
      />
    );
  }

  const tabGroups = usesProjects
    ? buildTabGroups({
        developers: developers.length,
        planItems: planItems.length,
        events: events.length,
        projects: projects.length,
        tokens: activeTokenCount,
      })
    : ADMIN_TAB_GROUPS;
  const allTabs = tabGroups.flatMap((g) => g.items);
  // A tab saved by another account, or one this role does not have, opens the first page instead.
  const activeMeta =
    activeTab === 'profile' ? PROFILE_TAB : (allTabs.find((t) => t.key === activeTab) ?? allTabs[0]);
  const resolvedTab = activeMeta.key;

  const sidebarProps = {
    groups: tabGroups,
    activeTab: resolvedTab,
    user,
    projects,
    selectedProjectId,
    onToggleCollapsed: () => setSidebarCollapsed((c) => !c),
    onSelectTab: setActiveTab,
    onSelectProject: handleSelectProject,
    onGoHome: () => navigateView('home'),
    onSignOut: handleLogout,
    onClose: () => setMobileMenuOpen(false),
  };

  return (
    <div className="relative flex min-h-screen text-zinc-100">
      <AuroraBackground variant="dashboard" />

      {usesProjects && repositoryName.trim() && <ConnectionNotice hubState={hubState} />}

      {/* Desktop Collapsible Left Sidebar */}
      <aside
        data-lenis-prevent=""
        className={`sticky top-0 z-30 hidden h-screen shrink-0 overflow-visible border-r border-white/[0.07] bg-[#0C0C0E] transition-all duration-200 lg:block ${
          sidebarCollapsed ? 'w-[68px]' : 'w-60'
        }`}
      >
        <DashboardSidebar collapsed={sidebarCollapsed} {...sidebarProps} />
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
            <DashboardSidebar collapsed={false} {...sidebarProps} />
          </aside>
        </div>
      )}

      {/* Fluid Full-Width Content Shell (no huge left/right void) */}
      <div className="relative z-10 flex min-w-0 flex-1 flex-col">
        <DashboardHeader
          title={activeMeta.label}
          subtitle={activeMeta.subtitle}
          showProject={usesProjects}
          repositoryName={repositoryName}
          hubState={hubState}
          loading={loadingData}
          onOpenMenu={() => setMobileMenuOpen(true)}
          onRefresh={() => void loadDashboardData()}
        />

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
                projectName={selectedProject?.name}
                memberCount={selectedProject?.memberCount}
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
                user={user}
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
                projectName={selectedProject?.name}
                items={planItems}
                loading={loadingData || loadingPlan}
                onRefresh={() => void loadPlanItems()}
                messagesKey={messagesKey}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'chat' && (
              <TeamChatPanel
                token={token}
                projectId={selectedProjectId}
                projectName={selectedProject?.name}
                refreshKey={messagesKey}
              />
            )}
            {resolvedTab === 'map' && (
              <ProjectMapTabs
                key={selectedProjectId}
                token={token}
                refreshKey={`${hubState}:${diagramChanges}`}
                onNotify={notify}
                projectId={selectedProjectId}
                projectName={selectedProject?.name}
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
                activePatCount={activeTokenCount}
                onUserUpdated={setUser}
                onOpenTokens={usesProjects ? () => setActiveTab('tokens') : undefined}
                onNotify={notify}
              />
            )}
            {resolvedTab === 'admin' && (
              <AdminPanel token={token} currentUserId={user.id} onNotify={notify} />
            )}
            {resolvedTab === 'downloads' && (
              <DownloadsAndSetupPanel />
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
            <span>© 2026 MyScrumMaster · AI Team Project Hub</span>
            {usesProjects && (
              <span>
                Active Project:{' '}
                <span className="font-medium text-zinc-300">
                  {selectedProject?.name || 'No project selected'}
                </span>
              </span>
            )}
          </div>
        </footer>
      </div>

      <ToastStack toasts={toasts} onDismiss={dismissToast} />
    </div>
  );
}
