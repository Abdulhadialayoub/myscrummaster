import { useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import {
  Activity,
  AlertTriangle,
  Bot,
  Check,
  CheckCircle2,
  FileCode2,
  GitBranch,
  ListTodo,
  Monitor,
  Play,
  Plus,
  Radio,
  RotateCcw,
  ShieldCheck,
  Square,
  UserPlus,
  Volume2,
  VolumeX,
} from 'lucide-react';
import { CustomSelect } from './reactbits/CustomSelect';
import {
  isSoundEnabled,
  playActivitySound,
  playConflictSound,
  playMemberJoinedSound,
  playSuccessSound,
} from '../lib/sound';

type DemoViewKey = 'radar' | 'plan' | 'mcp' | 'tray';

interface DemoDeveloper {
  id: string;
  name: string;
  initials: string;
  email: string;
  branch: string;
  status: 'Active' | 'Idle';
  statusLabel: string;
  task: string;
  lastPulse: string;
  files: {
    path: string;
    added: number;
    deleted: number;
    symbols: string[];
    conflict?: boolean;
  }[];
}

interface DemoTeamEvent {
  id: string;
  kind: 'conflict' | 'member' | 'activity' | 'plan';
  actor: string;
  title: string;
  detail: string;
  time: string;
  soundLabel: string;
}

interface DemoPlanTask {
  id: string;
  title: string;
  branch: string;
  owner: string;
  priority: 'Critical' | 'High' | 'Medium';
  status: 'To Do' | 'In Progress' | 'In Review' | 'Done';
}

interface DemoPromptScenario {
  id: string;
  prompt: string;
  toolName: string;
  score: string;
  matchedOwner: string;
  matchedBranch: string;
  agentReply: string;
}

const DEMO_DEVELOPERS: DemoDeveloper[] = [
  {
    id: 'abdulhadi',
    name: 'Abdulhadi',
    initials: 'AB',
    email: 'abdulhadi@acme.dev',
    branch: 'feature/auth',
    status: 'Active',
    statusLabel: 'Active',
    task: 'JWT authentication and refresh token rotation',
    lastPulse: '8s ago',
    files: [
      {
        path: 'Services/AuthService.cs',
        added: 84,
        deleted: 12,
        symbols: ['LoginAsync', 'RefreshTokenAsync'],
        conflict: true,
      },
      {
        path: 'Controllers/AuthController.cs',
        added: 19,
        deleted: 4,
        symbols: ['Login', 'Refresh'],
      },
    ],
  },
  {
    id: 'furkan-melih',
    name: 'Furkan Melih',
    initials: 'FM',
    email: 'furkan.melih@acme.dev',
    branch: 'feature/2fa-recovery',
    status: 'Active',
    statusLabel: 'Active',
    task: '2FA TOTP verification, AuthService session check, and Kanban plan module',
    lastPulse: '14s ago',
    files: [
      {
        path: 'Services/AuthService.cs',
        added: 42,
        deleted: 9,
        symbols: ['VerifyTwoFactorAsync', 'ValidateTokenAsync'],
        conflict: true,
      },
      {
        path: 'Controllers/TwoFactorController.cs',
        added: 51,
        deleted: 6,
        symbols: ['EnableAsync', 'VerifyRecoveryCodeAsync'],
      },
      {
        path: 'components/ProjectPlanPanel.tsx',
        added: 118,
        deleted: 21,
        symbols: ['handleDropTask', 'importMarkdownPlan'],
      },
    ],
  },
  {
    id: 'muratcan',
    name: 'Muratcan',
    initials: 'MU',
    email: 'muratcan@acme.dev',
    branch: 'feature/payment-webhook',
    status: 'Idle',
    statusLabel: 'Joined · Ready',
    task: 'Payment webhook signature verification and test setup',
    lastPulse: '2m ago',
    files: [
      {
        path: 'Controllers/WebhookController.cs',
        added: 27,
        deleted: 3,
        symbols: ['HandlePaymentEventAsync'],
      },
    ],
  },
];

const DEMO_LIVE_EVENTS: DemoTeamEvent[] = [
  {
    id: 'ev1',
    kind: 'conflict',
    actor: 'Abdulhadi & Furkan Melih',
    title: 'File conflict detected · Services/AuthService.cs',
    detail: 'Two developers are editing token methods inside AuthService.cs simultaneously.',
    time: 'just now',
    soundLabel: 'Conflict Alert Tone',
  },
  {
    id: 'ev2',
    kind: 'member',
    actor: 'Muratcan',
    title: 'Muratcan joined the project',
    detail: 'Connected with an invite code and checked out feature/payment-webhook.',
    time: '2m ago',
    soundLabel: 'Member Joined Chime',
  },
  {
    id: 'ev3',
    kind: 'activity',
    actor: 'Furkan Melih',
    title: 'Furkan Melih started actively coding',
    detail: 'Editing Controllers/TwoFactorController.cs on feature/2fa-recovery.',
    time: '4m ago',
    soundLabel: 'Activity Chime',
  },
  {
    id: 'ev4',
    kind: 'plan',
    actor: 'Furkan Melih',
    title: 'Furkan Melih moved a Kanban card to In Progress',
    detail: 'Markdown checklist import module entered active development.',
    time: '7m ago',
    soundLabel: 'Plan Chime',
  },
];

const INITIAL_PLAN_TASKS: DemoPlanTask[] = [
  {
    id: 't1',
    title: 'JWT Refresh Token Rotation',
    branch: 'feature/auth',
    owner: 'Abdulhadi',
    priority: 'Critical',
    status: 'In Progress',
  },
  {
    id: 't2',
    title: 'TOTP 2FA & Recovery Codes',
    branch: 'feature/2fa-recovery',
    owner: 'Furkan Melih',
    priority: 'High',
    status: 'In Progress',
  },
  {
    id: 't3',
    title: 'Kanban Drag-and-Drop & Assignee Picker',
    branch: 'feature/project-plan-kanban',
    owner: 'Furkan Melih',
    priority: 'High',
    status: 'In Review',
  },
  {
    id: 't4',
    title: 'Payment Webhook Signature Tests',
    branch: 'feature/payment-webhook',
    owner: 'Muratcan',
    priority: 'Medium',
    status: 'To Do',
  },
];

interface DemoTourStep {
  view: DemoViewKey;
  caption: string;
}

const TOUR_INTERVAL_MS = 3800;

const TOUR_STEPS: DemoTourStep[] = [
  {
    view: 'radar',
    caption: '1/4 · Live Conflict Radar catches parallel edits on AuthService.cs before push',
  },
  {
    view: 'mcp',
    caption: '2/4 · AI Agent calls brain_check_overlap and prevents duplicate implementation',
  },
  {
    view: 'plan',
    caption: '3/4 · Shared Kanban Plan stays synced across teammates & MCP tools',
  },
  {
    view: 'tray',
    caption: '4/4 · Windows System Tray fires instant background alert',
  },
];

const MCP_SCENARIOS: DemoPromptScenario[] = [
  {
    id: 'auth',
    prompt: '"Before adding 2FA token validation to AuthService, is anyone else touching it?"',
    toolName: 'brain_check_overlap',
    score: '94%',
    matchedOwner: 'Abdulhadi & Furkan Melih',
    matchedBranch: 'feature/auth · feature/2fa-recovery',
    agentReply:
      'Abdulhadi (LoginAsync, RefreshTokenAsync) and Furkan Melih (VerifyTwoFactorAsync) are actively editing AuthService.cs. Paused duplicate edits and suggested aligning on a shared signature.',
  },
  {
    id: 'kanban',
    prompt: '"Add drag-and-drop cards to the Project Plan view—whose branch does that touch?"',
    toolName: 'brain_check_overlap',
    score: '88%',
    matchedOwner: 'Furkan Melih',
    matchedBranch: 'feature/project-plan-kanban',
    agentReply:
      'Furkan Melih is actively editing components/ProjectPlanPanel.tsx. Extend the existing handleDropTask helper instead of creating a conflicting change.',
  },
  {
    id: 'webhook',
    prompt: '"Has anyone already claimed the payment webhook controller endpoint?"',
    toolName: 'brain_claim_task + brain_get_project_plan',
    score: '79%',
    matchedOwner: 'Muratcan',
    matchedBranch: 'feature/payment-webhook',
    agentReply:
      'Muratcan just joined the project and claimed WebhookController.cs on feature/payment-webhook. You can build parallel tests against the IWebhookVerifier interface.',
  },
];

const STATUS_SEQUENCE: DemoPlanTask['status'][] = ['To Do', 'In Progress', 'In Review', 'Done'];

const QUICK_NEW_TASKS: Omit<DemoPlanTask, 'id'>[] = [
  {
    title: 'SignalR Member Joined Notification Test',
    branch: 'feature/realtime-alerts',
    owner: 'Muratcan',
    priority: 'High',
    status: 'To Do',
  },
  {
    title: 'Rate Limit Error Code Improvements',
    branch: 'feature/api-errors',
    owner: 'Furkan Melih',
    priority: 'Medium',
    status: 'To Do',
  },
];

const MAX_DEMO_TASKS = 12;
const PLAN_NOTICE_TIMEOUT_MS = 4000;

const PRIORITY_BADGE_CLASS: Record<DemoPlanTask['priority'], string> = {
  Critical: 'bg-red-500/15 text-red-400',
  High: 'bg-amber-500/15 text-amber-400',
  Medium: 'bg-white/[0.06] text-zinc-400',
};

const STATUS_DOT_CLASS: Record<DemoPlanTask['status'], string> = {
  'To Do': 'bg-zinc-500',
  'In Progress': 'bg-amber-400',
  'In Review': 'bg-emerald-400',
  Done: 'bg-emerald-500',
};

function ownerInitials(owner: string): string {
  const parts = owner.trim().split(/\s+/).filter(Boolean);
  if (parts.length > 1) {
    return `${parts[0]?.charAt(0) ?? ''}${parts[1]?.charAt(0) ?? ''}`.toUpperCase();
  }
  return owner.trim().slice(0, 2).toUpperCase();
}

function isSamePlanAsInitial(tasks: DemoPlanTask[]): boolean {
  if (tasks.length !== INITIAL_PLAN_TASKS.length) return false;
  return tasks.every((task, index) => {
    const initial = INITIAL_PLAN_TASKS[index];
    return task.id === initial.id && task.status === initial.status;
  });
}

export function InteractiveProductDemo() {
  const [activeView, setActiveView] = useState<DemoViewKey>('radar');
  const [selectedDevId, setSelectedDevId] = useState<string>('abdulhadi');
  const [selectedEventIdx, setSelectedEventIdx] = useState<number>(0);
  const [planTasks, setPlanTasks] = useState<DemoPlanTask[]>(INITIAL_PLAN_TASKS);
  const [planNotice, setPlanNotice] = useState<{ id: number; text: string } | null>(null);
  const [lastAddedTaskId, setLastAddedTaskId] = useState<string | null>(null);
  const [newTaskTitle, setNewTaskTitle] = useState<string>('');
  const [newTaskOwner, setNewTaskOwner] = useState<string>('Muratcan');
  const [selectedPromptId, setSelectedPromptId] = useState<string>('auth');
  const [trayConflictMode, setTrayConflictMode] = useState<boolean>(true);
  const [traySoundOn, setTraySoundOn] = useState<boolean>(true);
  const [demoSoundOn, setDemoSoundOn] = useState<boolean>(() => isSoundEnabled());
  const [tourPlaying, setTourPlaying] = useState<boolean>(false);
  const [tourStepIdx, setTourStepIdx] = useState<number>(0);

  const stageRef = useRef<HTMLDivElement>(null);
  const todoListRef = useRef<HTMLDivElement>(null);
  const planNoticeIdRef = useRef(0);
  const demoTaskSeqRef = useRef(0);

  const selectedDev = DEMO_DEVELOPERS.find((d) => d.id === selectedDevId) ?? DEMO_DEVELOPERS[0];
  const selectedEvent = DEMO_LIVE_EVENTS[selectedEventIdx] ?? DEMO_LIVE_EVENTS[0];
  const selectedScenario =
    MCP_SCENARIOS.find((s) => s.id === selectedPromptId) ?? MCP_SCENARIOS[0];
  const activeTourStep = TOUR_STEPS[tourStepIdx] ?? TOUR_STEPS[0];

  useEffect(() => {
    if (!tourPlaying) return;
    const step = TOUR_STEPS[tourStepIdx] ?? TOUR_STEPS[0];
    setActiveView(step.view);
    if (step.view === 'radar') {
      setSelectedDevId('abdulhadi');
      setSelectedEventIdx(0);
    } else if (step.view === 'mcp') {
      setSelectedPromptId('auth');
    } else if (step.view === 'tray') {
      setTrayConflictMode(true);
    }
  }, [tourPlaying, tourStepIdx]);

  useEffect(() => {
    if (!tourPlaying) return;
    const intervalId = window.setInterval(() => {
      setTourStepIdx((prev) => (prev + 1) % TOUR_STEPS.length);
    }, TOUR_INTERVAL_MS);
    return () => window.clearInterval(intervalId);
  }, [tourPlaying]);

  useEffect(() => {
    const el = stageRef.current;
    if (!el || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    gsap.fromTo(
      el,
      { opacity: 0, y: 8 },
      { opacity: 1, y: 0, duration: 0.24, ease: 'power2.out', clearProps: 'transform' }
    );
  }, [activeView]);

  useEffect(() => {
    if (!planNotice) return;
    const timer = window.setTimeout(() => setPlanNotice(null), PLAN_NOTICE_TIMEOUT_MS);
    return () => window.clearTimeout(timer);
  }, [planNotice]);

  useEffect(() => {
    if (!lastAddedTaskId) return;

    const list = todoListRef.current;
    if (list) {
      const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      list.scrollTo({ top: 0, behavior: reduceMotion ? 'auto' : 'smooth' });
    }

    const timer = window.setTimeout(() => setLastAddedTaskId(null), 3200);
    return () => window.clearTimeout(timer);
  }, [lastAddedTaskId]);

  function pushPlanNotice(text: string) {
    planNoticeIdRef.current += 1;
    setPlanNotice({ id: planNoticeIdRef.current, text });
  }

  function playDemoEventSound(kind: DemoTeamEvent['kind']) {
    if (!demoSoundOn) return;

    switch (kind) {
      case 'conflict':
        playConflictSound(true);
        break;
      case 'member':
        playMemberJoinedSound(true);
        break;
      case 'activity':
        playActivitySound(true);
        break;
      case 'plan':
        playSuccessSound(true);
        break;
    }
  }

  function stopTour() {
    if (tourPlaying) setTourPlaying(false);
  }

  function toggleTour() {
    if (tourPlaying) {
      setTourPlaying(false);
      return;
    }
    setTourStepIdx(0);
    setTourPlaying(true);
  }

  function selectViewManually(view: DemoViewKey) {
    stopTour();
    setActiveView(view);
  }

  function showNextDemoEvent() {
    stopTour();
    const nextIndex = (selectedEventIdx + 1) % DEMO_LIVE_EVENTS.length;
    const nextEvent = DEMO_LIVE_EVENTS[nextIndex];
    setSelectedEventIdx(nextIndex);
    if (nextEvent) playDemoEventSound(nextEvent.kind);
  }

  function toggleDemoSound() {
    const next = !demoSoundOn;
    setDemoSoundOn(next);
    if (next) playActivitySound(true);
  }

  function cycleTaskStatus(taskId: string) {
    stopTour();
    const current = planTasks.find((t) => t.id === taskId);
    if (!current) return;

    const idx = STATUS_SEQUENCE.indexOf(current.status);
    const nextStatus = STATUS_SEQUENCE[(idx + 1) % STATUS_SEQUENCE.length];

    setPlanTasks((prev) =>
      prev.map((t) => (t.id === taskId ? { ...t, status: nextStatus } : t))
    );
    pushPlanNotice(`Moved "${current.title}" → ${nextStatus}`);
    if (demoSoundOn) playActivitySound(true);
  }

  function handleAddDemoTask() {
    stopTour();
    if (planTasks.length >= MAX_DEMO_TASKS) {
      pushPlanNotice(`Demo card limit (${MAX_DEMO_TASKS}) reached · Reset demo`);
      return;
    }

    const trimmed = newTaskTitle.trim();
    const fallback = QUICK_NEW_TASKS[planTasks.length % QUICK_NEW_TASKS.length];
    const owner = newTaskOwner || fallback.owner;
    const title = trimmed || fallback.title;
    const branch =
      owner === 'Abdulhadi'
        ? 'feature/auth'
        : owner === 'Furkan Melih'
          ? 'feature/2fa-recovery'
          : 'feature/payment-webhook';

    const created: DemoPlanTask = {
      id: `demo-${Date.now()}-${(demoTaskSeqRef.current += 1)}`,
      title,
      branch,
      owner,
      priority: 'High',
      status: 'To Do',
    };
    setPlanTasks((prev) => [created, ...prev]);
    setLastAddedTaskId(created.id);
    setNewTaskTitle('');
    pushPlanNotice(`Added "${created.title}" (${created.owner}) · Sound ready`);
    if (demoSoundOn) playSuccessSound(true);
  }

  function resetDemoPlan() {
    stopTour();
    setPlanTasks(INITIAL_PLAN_TASKS);
    setLastAddedTaskId(null);
    setNewTaskTitle('');
    pushPlanNotice('Demo board reset to initial state');
  }

  const views: { key: DemoViewKey; label: string; icon: typeof Radio }[] = [
    { key: 'radar', label: 'Live Radar', icon: Radio },
    { key: 'plan', label: 'Project Plan', icon: ListTodo },
    { key: 'mcp', label: 'AI Agent (MCP)', icon: Bot },
    { key: 'tray', label: 'Windows Tray', icon: Monitor },
  ];

  return (
    <div className="msm-demo-shell mx-auto w-full max-w-6xl overflow-hidden rounded-2xl border border-white/[0.10] bg-[#0C0C0E] shadow-[0_32px_90px_-24px_rgba(0,0,0,0.85)]">
      {/* Top Window Chrome + Demo Tab Switcher */}
      <div className="flex flex-wrap items-center justify-between gap-2.5 border-b border-white/[0.08] bg-[#111113] px-3 py-2.5 sm:px-4 sm:py-3">
        <div className="flex min-w-0 items-center gap-2.5">
          <div className="flex shrink-0 items-center gap-1.5" aria-hidden="true">
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
          </div>
          <span className="inline-flex min-w-0 items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 font-mono text-[10px] text-zinc-400">
            <span
              aria-hidden="true"
              className="h-1.5 w-1.5 shrink-0 rounded-full bg-emerald-400"
            />
            <span className="truncate">msm.local/workspace · SignalR Live</span>
          </span>
        </div>

        {/* Guided Tour & Audio Controls */}
        <div className="flex shrink-0 items-center gap-1.5 xl:order-3">
          <button
            type="button"
            onClick={toggleTour}
            aria-pressed={tourPlaying}
            aria-label={tourPlaying ? 'Stop guided product tour' : 'Start guided product tour'}
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-[11px] font-medium transition ${
              tourPlaying
                ? 'border-emerald-500/35 bg-emerald-500/[0.12] text-emerald-300 hover:border-emerald-500/50'
                : 'border-white/[0.12] bg-white/[0.04] text-zinc-200 hover:border-white/[0.22] hover:bg-white/[0.08]'
            }`}
          >
            {tourPlaying ? (
              <>
                <Square className="h-2.5 w-2.5 fill-current" />
                <span>Stop Tour</span>
              </>
            ) : (
              <>
                <Play className="h-2.5 w-2.5 fill-current text-emerald-400" />
                <span>Auto-Play Tour</span>
              </>
            )}
          </button>

          <button
            type="button"
            onClick={toggleDemoSound}
            aria-pressed={demoSoundOn}
            aria-label={demoSoundOn ? 'Mute demo alert sounds' : 'Unmute demo alert sounds'}
            title={demoSoundOn ? 'Mute demo sounds' : 'Unmute demo sounds'}
            className={`inline-flex items-center gap-1.5 rounded-full border px-2 py-1 text-[11px] transition sm:px-2.5 ${
              demoSoundOn
                ? 'border-emerald-500/25 bg-emerald-500/[0.08] text-emerald-400 hover:border-emerald-500/40'
                : 'border-white/[0.10] bg-white/[0.04] text-zinc-400 hover:text-zinc-200'
            }`}
          >
            {demoSoundOn ? <Volume2 className="h-3 w-3" /> : <VolumeX className="h-3 w-3" />}
            <span className="hidden sm:inline">{demoSoundOn ? 'Sound On' : 'Muted'}</span>
          </button>
        </div>

        {/* Interactive Feature Switcher */}
        <div
          role="tablist"
          aria-label="Interactive product views"
          className="flex w-full flex-wrap items-center gap-1 rounded-lg border border-white/[0.08] bg-[#09090B] p-1 xl:order-2 xl:w-auto"
        >
          {views.map((v) => {
            const Icon = v.icon;
            const active = activeView === v.key;
            return (
              <button
                key={v.key}
                type="button"
                role="tab"
                aria-selected={active}
                onClick={() => selectViewManually(v.key)}
                className={`inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs font-medium transition ${
                  active
                    ? 'bg-zinc-100 text-zinc-950'
                    : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-100'
                }`}
              >
                <Icon className="h-3 w-3 shrink-0" />
                <span>{v.label}</span>
              </button>
            );
          })}
        </div>
      </div>

      {/* Slim Guided Tour Caption & 4-Segment Progress Bar */}
      {tourPlaying && (
        <div
          role="status"
          aria-live="polite"
          className="flex flex-wrap items-center justify-between gap-2.5 border-b border-white/[0.08] bg-[#0D0D0F] px-3.5 py-2 sm:px-4"
        >
          <div className="flex min-w-0 items-center gap-2 text-xs text-zinc-200">
            <span className="relative flex h-2 w-2 shrink-0" aria-hidden="true">
              <span className="msm-pulse-ring absolute inline-flex h-full w-full rounded-full bg-emerald-400" />
              <span className="relative inline-flex h-2 w-2 rounded-full bg-emerald-400" />
            </span>
            <span className="min-w-0 break-words font-medium">{activeTourStep.caption}</span>
          </div>

          <div
            className="flex shrink-0 items-center gap-1.5"
            aria-label={`Guided tour step ${tourStepIdx + 1} of ${TOUR_STEPS.length}`}
          >
            {TOUR_STEPS.map((step, idx) => (
              <span
                key={step.view}
                aria-hidden="true"
                className={`h-1.5 w-6 rounded-full transition-colors duration-300 sm:w-7 ${
                  idx === tourStepIdx
                    ? 'bg-emerald-400'
                    : idx < tourStepIdx
                      ? 'bg-emerald-400/40'
                      : 'bg-white/[0.12]'
                }`}
              />
            ))}
          </div>
        </div>
      )}

      {/* Product Stage */}
      <div className="grid min-h-[430px] lg:grid-cols-12">
        {/* Mini App Sidebar */}
        <aside className="hidden border-r border-white/[0.07] bg-[#0A0A0C] p-4 lg:col-span-3 lg:flex lg:flex-col lg:justify-between">
          <div>
            <div className="mb-4 flex items-center gap-2 px-2">
              <div className="flex h-6 w-6 items-center justify-center rounded-md border border-white/[0.10] bg-[#111113] text-zinc-100">
                <GitBranch className="h-3.5 w-3.5" />
              </div>
              <div>
                <span className="text-xs font-semibold text-zinc-100">MyScrumMaster</span>
                <div className="font-mono text-[10px] text-zinc-500">3 members · live stream</div>
              </div>
            </div>
            <div className="px-2 pb-2 text-[10px] font-semibold uppercase tracking-wider text-zinc-500">
              Workspace
            </div>
            <div className="space-y-1">
              {views.map((v) => {
                const Icon = v.icon;
                const active = activeView === v.key;
                return (
                  <button
                    key={v.key}
                    type="button"
                    onClick={() => selectViewManually(v.key)}
                    className={`flex w-full items-center justify-between rounded-lg px-2.5 py-2 text-xs transition ${
                      active
                        ? 'bg-white/[0.08] font-medium text-white'
                        : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-200'
                    }`}
                  >
                    <span className="inline-flex items-center gap-2">
                      <Icon className="h-3.5 w-3.5" />
                      {v.label}
                    </span>
                    {v.key === 'radar' && (
                      <span className="rounded bg-red-500/15 px-1.5 py-0.5 text-[10px] text-red-400">
                        1 Conflict
                      </span>
                    )}
                  </button>
                );
              })}
            </div>
          </div>

          <div className="space-y-2">
            <div className="rounded-lg border border-white/[0.06] bg-[#111113] p-2.5 text-[11px] text-zinc-400">
              <div className="flex items-center justify-between text-zinc-200">
                <span className="font-medium">Team Pulse</span>
                <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
              </div>
              <p className="mt-1 text-[10px] text-zinc-500">
                Abdulhadi and Furkan Melih are actively coding · Muratcan just joined.
              </p>
            </div>
          </div>
        </aside>

        {/* Interactive Content Stage */}
        <div ref={stageRef} className="min-w-0 p-4 sm:p-5 lg:col-span-9">
          {/* 1. LIVE RADAR */}
          {activeView === 'radar' && (
            <div className="space-y-4">
              {/* Live Event Banner + Event Switcher */}
              <div className="flex flex-col gap-2 rounded-xl border border-white/[0.08] bg-[#111113] p-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex min-w-0 items-center gap-2 text-xs">
                    {selectedEvent.kind === 'conflict' && (
                      <AlertTriangle className="h-3.5 w-3.5 shrink-0 text-red-400" />
                    )}
                    {selectedEvent.kind === 'member' && (
                      <UserPlus className="h-3.5 w-3.5 shrink-0 text-emerald-400" />
                    )}
                    {selectedEvent.kind === 'activity' && (
                      <Activity className="h-3.5 w-3.5 shrink-0 text-amber-400" />
                    )}
                    {selectedEvent.kind === 'plan' && (
                      <ListTodo className="h-3.5 w-3.5 shrink-0 text-zinc-200" />
                    )}
                    <span className="truncate font-medium text-zinc-100">
                      {selectedEvent.title}
                    </span>
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() => playDemoEventSound(selectedEvent.kind)}
                      disabled={!demoSoundOn}
                      title={
                        demoSoundOn
                          ? 'Preview this alert sound'
                          : 'Demo audio is muted · unmute first'
                      }
                      className="inline-flex items-center gap-1 rounded-full border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] text-zinc-400 transition hover:border-emerald-500/30 hover:text-emerald-300 disabled:cursor-not-allowed disabled:opacity-45"
                    >
                      <Play className="h-2.5 w-2.5" />
                      {selectedEvent.soundLabel}
                    </button>
                    <button
                      type="button"
                      onClick={showNextDemoEvent}
                      className="rounded-md border border-white/[0.10] bg-white/[0.04] px-2 py-1 text-[10px] font-medium text-zinc-200 transition hover:bg-white/[0.08]"
                    >
                      Next Event →
                    </button>
                  </div>
                </div>
                <p className="text-[11px] text-zinc-400">{selectedEvent.detail}</p>
              </div>

              <div className="grid gap-4 lg:grid-cols-12">
                <div className="min-w-0 space-y-2 lg:col-span-6">
                  {DEMO_DEVELOPERS.map((dev) => {
                    const isSelected = dev.id === selectedDev.id;
                    const hasConflict = dev.files.some((f) => f.conflict);
                    return (
                      <button
                        key={dev.id}
                        type="button"
                        onClick={() => {
                          stopTour();
                          setSelectedDevId(dev.id);
                        }}
                        className={`w-full rounded-xl border p-3 text-left transition ${
                          isSelected
                            ? 'border-white/25 bg-[#141417]'
                            : 'border-white/[0.07] bg-[#111113] hover:border-white/[0.15]'
                        }`}
                      >
                        <div className="flex items-center justify-between gap-2">
                          <div className="flex min-w-0 items-center gap-2.5">
                            <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[10px] font-semibold text-zinc-200">
                              {dev.initials}
                            </div>
                            <div className="min-w-0">
                              <div className="text-xs font-medium text-zinc-100">{dev.name}</div>
                              <div className="truncate font-mono text-[10px] text-zinc-500">
                                {dev.branch}
                              </div>
                            </div>
                          </div>
                          <div className="flex shrink-0 items-center gap-1.5">
                            {hasConflict && (
                              <span className="rounded border border-red-500/25 bg-red-500/[0.08] px-1.5 py-0.5 text-[10px] text-red-400">
                                Conflict
                              </span>
                            )}
                            <span className="inline-flex items-center gap-1 rounded-full border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] text-zinc-300">
                              <span
                                className={`h-1.5 w-1.5 rounded-full ${
                                  dev.status === 'Active' ? 'bg-emerald-400' : 'bg-amber-400'
                                }`}
                              />
                              {dev.statusLabel}
                            </span>
                          </div>
                        </div>
                        <p className="mt-1.5 truncate text-[11px] text-zinc-400">{dev.task}</p>
                      </button>
                    );
                  })}
                </div>

                {/* Inline Inspector */}
                <div className="min-w-0 rounded-xl border border-white/[0.08] bg-[#111113] p-4 lg:col-span-6">
                  <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] pb-3">
                    <div className="min-w-0">
                      <div className="truncate text-xs font-semibold text-zinc-100">
                        {selectedDev.name} · Code Metadata
                      </div>
                      <div className="truncate font-mono text-[10px] text-zinc-500">
                        {selectedDev.email} · {selectedDev.lastPulse}
                      </div>
                    </div>
                    <span className="shrink-0 rounded border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-[10px] text-zinc-300">
                      {selectedDev.branch}
                    </span>
                  </div>

                  <div className="mt-3 rounded-lg border border-white/[0.06] bg-[#09090B] p-2.5 text-[11px] text-zinc-300">
                    <span className="text-zinc-500">Active Work:</span> {selectedDev.task}
                  </div>

                  <div className="mt-3 space-y-2">
                    <div className="text-[11px] font-medium text-zinc-400">
                      Touched Files &amp; Symbols (No raw code uploaded)
                    </div>
                    {selectedDev.files.map((f) => (
                      <div
                        key={f.path}
                        className={`rounded-lg border p-2.5 text-xs ${
                          f.conflict
                            ? 'border-red-500/25 bg-red-500/[0.06]'
                            : 'border-white/[0.07] bg-[#09090B]'
                        }`}
                      >
                        <div className="flex items-center justify-between gap-2">
                          <code className="inline-flex min-w-0 items-center gap-1.5 truncate font-mono text-[11px] text-zinc-200">
                            <FileCode2 className="h-3 w-3 shrink-0 text-zinc-500" />
                            <span className="truncate">{f.path}</span>
                          </code>
                          <span className="shrink-0 tabular-nums font-mono text-[10px]">
                            <span className="text-emerald-400">+{f.added}</span>{' '}
                            <span className="text-red-400">-{f.deleted}</span>
                          </span>
                        </div>
                        <div className="mt-1.5 flex flex-wrap gap-1">
                          {f.symbols.map((sym) => (
                            <code
                              key={sym}
                              className="rounded border border-white/[0.08] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400"
                            >
                              {sym}()
                            </code>
                          ))}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            </div>
          )}

          {/* 2. PROJECT PLAN KANBAN */}
          {activeView === 'plan' && (
            <div className="space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="text-xs text-zinc-400">
                  Click any card to advance its stage or add a sample task. Columns scroll
                  independently.
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  <span
                    role="status"
                    aria-live="polite"
                    className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] ${
                      planNotice
                        ? 'border-emerald-500/25 bg-emerald-500/[0.08] text-emerald-400'
                        : 'sr-only'
                    }`}
                  >
                    {planNotice && (
                      <>
                        <CheckCircle2 className="h-3 w-3 shrink-0" />
                        <span className="max-w-[260px] truncate">{planNotice.text}</span>
                      </>
                    )}
                  </span>
                  <span className="font-mono text-[10px] text-zinc-500">
                    {planTasks.length}/{MAX_DEMO_TASKS} cards
                  </span>
                  <button
                    type="button"
                    onClick={resetDemoPlan}
                    disabled={isSamePlanAsInitial(planTasks)}
                    className="inline-flex items-center gap-1 rounded-md border border-white/[0.10] bg-white/[0.04] px-2 py-1 text-[11px] font-medium text-zinc-300 transition hover:bg-white/[0.08] disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    <RotateCcw className="h-3 w-3" />
                    Reset Demo
                  </button>
                </div>
              </div>

              {/* Interactive Quick Add Task Bar */}
              <div className="flex flex-col gap-2 rounded-xl border border-white/[0.08] bg-[#111113] p-2.5 sm:flex-row sm:items-center">
                <input
                  type="text"
                  value={newTaskTitle}
                  onChange={(e) => setNewTaskTitle(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      handleAddDemoTask();
                    }
                  }}
                  maxLength={90}
                  placeholder="e.g. Persist notification sound preferences..."
                  className="min-w-0 flex-1 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs text-zinc-100 placeholder:text-zinc-600 focus:border-white/25 focus:outline-none"
                />
                <div className="flex items-center gap-2">
                  <CustomSelect
                    value={newTaskOwner}
                    onChange={setNewTaskOwner}
                    ariaLabel="Task Assignee"
                    size="sm"
                    surface="base"
                    className="w-36"
                    options={[
                      { value: 'Abdulhadi', label: 'Abdulhadi' },
                      { value: 'Furkan Melih', label: 'Furkan Melih' },
                      { value: 'Muratcan', label: 'Muratcan' },
                    ]}
                  />
                  <button
                    type="button"
                    onClick={handleAddDemoTask}
                    className="inline-flex shrink-0 items-center gap-1 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Add Task
                  </button>
                </div>
              </div>

              <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
                {STATUS_SEQUENCE.map((columnStatus) => {
                  const colTasks = planTasks.filter((t) => t.status === columnStatus);
                  return (
                    <div
                      key={columnStatus}
                      className="flex min-w-0 flex-col rounded-xl border border-white/[0.07] bg-[#111113] p-3"
                    >
                      <div className="mb-2.5 flex items-center justify-between gap-2 text-xs">
                        <span className="inline-flex min-w-0 items-center gap-1.5 font-medium text-zinc-200">
                          <span
                            className={`h-1.5 w-1.5 shrink-0 rounded-full ${STATUS_DOT_CLASS[columnStatus]}`}
                          />
                          <span className="truncate">{columnStatus}</span>
                        </span>
                        <span className="shrink-0 rounded bg-white/[0.05] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400">
                          {colTasks.length}
                        </span>
                      </div>

                      <div
                        ref={columnStatus === 'To Do' ? todoListRef : undefined}
                        data-lenis-prevent=""
                        className="msm-scrollbar -mr-1 max-h-[272px] min-h-0 space-y-2 overflow-y-auto overscroll-contain pr-1"
                      >
                        {colTasks.length === 0 ? (
                          <div className="rounded-lg border border-dashed border-white/[0.07] px-2 py-5 text-center text-[11px] text-zinc-600">
                            Empty column
                          </div>
                        ) : (
                          colTasks.map((task) => (
                            <button
                              key={task.id}
                              type="button"
                              onClick={() => cycleTaskStatus(task.id)}
                              title={`${task.title} · ${task.owner}`}
                              className={`group w-full rounded-lg border bg-[#09090B] p-2.5 text-left transition hover:border-white/[0.20] ${
                                task.id === lastAddedTaskId
                                  ? 'border-emerald-500/35 ring-1 ring-emerald-500/20'
                                  : 'border-white/[0.07]'
                              }`}
                            >
                              <div className="flex items-start justify-between gap-2">
                                <span
                                  className={`shrink-0 rounded px-1.5 py-0.5 text-[9px] font-medium ${PRIORITY_BADGE_CLASS[task.priority]}`}
                                >
                                  {task.priority}
                                </span>
                                <span className="shrink-0 text-[10px] text-zinc-600 transition group-hover:text-zinc-300">
                                  Advance →
                                </span>
                              </div>
                              <div className="mt-1.5 line-clamp-2 text-xs leading-snug font-medium break-words text-zinc-100">
                                {task.title}
                              </div>
                              <div className="mt-2 space-y-1 border-t border-white/[0.05] pt-1.5">
                                <div className="flex min-w-0 items-center gap-1.5 text-[10px] text-zinc-300">
                                  <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[8px] font-semibold text-zinc-300">
                                    {ownerInitials(task.owner)}
                                  </span>
                                  <span className="truncate">{task.owner}</span>
                                </div>
                                <div className="truncate font-mono text-[10px] text-zinc-500">
                                  {task.branch}
                                </div>
                              </div>
                            </button>
                          ))
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          {/* 3. AI AGENT MCP */}
          {activeView === 'mcp' && (
            <div className="space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                <span className="text-zinc-400">
                  Pick a sample overlap check from Antigravity, Cursor, or Claude Code:
                </span>
              </div>

              <div className="flex flex-wrap gap-2">
                {MCP_SCENARIOS.map((sc) => {
                  const active = sc.id === selectedScenario.id;
                  return (
                    <button
                      key={sc.id}
                      type="button"
                      onClick={() => {
                        stopTour();
                        setSelectedPromptId(sc.id);
                      }}
                      className={`rounded-lg border px-3 py-1.5 text-left text-xs transition ${
                        active
                          ? 'border-white/25 bg-white/[0.08] text-white'
                          : 'border-white/[0.07] bg-[#111113] text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200'
                      }`}
                    >
                      {sc.prompt}
                    </button>
                  );
                })}
              </div>

              <div className="rounded-xl border border-white/[0.08] bg-[#111113] p-4">
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/[0.06] pb-3">
                  <div className="flex items-center gap-2 text-xs font-medium text-zinc-200">
                    <Bot className="h-4 w-4 text-emerald-400" />
                    MCP Tool Call:{' '}
                    <code className="font-mono text-zinc-100">{selectedScenario.toolName}()</code>
                  </div>
                  <span className="rounded-full border border-emerald-500/25 bg-emerald-500/[0.08] px-2.5 py-0.5 font-mono text-[11px] text-emerald-400">
                    Match: {selectedScenario.score}
                  </span>
                </div>

                <div className="mt-3 space-y-2.5 text-xs">
                  <div className="flex flex-wrap items-center gap-2 text-zinc-400">
                    <span>Affected Teammate:</span>
                    <span className="rounded border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-medium text-zinc-200">
                      {selectedScenario.matchedOwner}
                    </span>
                    <span className="font-mono text-[11px] text-zinc-500">
                      ({selectedScenario.matchedBranch})
                    </span>
                  </div>
                  <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 leading-relaxed text-zinc-300">
                    {selectedScenario.agentReply}
                  </div>
                </div>
              </div>
            </div>
          )}

          {/* 4. WINDOWS SYSTEM TRAY PREVIEW */}
          {activeView === 'tray' && (
            <div className="flex flex-col justify-between gap-4">
              <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                <span className="text-zinc-400">
                  Background <code className="font-mono text-zinc-200">msm-tray.exe</code> desktop
                  notifications and sound controls
                </span>
                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => {
                      const next = !traySoundOn;
                      setTraySoundOn(next);
                      if (next) playDemoEventSound(trayConflictMode ? 'conflict' : 'member');
                    }}
                    aria-pressed={traySoundOn}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.08]"
                  >
                    {traySoundOn ? (
                      <Volume2 className="h-3.5 w-3.5 text-emerald-400" />
                    ) : (
                      <VolumeX className="h-3.5 w-3.5 text-zinc-500" />
                    )}
                    Sound: {traySoundOn ? 'On' : 'Muted'}
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      stopTour();
                      const next = !trayConflictMode;
                      setTrayConflictMode(next);
                      if (traySoundOn) playDemoEventSound(next ? 'conflict' : 'member');
                    }}
                    className="rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.08]"
                  >
                    Scenario: {trayConflictMode ? 'Conflict Alert' : 'Muratcan Joined'}
                  </button>
                </div>
              </div>

              <div className="flex flex-col items-end justify-end rounded-xl border border-white/[0.07] bg-[#09090B] p-5">
                <div className="w-full max-w-sm space-y-3">
                  {/* Native Balloon Notification */}
                  {trayConflictMode ? (
                    <div className="w-full rounded-xl border border-red-500/25 bg-[#141417] p-3.5 shadow-xl">
                      <div className="flex items-center justify-between gap-2 text-xs font-semibold text-red-400">
                        <span className="inline-flex items-center gap-2">
                          <AlertTriangle className="h-3.5 w-3.5" />
                          MyScrumMaster — Conflict Warning
                        </span>
                        {traySoundOn && (
                          <button
                            type="button"
                            onClick={() => playDemoEventSound('conflict')}
                            title="Preview alert tone"
                            className="rounded bg-red-500/15 px-1.5 py-0.5 text-[10px] font-normal transition hover:bg-red-500/25"
                          >
                            Exclamation Tone
                          </button>
                        )}
                      </div>
                      <p className="mt-1 text-xs text-zinc-300">
                        Abdulhadi and Furkan Melih are making parallel edits to{' '}
                        <code className="font-mono text-zinc-100">Services/AuthService.cs</code>.
                      </p>
                    </div>
                  ) : (
                    <div className="w-full rounded-xl border border-emerald-500/25 bg-[#141417] p-3.5 shadow-xl">
                      <div className="flex items-center justify-between gap-2 text-xs font-semibold text-emerald-400">
                        <span className="inline-flex items-center gap-2">
                          <ShieldCheck className="h-3.5 w-3.5" />
                          MyScrumMaster — Team Synced
                        </span>
                        {traySoundOn && (
                          <button
                            type="button"
                            onClick={() => playDemoEventSound('member')}
                            title="Preview welcome tone"
                            className="rounded bg-emerald-500/15 px-1.5 py-0.5 text-[10px] font-normal transition hover:bg-emerald-500/25"
                          >
                            Asterisk Tone
                          </button>
                        )}
                      </div>
                      <p className="mt-1 text-xs text-zinc-300">
                        Muratcan connected to the project · Abdulhadi and Furkan Melih are actively coding.
                      </p>
                    </div>
                  )}

                  {/* Context Menu Mockup */}
                  <div className="w-full rounded-xl border border-white/[0.10] bg-[#161618] p-1.5 text-xs shadow-2xl">
                    <div className="px-2.5 py-1.5 text-[11px] text-zinc-500">
                      {trayConflictMode
                        ? 'MSM · 1 file conflict (AuthService.cs)'
                        : 'MSM · Connected (3 members · Watcher: MyScrumMasterApi)'}
                    </div>
                    <div className="my-1 h-px bg-white/[0.06]" />
                    <div className="rounded-lg bg-white/[0.05] px-2.5 py-1.5 text-zinc-100">
                      Open Dashboard
                    </div>
                    <div className="px-2.5 py-1.5 text-zinc-300">
                      Watcher Active (MyScrumMasterApi)
                    </div>
                    <div className="flex items-center justify-between px-2.5 py-1.5 text-zinc-300">
                      <span>Sound Alerts</span>
                      <span className="inline-flex items-center gap-1 font-mono text-[10px] text-emerald-400">
                        {traySoundOn ? (
                          <>
                            <Check className="h-3 w-3" />
                            On
                          </>
                        ) : (
                          <span className="text-zinc-500">Off</span>
                        )}
                      </span>
                    </div>
                    <div className="px-2.5 py-1.5 text-zinc-400">Refresh Now</div>
                  </div>
                </div>

                {/* Taskbar Strip */}
                <div className="mt-4 flex w-full items-center justify-end gap-3 border-t border-white/[0.07] pt-3">
                  <div className="inline-flex items-center gap-2 rounded-md border border-white/[0.08] bg-[#141417] px-2.5 py-1">
                    <span
                      className={`h-2.5 w-2.5 rounded-full ${
                        trayConflictMode ? 'bg-red-400' : 'bg-emerald-400'
                      }`}
                    />
                    <span className="font-mono text-[10px] text-zinc-200">msm-tray</span>
                  </div>
                  <span className="font-mono text-[10px] text-zinc-500">EN · System Tray</span>
                </div>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
