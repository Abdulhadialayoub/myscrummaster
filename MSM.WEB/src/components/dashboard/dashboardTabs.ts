import {
  Activity,
  BookOpen,
  Download,
  FolderKanban,
  GitPullRequest,
  HelpCircle,
  KeyRound,
  ListTodo,
  Map as MapIcon,
  MessagesSquare,
  Settings,
  ShieldAlert,
  ShieldCheck,
} from 'lucide-react';
import type { TabKey } from '../../lib/navigation';

export interface SidebarTabDef {
  key: TabKey;
  label: string;
  subtitle: string;
  icon: typeof Activity;
  badge?: number | string;
}

export interface SidebarTabGroup {
  title: string;
  items: SidebarTabDef[];
}

interface TabCounts {
  developers: number;
  planItems: number;
  events: number;
  projects: number;
  tokens: number;
}

/** Opened from the account button, so it is not in the sidebar groups. */
export const PROFILE_TAB: SidebarTabDef = {
  key: 'profile',
  label: 'Profile & Security',
  subtitle: 'Account details, Authenticator 2FA, and password management',
  icon: Settings,
};

/** The Super Admin runs the platform, so none of the project pages are listed. */
export const ADMIN_TAB_GROUPS: SidebarTabGroup[] = [
  {
    title: 'ADMINISTRATION',
    items: [
      {
        key: 'admin',
        label: 'System Admin',
        subtitle: 'User accounts, global roles, and platform projects',
        icon: ShieldCheck,
      },
    ],
  },
];

export function buildTabGroups(counts: TabCounts): SidebarTabGroup[] {
  return [
    {
      title: 'WORKSPACE',
      items: [
        {
          key: 'radar',
          label: 'Live Team Radar',
          subtitle: 'Active branches, touched files, and conflict status across your team',
          icon: Activity,
          badge: counts.developers || undefined,
        },
        {
          key: 'plan',
          label: 'Project Plan',
          subtitle: 'Shared sprint board — read directly by AI agents over MCP',
          icon: ListTodo,
          badge: counts.planItems || undefined,
        },
        {
          key: 'map',
          label: 'Project Map',
          subtitle: 'The plan and the design of the project, with the live status of each task',
          icon: MapIcon,
        },
        {
          key: 'chat',
          label: 'Team Chat',
          subtitle: 'Messages for everyone in the active project',
          icon: MessagesSquare,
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
          badge: counts.events || undefined,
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
          badge: counts.projects || undefined,
        },
        {
          key: 'tokens',
          label: 'Tokens (PAT)',
          subtitle: 'Create and manage personal access tokens for CLI and MCP',
          icon: KeyRound,
          badge: counts.tokens || undefined,
        },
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
}
