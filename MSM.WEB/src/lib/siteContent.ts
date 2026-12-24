/** Text shared by the pages and by the files that search engines and AI assistants read. Used at build time, so no browser APIs here. */

export const SOURCE_URL = 'https://github.com/Abdulhadialayoub/myscrummaster';

export type HelpCategory =
  | 'All'
  | 'Setup & CLI'
  | 'Git & Privacy'
  | 'AI Agents & MCP'
  | 'Team & Projects'
  | 'Server & DB';

export interface FaqItem {
  category: Exclude<HelpCategory, 'All'>;
  question: string;
  answer: string;
  tip?: string;
}

export const FAQ_ITEMS: FaqItem[] = [
  {
    category: 'Team & Projects',
    question: 'What is MyScrumMaster?',
    answer:
      'MyScrumMaster (MSM) is a shared project plan and live activity view for teams that code with AI agents. Before anyone starts a task, it shows whether a teammate, or a teammate’s agent, is already working on the same files.',
  },
  {
    category: 'Team & Projects',
    question: 'Is MyScrumMaster open source?',
    answer: `Yes, under the MIT license. The website, server, command line tool, and tray app are in one repository, so you can read the code and run your own server: ${SOURCE_URL}`,
  },
  {
    category: 'AI Agents & MCP',
    question: 'Which AI coding agents work with MyScrumMaster?',
    answer:
      'Claude, Cursor, Codex, Antigravity, and OpenCode. They connect through the Model Context Protocol (MCP): one command, msm setup, writes the configuration for each tool.',
  },
  {
    category: 'Git & Privacy',
    question: 'How does MyScrumMaster help a team avoid merge conflicts?',
    answer:
      'It compares the files each person and agent is changing right now, including changes that are not pushed yet. When two people edit the same file, both see a warning while the work is still local, not at merge time.',
  },
  {
    category: 'Git & Privacy',
    question: 'Does MSM ever commit, push, or modify files in my Git repository?',
    answer:
      'No. MSM runs 100% read-only via the local CLI. It only reads .git/HEAD and git status --porcelain=v2 to detect modified file paths. It never uploads source code content or mutates your repository.',
  },
  {
    category: 'Team & Projects',
    question: 'Does "Create New Project" create a new Git repository?',
    answer:
      'No. Projects & Team maps your existing Git repository name (RepositoryName) to a team workspace. Only teammates you add via invite code (MSM-XXXX-XXXX) or email can view the live radar and shared plan.',
  },
  {
    category: 'Setup & CLI',
    question: 'Live Team Radar is empty—why aren’t developers showing up?',
    answer:
      'Each developer machine must have a configured PAT and either the watcher or IDE MCP server running. Also confirm the RepositoryName reported by the watcher matches the selected project’s RepositoryName in the Dashboard.',
    tip: 'Verify from your repo root: msm status --repo .',
  },
  {
    category: 'AI Agents & MCP',
    question: 'Antigravity / Cursor / Claude doesn’t see MCP tools (msm_check_overlap). What should I do?',
    answer:
      'After running msm setup --ide antigravity|cursor|claude|codex|opencode|all, fully quit and reopen your IDE. If msm.exe is not in PATH, specify the full path to msm.exe in the MCP JSON command field.',
    tip: 'msm setup --ide all --repo C:/path/to/your-repo',
  },
  {
    category: 'Setup & CLI',
    question: 'Why is the Windows System Tray (msm-tray.exe) icon amber?',
    answer:
      'Amber means you are not signed in or the server is unreachable. The first line of the right-click menu says which. Choose "Sign In..." there, click "Sign in with browser", and approve on the website.',
    tip: 'msm login --server https://your-domain.com',
  },
  {
    category: 'AI Agents & MCP',
    question: 'Do I have to fill out the Overlap & Tasks panel manually?',
    answer:
      'No. In normal day-to-day work, you simply prompt your IDE’s AI agent; the agent calls msm_check_overlap and msm_claim_task automatically before coding. The UI forms are only for testing or quick manual announcements.',
  },
  {
    category: 'Server & DB',
    question: 'How do I verify that PostgreSQL is connected?',
    answer:
      'Once the backend is running, call the /health/ready endpoint. If storageMode reports "PostgreSQL+pgvector" and status is "ready", the database connection is healthy.',
    tip: 'GET https://your-domain.com/health/ready',
  },
];

export type SitePage = 'home' | 'download' | 'docs' | 'help';

export const SITE_PAGES: Record<SitePage, { path: string; title: string; description: string; points: string[] }> = {
  home: {
    path: '/',
    title: 'MyScrumMaster — AI Team Project Hub',
    description:
      'A shared project plan and live activity view for teams that code with AI agents. See who is changing which files, and catch conflicts before you push.',
    points: [
      'Live Team Radar: who is working on which branch and files right now.',
      'Conflict alerts: a warning while the change is still local, not at merge time.',
      'Project Plan and Project Map: milestones, sections, and tasks, imported from plan.md or edited on the board.',
      'AI agent tools (MCP): agents check for conflicts, claim a task, and update the plan themselves.',
      'Windows tray app: conflict alerts, a team summary every 10 minutes, and your open tasks without opening the browser.',
      'Privacy: only file paths, branch names, line counts, and symbol names reach the server. Source code never does.',
    ],
  },
  download: {
    path: '/download',
    title: 'Download & Setup — MyScrumMaster',
    description:
      'Install the MyScrumMaster tray app and the msm command for Windows, then connect Claude, Cursor, Codex, Antigravity, or OpenCode.',
    points: [
      'msm-tray.exe is the Windows app to open: it shows live status, your open tasks, and conflict alerts.',
      'msm.exe is the command-line tool that your AI tools use. It has no window.',
      'One PowerShell command installs both. The .NET SDK is not needed.',
      'msm setup writes the MCP configuration for Claude, Cursor, Codex, Antigravity, and OpenCode.',
    ],
  },
  docs: {
    path: '/docs',
    title: 'Documentation — MyScrumMaster',
    description:
      'How to connect a repository and an AI agent to MyScrumMaster, what data leaves your computer, and the msm command and MCP tools.',
    points: [
      'Quick start: install msm and run msm setup in your repository. It signs you in and creates the project.',
      'Read-only Git: MSM never commits, pushes, or changes files in your repository.',
      'MCP tools let an agent check for overlap, claim a task, and update the shared plan.',
      'The server runs on .NET with PostgreSQL and can be self-hosted.',
    ],
  },
  help: {
    path: '/help',
    title: 'Help & FAQ — MyScrumMaster',
    description:
      'Answers about MyScrumMaster: supported AI agents, Git privacy, avoiding merge conflicts, setup, and troubleshooting.',
    points: [],
  },
};
