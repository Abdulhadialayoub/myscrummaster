export interface GuideBlock {
  title: string;
  text: string;
  /** One line for each thing to know or do: its name, then the explanation. */
  points: { name: string; text: string }[];
  /** The points are steps in this order. */
  ordered?: boolean;
}

export const PLAN_GUIDE: GuideBlock[] = [
  {
    title: 'How the Project Plan Is Built',
    text: 'The plan is one shared board for people and AI agents. A change shows on every open screen at once.',
    points: [
      { name: 'Milestone', text: 'A big goal, for example "Checkout". It holds sections.' },
      { name: 'Section', text: 'A part of a milestone, for example Backend, Frontend, or Testing.' },
      { name: 'Task', text: 'One piece of work with a status, priority, assignee, files, branch, and notes.' },
      { name: 'Status', text: 'To Do, In Progress, In Review, and Done. Drag a card to another column, or let your agent move it.' },
    ],
  },
  {
    title: 'Import a Plan You Already Have',
    text: 'Any Markdown or text file with lists works. Importing it again updates your tasks and never adds them twice.',
    ordered: true,
    points: [
      { name: 'Open the drawer', text: 'On the Project Plan page, choose Import Markdown.' },
      { name: 'Upload or paste', text: 'Upload an .md or .txt file. For pasted text, choose Tidy Up to turn its lists into tasks.' },
      { name: 'Check the preview', text: 'You see every task before it is saved, and the lines that were left out. Undo brings your text back.' },
      { name: 'Import', text: 'Choose Sync Tasks to Plan. Marks such as [x], (done), and (high) become the status and priority.' },
    ],
  },
  {
    title: 'Let Your AI Agent Follow the Plan',
    text: 'After msm setup, you ask in your own words. The agent uses the plan by itself.',
    points: [
      { name: '"Show me the project plan"', text: 'The agent lists the open tasks.' },
      { name: '"Start the payment webhook task"', text: 'It checks who else is on those files, tells the team, and moves the task to In Progress.' },
      { name: '"This task is finished"', text: 'It moves the task to In Review or Done.' },
      { name: '"Send plan.md to MSM"', text: 'It imports the plan file of your repository.' },
    ],
  },
];

export const MAP_GUIDE: GuideBlock[] = [
  {
    title: 'What the Project Map Shows',
    text: 'The Project Plan is a list of work. The Project Map shows the same tasks as a picture, so everybody sees how the project fits together and how far it is. You do not draw the structure: it comes from the plan.',
    points: [
      { name: 'Structure', text: 'The whole project as a tree: milestones, their sections, and their tasks, each with its progress.' },
      { name: 'Colors', text: 'Gray is To Do, yellow is In Progress, white is In Review, and green is Done.' },
      { name: 'Who is on it', text: 'A task shows who works on it now. With two people on one task, it turns red and says "Possible conflict".' },
      { name: 'Filters', text: 'Choose a section, such as Backend, to see only that part. Finished milestones start closed.' },
      { name: 'Details', text: 'Click a task to read its description, acceptance criteria, files, and branch.' },
      { name: 'Open Mind Map', text: 'Opens the whole project on one large page. Drag to move, scroll to zoom, and click the center to read the full plan.' },
    ],
  },
  {
    title: 'Diagrams That Follow the Plan',
    text: 'The other tabs hold diagrams that you or your AI agent draw. Each kind answers a different question.',
    points: [
      { name: 'Use Case', text: 'Who uses the product, and what can each of them do?' },
      { name: 'Sequence', text: 'What happens step by step, and which part talks to which?' },
      { name: 'Flow', text: 'Which decisions and steps does one process have?' },
      { name: 'Data', text: 'What does the product store, and how is it connected?' },
      { name: 'State', text: 'Which states does one thing go through, such as an order?' },
    ],
  },
  {
    title: 'Add a Diagram',
    text: 'Diagrams are saved as Mermaid text, for the whole team. No image or source code is stored.',
    points: [
      { name: 'Ask your agent', text: 'For example: "Draw the flow of our checkout and save it to MSM." The agent reads the code on your computer and saves only the diagram.' },
      { name: 'Or do it by hand', text: 'Open a tab and choose New Diagram. It starts with an example, and the preview changes while you type.' },
      { name: 'No agent connected?', text: 'Copy AI Prompt gives you a request with your task titles. Paste it into any AI chat, and paste the answer back.' },
      { name: 'Connect it to the plan', text: 'Use the exact title of a task as a label. That step then takes the color of the task and changes when the task moves.' },
    ],
  },
];

