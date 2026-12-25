/** Text shared by the pages and by the files that search engines and AI assistants read. Used at build time, so no browser APIs here. */

import { UPDATES } from './updates';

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
      'Amber means you are not signed in or the server is unreachable. The first line of the tray menu says which. Choose "Sign In..." there, click "Sign in with browser", and approve on the website.',
    tip: 'msm login --server https://your-domain.com',
  },
  {
    category: 'AI Agents & MCP',
    question: 'Do I have to fill out the Overlap & Tasks panel manually?',
    answer:
      'No. In normal day-to-day work, you simply prompt your IDE’s AI agent; the agent calls msm_start_task before coding, which checks for conflicts and tells the team. The UI forms are only for testing or quick manual announcements.',
  },
  {
    category: 'Team & Projects',
    question: 'What is the difference between the Project Plan and the Project Map?',
    answer:
      'They show the same tasks. The Project Plan is the board where you add, assign, and move them. The Project Map shows them as a tree of milestones and sections, with progress and who is working where, plus diagrams of how the product works.',
  },
  {
    category: 'Team & Projects',
    question: 'My Project Map is empty. How do I fill it?',
    answer:
      'The map is drawn from the plan, so add tasks first: choose Import Markdown on the Project Plan page, or ask your AI agent to send plan.md to MSM. Tasks without a milestone appear under "No milestone".',
  },
  {
    category: 'Team & Projects',
    question: 'Why does a step in my diagram not change its color?',
    answer:
      'The label must be the exact title of a plan task. Capital letters and spaces do not matter, but every word does. A task in To Do keeps the normal color, and In Progress, In Review, and Done change it.',
  },
  {
    category: 'Team & Projects',
    question: 'My teammate does not see the project. What should I check?',
    answer:
      'Only members see a project. Open Projects & Team, copy the invite code, and send it to them. They sign in, choose to join a project, and enter the code. Also check that you both use the same server address.',
  },
  {
    category: 'AI Agents & MCP',
    question: 'Can I run several AI agents at the same time?',
    answer:
      'Yes. Each window of Claude, Cursor, Kiro, or another AI tool counts as its own agent under your account, and Live Radar shows what each one does. If one starts a task or files that another one is working on, it stops and tells you. The task is free again when the agent finishes it or you close the tool. Subagents inside one window count as one agent, and they are stopped in the same way when they start tasks on the same files.',
  },
  {
    category: 'AI Agents & MCP',
    question: 'Why did my AI agent stop and ask me before it started a task?',
    answer:
      'A teammate, their agent, or another agent of yours is already on the same files or the same task. The agent tells you who it is. Talk to them, choose another task, or tell the agent to continue anyway.',
  },
  {
    category: 'Setup & CLI',
    question: 'What happens when I sign out of the tray app?',
    answer:
      'The access token is removed from your computer and from the server, and the repository list on this computer is cleared, so the next account starts empty. msm and your AI tools use the same token, so they are signed out too. Your repositories, tasks, and projects do not change.',
  },
  {
    category: 'Setup & CLI',
    question: 'Windows shows a warning when I open msm-tray.exe. Is that normal?',
    answer:
      'Yes. The app has no paid code signature yet, so Windows does not know its publisher. Download it only from the CLI & Tray page of your own server, then choose More info > Run anyway.',
  },
  {
    category: 'Setup & CLI',
    question: 'How do I update the tray app?',
    answer:
      'It looks for a new version on your server once a week and sends a notification. Click it to update, or choose Updates > Check Now in the menu. The server needs https. You can change how often it checks in the same menu.',
  },
  {
    category: 'Setup & CLI',
    question: 'I do not get notifications from the Windows app. What should I check?',
    answer:
      'The first line of the tray menu must say Connected. During a game, a presentation, or another full screen app, Windows shows the notifications instead: turn off Do Not Disturb, and check under Settings > System > Notifications that they are on. Team news appears only when a teammate did something, and you choose under Notifications in the menu how often.',
  },
  {
    category: 'Server & DB',
    question: 'How do I verify that PostgreSQL is connected?',
    answer:
      'Once the backend is running, call the /health/ready endpoint. If storageMode reports "PostgreSQL+pgvector" and status is "ready", the database connection is healthy.',
    tip: 'GET https://your-domain.com/health/ready',
  },
];

export type SitePage = 'home' | 'download' | 'docs' | 'updates' | 'help';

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
      'Windows tray app: conflict alerts, live team news, and your open tasks without opening the browser.',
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
      'Guides for the Project Plan, the Project Map and its diagrams, the team chat, and the Windows tray app.',
      'MCP tools let an agent check for overlap, claim a task, and update the shared plan.',
      'The server runs on .NET with PostgreSQL and can be self-hosted.',
    ],
  },
  updates: {
    path: '/updates',
    title: 'What’s New — MyScrumMaster',
    description: 'New features, improvements, and fixes in MyScrumMaster, newest first.',
    points: UPDATES.flatMap((update) => update.changes.map(({ kind, text }) => `${update.date}, ${kind}: ${text}`)),
  },
  help: {
    path: '/help',
    title: 'Help & FAQ — MyScrumMaster',
    description:
      'Answers about MyScrumMaster: supported AI agents, Git privacy, avoiding merge conflicts, setup, and troubleshooting.',
    points: [],
  },
};
