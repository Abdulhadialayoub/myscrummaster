/** What changed for users, shown on the What's New page and the landing page. Used at build time, so no browser APIs here. */

export type ChangeKind = 'New' | 'Improved' | 'Fixed';

export interface ProductUpdate {
  /** The day it went live, as YYYY-MM-DD. */
  date: string;
  title: string;
  changes: { kind: ChangeKind; text: string }[];
}

/** Newest first. Add an entry in the same change as the feature or fix; it goes live with the next deploy. */
export const UPDATES: ProductUpdate[] = [
  {
    date: '2026-12-26',
    title: 'Clear messages for disabled accounts',
    changes: [
      { kind: 'Improved', text: 'If an administrator disables your account, the website and the Windows app tell you at once and ask you to contact them.' },
      { kind: 'Improved', text: 'After you sign in, the Windows app shows which account it uses. The browser sign-in takes the account that is open in your browser.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'Leave a project yourself',
    changes: [
      { kind: 'New', text: 'Leave a project in Projects & Team, without waiting for anyone. The website and the Windows app update at once.' },
      { kind: 'New', text: 'When someone leaves or is removed, the others get an alert with its own sound.' },
      { kind: 'New', text: 'An Owner can make another member an Owner: enter their email again under Add Member and choose the role.' },
      { kind: 'Fixed', text: 'A person who is removed from a project stops receiving its live updates at once.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'A new team chat window and notifications in the Windows app',
    changes: [
      { kind: 'New', text: 'In the Windows app, collapse the projects and the online list of the team chat to a narrow bar with initials. The app remembers your choice.' },
      { kind: 'Improved', text: 'Notifications of the Windows app have the design of the app, and they wait for you while you are away from the computer.' },
      { kind: 'Fixed', text: 'The small windows of the Windows app above the clock no longer interrupt you while you type.' },
      { kind: 'New', text: 'Choose under Notifications in the Windows app whether message notifications show what the message says.' },
      { kind: 'New', text: 'A smiley button in the team chat of the Windows app opens the emoji panel of Windows.' },
      { kind: 'New', text: 'A red number on each project counts its new chat messages.' },
      { kind: 'Improved', text: 'The team chat of the Windows app has a cleaner look: one box to write in, scroll bars that appear only under the mouse, and one name above messages that belong together.' },
      { kind: 'New', text: 'A button in the chat is green and shows how many people are online, or gray when nobody is.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'A different sound for every alert',
    changes: [
      { kind: 'Improved', text: 'Conflicts, tasks, messages, new members, live coding, pushes, and plan changes each have their own sound. Hear them in your profile under Notifications & Sound.' },
      { kind: 'New', text: 'Turn the sound of messages and of tasks given to you on or off on its own.' },
      { kind: 'Improved', text: 'The Windows app plays the same sounds as the website for conflicts, tasks, messages, and team news.' },
      { kind: 'Fixed', text: 'Turning off Sound Alerts in the Windows app also silences the sound that Windows adds to notifications.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'See who is online, and follow every app update',
    changes: [
      { kind: 'New', text: 'Team chat in the Windows app shows who is online, what each person and their AI agent works on, and who changes the same file as you.' },
      { kind: 'Improved', text: 'App updates have their own window with the download progress. It says when the update succeeded, or why it did not.' },
      { kind: 'Fixed', text: 'The menu of the Windows app has no empty space at the left anymore.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'A new look for the Windows app',
    changes: [
      { kind: 'New', text: 'The app lists the Git repositories on your computer, with those of your projects first.' },
      { kind: 'New', text: 'It checks which AI tools are installed and chooses them for you when you connect a repository.' },
      { kind: 'Improved', text: 'The setup guide, sign-in, team chat, menu, and messages have the same dark design as the website.' },
      { kind: 'Improved', text: 'Team chat shows all your projects in a list beside the messages.' },
      { kind: 'Improved', text: 'The browser sign-in waits 15 minutes, and its last page says what to do when something went wrong.' },
      { kind: 'Fixed', text: 'After a sign-out or a lost connection, the app stops reading your repositories and hides old tasks and conflicts.' },
    ],
  },
  {
    date: '2026-12-25',
    title: 'Several AI agents per person',
    changes: [
      { kind: 'New', text: 'Each window of an AI tool counts as its own agent, and Live Radar shows what each one does.' },
      { kind: 'New', text: 'Agents and subagents of the same person are stopped when they start the same task or files.' },
    ],
  },
  {
    date: '2026-12-24',
    title: 'Team chat, live diagrams, and an app that updates itself',
    changes: [
      { kind: 'New', text: 'Team chat and notes on tasks, with @mentions, instant notifications, and encrypted storage.' },
      { kind: 'New', text: 'The Project Map has a full page and live diagrams that follow the state of your tasks.' },
      { kind: 'New', text: 'The Windows app installs itself, guides you through the setup, signs in with your browser, and updates from your server.' },
      { kind: 'New', text: 'Import any Markdown plan, and connect a project with one command.' },
      { kind: 'Improved', text: 'The Windows app is now the main download. The command line tool is optional.' },
      { kind: 'Improved', text: 'You choose when team news arrives, and the app tells you when it is offline.' },
    ],
  },
  {
    date: '2026-12-23',
    title: 'Project Map, several servers, and stronger security',
    changes: [
      { kind: 'New', text: 'The Project Map shows milestones, sections, and tasks with their progress.' },
      { kind: 'New', text: 'AI agents check for conflicts and announce their task in one step, and see alerts from the team.' },
      { kind: 'New', text: 'The Windows app watches several repositories and switches between servers.' },
      { kind: 'Improved', text: 'Saved tokens are encrypted on Windows, and every member joins with an invite code.' },
      { kind: 'Fixed', text: 'Password reset no longer reveals whether an account exists.' },
    ],
  },
];