export const TEAM_GUIDE: GuideBlock[] = [
  {
    title: 'Live Team Radar',
    text: 'Shows who is working, on which branch, and in which files, also before anything is pushed.',
    points: [
      { name: 'Who appears', text: 'Everybody whose tray app, watcher, or AI tool is running for the repository of this project.' },
      { name: 'Active, Idle, Stale', text: 'Active for 15 minutes after the last change, then Idle, and Stale after 4 hours.' },
      { name: 'Conflicts', text: 'When two people change the same file, both see a red warning, and the tray app shows a Windows notification.' },
    ],
  },
  {
    title: 'Chat and Mentions',
    text: 'Messages are encrypted before they are saved in the database.',
    points: [
      { name: 'Team Chat', text: 'One conversation for the whole project. Every member gets a notification. In the Windows app you also see who is online and what they work on.' },
      { name: 'Notes on a task', text: 'Open a task on the Project Plan and write under Notes, so the talk stays with the work.' },
      { name: 'Mention someone', text: 'Type @ and choose a name. Their notification says that you mentioned them.' },
      { name: 'Agents too', text: 'Ask your agent to tell the team something, or to read the notes on a task.' },
    ],
  },
  {
    title: 'Invite Your Team',
    text: 'Only members see the plan, map, chat, and activity of a project.',
    points: [
      { name: 'With a code', text: 'Copy the code (MSM-XXXX-XXXX) from Projects & Team and send it to your teammate, who joins with it.' },
      { name: 'With an email', text: 'Add a teammate who already has an account by email.' },
    ],
  },
];

export const TRAY_GUIDE: GuideBlock[] = [
  {
    title: 'Set Up the Windows App',
    text: 'The first start opens a guide. You can skip one step or the whole guide, and open it again under Help > Setup Guide.',
    ordered: true,
    points: [
      { name: 'Install', text: 'Choose a folder. The app moves there and appears in the Start menu.' },
      { name: 'Sign in', text: 'Enter the address of your server, choose Sign in with browser, and approve on the website.' },
      { name: 'Add your repository', text: 'Choose it from the Git repositories on your computer, or browse for its folder. If it has no project yet, the app offers to create one.' },
      { name: 'Connect your AI tools', text: 'The app checks which AI tools are on your computer and chooses them for you. You see every change to your files before it is made. Restart the AI tool after that.' },
    ],
  },
  {
    title: 'The Icon and Its Menu',
    text: 'The icon is next to the clock. If you do not see it, open the ^ arrow and drag it out.',
    points: [
      { name: 'Green', text: 'Connected. Nobody is changing the same files as you.' },
      { name: 'Red', text: 'Someone is changing the same file as you. See Conflicts in the menu.' },
      { name: 'Yellow', text: 'You are not signed in, or the server cannot be reached. The first line of the menu says which.' },
      { name: 'Click', text: 'Opens the menu with the dashboard, your tasks, conflicts, team chat, repositories, and settings.' },
    ],
  },
  {
    title: 'Notifications, Updates, and Sign Out',
    text: 'You choose how much the app tells you.',
    points: [
      { name: 'At once', text: 'A conflict with your files, a task for you, a message, a mention, or news of what your team did.' },
      { name: 'Less often', text: 'Under Notifications you can get the team news as one summary every 10 minutes, or turn it off.' },
      { name: 'Offline', text: 'The app tells you when it cannot reach your server and when it is connected again. Until then it does not read your repositories. It keeps trying by itself.' },
      { name: 'Updates', text: 'The app looks for a new version every day, week, or month, and installs it only when you click. A small window shows the download and tells you when it is finished. This needs a server with https.' },
      { name: 'Servers', text: 'Use more than one server. Each one keeps its own account and repositories.' },
      { name: 'Sign Out', text: 'Removes the token here and on the server, and clears the repository list. msm and your AI tools are signed out too.' },
    ],
  },
];
