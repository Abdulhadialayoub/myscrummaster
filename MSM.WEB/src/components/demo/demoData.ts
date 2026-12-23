export type DemoViewKey = 'radar' | 'plan' | 'mcp' | 'tray';

export interface DemoDeveloper {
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

export interface DemoTeamEvent {
  id: string;
  kind: 'conflict' | 'member' | 'activity' | 'plan';
  actor: string;
  title: string;
  detail: string;
  time: string;
  soundLabel: string;
}

export interface DemoPlanTask {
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

export const DEMO_DEVELOPERS: DemoDeveloper[] = [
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

export const DEMO_LIVE_EVENTS: DemoTeamEvent[] = [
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

export const INITIAL_PLAN_TASKS: DemoPlanTask[] = [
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

export const TOUR_INTERVAL_MS = 3800;

export const TOUR_STEPS: DemoTourStep[] = [
  {
    view: 'radar',
    caption: '1/4 · Live Conflict Radar catches parallel edits on AuthService.cs before push',
  },
  {
    view: 'mcp',
    caption: '2/4 · AI Agent calls msm_check_overlap and prevents duplicate implementation',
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

export const MCP_SCENARIOS: DemoPromptScenario[] = [
  {
    id: 'auth',
    prompt: '"Before adding 2FA token validation to AuthService, is anyone else touching it?"',
    toolName: 'msm_check_overlap',
    score: '94%',
    matchedOwner: 'Abdulhadi & Furkan Melih',
    matchedBranch: 'feature/auth · feature/2fa-recovery',
    agentReply:
      'Abdulhadi (LoginAsync, RefreshTokenAsync) and Furkan Melih (VerifyTwoFactorAsync) are actively editing AuthService.cs. Paused duplicate edits and suggested aligning on a shared signature.',
  },
  {
    id: 'kanban',
    prompt: '"Add drag-and-drop cards to the Project Plan view—whose branch does that touch?"',
    toolName: 'msm_check_overlap',
    score: '88%',
    matchedOwner: 'Furkan Melih',
    matchedBranch: 'feature/project-plan-kanban',
    agentReply:
      'Furkan Melih is actively editing components/ProjectPlanPanel.tsx. Extend the existing handleDropTask helper instead of creating a conflicting change.',
  },
  {
    id: 'webhook',
    prompt: '"Has anyone already claimed the payment webhook controller endpoint?"',
    toolName: 'msm_claim_task + msm_get_plan',
    score: '79%',
    matchedOwner: 'Muratcan',
    matchedBranch: 'feature/payment-webhook',
    agentReply:
      'Muratcan just joined the project and claimed WebhookController.cs on feature/payment-webhook. You can build parallel tests against the IWebhookVerifier interface.',
  },
];

export const STATUS_SEQUENCE: DemoPlanTask['status'][] = ['To Do', 'In Progress', 'In Review', 'Done'];

export const QUICK_NEW_TASKS: Omit<DemoPlanTask, 'id'>[] = [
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

export const MAX_DEMO_TASKS = 12;
export const PLAN_NOTICE_TIMEOUT_MS = 4000;

export const PRIORITY_BADGE_CLASS: Record<DemoPlanTask['priority'], string> = {
  Critical: 'bg-red-500/15 text-red-400',
  High: 'bg-amber-500/15 text-amber-400',
  Medium: 'bg-white/[0.06] text-zinc-400',
};

export const STATUS_DOT_CLASS: Record<DemoPlanTask['status'], string> = {
  'To Do': 'bg-zinc-500',
  'In Progress': 'bg-amber-400',
  'In Review': 'bg-emerald-400',
  Done: 'bg-emerald-500',
};

export function isSamePlanAsInitial(tasks: DemoPlanTask[]): boolean {
  if (tasks.length !== INITIAL_PLAN_TASKS.length) return false;
  return tasks.every((task, index) => {
    const initial = INITIAL_PLAN_TASKS[index];
    return task.id === initial.id && task.status === initial.status;
  });
}
