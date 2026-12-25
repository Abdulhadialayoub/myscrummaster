# CLI, Tray App, and AI Agents

## Install

Download the Windows app (`msm-tray`) from the **CLI & Tray** page of your server; it gets `msm` for your AI tools by itself. If you only want the terminal, download `msm` from the same page. To run the CLI from source instead, replace `msm` with `dotnet run --project MSM.CLI --` in the commands below.

## Connect a Repository

```bash
msm setup --repo <path-to-repository> --server http://localhost:5126
```

This one command:

1. opens the website so you can sign in and approve, unless you are signed in already;
2. creates a project if none of yours uses this repository;
3. connects your AI tools and adds the repository to the tray app.

It lists every change and asks first. It keeps your own text and backs up existing files to `~/.msm/backups`. `--yes` skips the question.

The repository can be only on your computer. Without a Git remote, MSM uses the folder name. If that name is already taken, write another one in `.msm/repository` and run the command again.

To sign in without a browser, create a token under **Tokens (PAT)** and run `msm login --server <url> --token <your-token>` first.

## Commands

| Command | What it does |
| :--- | :--- |
| `msm login` / `msm whoami` | Sign in / show who is signed in |
| `msm setup [--ide <name>] [--server <url>] [--yes]` | Signs in, connects or creates the project, runs `init`, and writes the MCP configuration for Claude, Cursor, Codex, Antigravity, and OpenCode |
| `msm init` | Adds the MSM rules for agents to `AGENTS.md`, `CLAUDE.md`, `.cursor/rules`, and `.agents/rules` |
| `msm status` | Shows the branch and changed files |
| `msm watch` | Reports activity without an AI tool |
| `msm mcp-serve [--no-watch]` | Starts the MCP server; your AI tool runs this for you |

Commit `.msm/repository`. It holds the name MSM knows the project by, so renaming the Git remote does not disconnect it.

## Agent Tools

You do not need to remember these: ask your agent in your own words, for example "What is open in our MSM plan?" or "Start the login task".

**Where the agent learns them:** the `msm` server sends the order of work and a description of every tool when the AI tool connects (`MSM.CLI/Mcp/McpStdioServer.cs`). The rules that `msm setup` writes to `AGENTS.md`, `CLAUDE.md`, `.cursor/rules`, and `.agents/rules` tell it when to use them. After an update of `msm`, restart the AI tool and run `msm init` to refresh the rules.

| Step | Tool | When the agent uses it |
| :--- | :--- | :--- |
| Look | `msm_get_plan` | Seeing open tasks, or one task in full. Lists tasks with their ids. With item_id it returns the description, acceptance criteria, and files. |
| Look | `msm_get_messages` | Reading what teammates wrote. Returns the notes on one task, or the team chat without item_id. |
| Look | `msm_get_diagrams` | Learning how a feature should work. Lists the diagrams of the Project Map. With title it returns the text of one diagram. |
| Look | `msm_get_team_activity` | Asking who is working right now. Lists branches, changed files, and announced tasks of each teammate. |
| Look | `msm_get_context` | Learning what changed recently in an area. Finds related team work, commits, and pull requests. |
| Start | `msm_start_task` | Always, before editing any file. Checks for conflicts, tells the team, and moves the task to In Progress. Stops and asks when a teammate is on the same files. |
| Start | `msm_check_overlap` | Still deciding what to do. Only checks for conflicts. Announces nothing. |
| Start | `msm_claim_task` | Rarely: only when you ask for it. Announces work without checking for conflicts or changing the plan. |
| Update | `msm_update_plan_item` | Finishing or changing a task. Moves a task to In Review or Done, or edits it. Only the fields you pass change. |
| Update | `msm_add_plan_item` | Adding one task. Adds one task. The assignee gets a notification. |
| Update | `msm_sync_plan` | Sending an approved plan.md to the team. Sends headings and checklist lines only. Repeating it never duplicates or deletes tasks. |
| Update | `msm_save_diagram` | You ask for a use case, sequence, flow, data, or state diagram. Adds a diagram to the Project Map, or replaces the one with the same title. |
| Update | `msm_post_message` | You ask the agent to tell the team something. Writes a note on a task, or a team chat message without item_id. Every member is notified, and @Full Name mentions someone. |
| Set up | `msm_list_projects` | Another tool says there is no project. Lists your projects and marks the one for the open repository. |
| Set up | `msm_create_project` | The repository has no project and you agree. Creates the project and returns the invite code for teammates. |

Deleting projects or tasks and managing members stay on the website, so an agent cannot do them by mistake.

If a teammate changes a file you are working on, the next tool result ends with a `TEAM ALERT`.

### Several Agents at Once

Each AI tool window runs its own `msm mcp-serve`, so it counts as its own agent, also when all of them use your account. Live Radar lists them by name.

- When an agent starts a task or files that another agent of yours is working on, `msm_start_task` returns `started: false`, the same as for a teammate.
- The task is free again when the agent moves it to In Review or Done, or when you close the AI tool. An agent that was stopped by force is forgotten after two minutes.
- Agents share the plan and the messages. They do not send work to each other; you, or one agent that you make the lead, decide who does what.
- Subagents inside one window share its connection, so Live Radar shows them as one agent with several tasks. A second task on the same files is stopped until the first one is in In Review or Done.

## `plan.md` Format

```markdown
## Milestone: Login

### Backend
- [ ] [High] Login API

### Frontend
- [ ] Login page
```

A sync never moves a task backwards on the board.

### Import Any Plan or Notes

- **With an agent:** run the `import_plan` prompt of the `msm` server (`/mcp__msm__import_plan notes.md` in Claude Code). The agent keeps only real tasks, sorts them into milestones, asks for your approval, and syncs.
- **By hand:** on the website, open **Import Markdown** on the Project Plan page and upload your file. Its headings become milestones and sections, and its lists become tasks, also when it has no checkboxes. For pasted text, choose **Tidy Up**. The page shows the lines it left out, and **Undo** brings your text back. Check the preview, then import.
- **Free text without lists:** **Copy AI Prompt** gives you the text for any AI chat. Paste its answer back.

How an uploaded plan is read:

| In your file | Becomes |
| :--- | :--- |
| Outer heading, or one that starts with Phase, Sprint, Week, and so on | Milestone |
| Inner heading, bold line, or a list item with other items under it | Section |
| List item or numbered item | Task. In a file with checkboxes, only the lines with a checkbox |
| `(High)`, `Priority: high`, `P1` | Priority |
| `[x]`, ✅, ~~crossed out~~, `(done)` | Done |
| `[/]`, 🚧, `(in progress)` | In Progress |
| Normal text, tables, code, and lists under Overview, Notes, Tech Stack, and similar headings | Left out |

## Project Map and Diagrams

The **Structure** tab draws the plan as a tree of milestones, sections, and tasks. Each task shows its status color and who works on it now; two people on one task turn it red. **Open Mind Map** shows the whole project on one large page. The **Docs** page of the website explains it with a live example.

The other tabs hold one kind of diagram each: use case, sequence, flow, data, and state. Ask your agent, for example "Draw the checkout sequence and save it to MSM", or choose **New Diagram**. Diagrams are [Mermaid](https://mermaid.js.org) text, so no image or source code is stored.

When a label is the exact title of a plan task, it takes the color of that task's status and changes live with the plan. Links, images, and `%%{init}` settings are not allowed.

## Manual MCP Configuration

Only needed if you do not use `msm setup`. Claude, Cursor, and Antigravity format:

```json
{
  "mcpServers": {
    "msm": {
      "command": "msm",
      "args": ["mcp-serve", "--repo", "C:/your-projects/repo"]
    }
  }
}
```

## Tray App

The one-line installer on the **CLI & Tray** page saves the server address and adds **MyScrumMaster Tray** to the Start menu. You can also download `msm-tray.exe` by itself.

The first time you open it, the **setup guide** leads you through everything: install the app in a folder you choose, sign in with your browser (or paste a token), add your repository, and connect your AI tools. The app lists the Git repositories it finds on this computer, those of your projects first; **Browse** selects any other folder. It then checks which AI tools are installed (Claude Code, Cursor, Codex, Antigravity, OpenCode), chooses those for you, and shows every file change before it makes it. If the repository has no project, the app offers to create one. If `msm.exe` is missing, the app downloads it from your server, which needs `https`. You can skip a step or the whole guide, and open it again under **Help > Setup Guide**.

When you are signed in, a small window above the clock shows that the app starts and whether it reached your server. It closes by itself, or when you click it.

Click the icon next to the clock, with the left or right button, to open the menu. **Open Dashboard** is the first item.

### Team Chat

Choose **Team Chat** in the tray menu, or click a message notification. A window opens with your projects at the left and the chat of the chosen project at the right; a notification about a task opens the notes of that task. Enter sends, Shift+Enter starts a new line, and Esc closes the window. The **@** button mentions a member, and the smiley opens the emoji panel of Windows (Win + .). The app shows emojis in one color; the website shows them in color.

The right side lists who is online in the project: everybody who was active in the last 15 minutes. Under each name is their work: the tasks of their AI agents, else their announced task, else their changed files or branch. **Conflict** marks a person who changes the same file as you. Point at a card to read a long text in full.

The two buttons beside the chat's title collapse the projects and the online list to a narrow bar with initials, and the window gets narrower with them. Point at the initials to read the name. The app remembers your choice. The person button is green and shows how many people are online. While nobody is, the online list is hidden and its button is gray; it says **Offline** for a few seconds, and again when you click it. A red number counts the new messages of a project since the app started, and a red dot marks a person who changes the same file as you.

### Notifications

The app shows its own notifications above the clock, at most three at once. Click one to open it. It disappears after 7 seconds, but waits while the mouse is on it or while you are away from the computer. During a game, a presentation, or another full screen app, Windows shows the notification instead and keeps it for later.

| Notification | When |
| :--- | :--- |
| Someone gave you a task, with the project, person, and task | At once |
| A message in the team chat or a note on a task, in any of your projects. When someone writes `@` and your full name or email, the title says that they mentioned you | At once |
| A new version of the app is ready on your server (a window above the clock) | Once a week, or as often as you chose under **Updates** |
| Someone is editing the same file as you, with the project, person, and file | At once |
| Someone left one of your projects or was removed, or you were removed | At once |
| News from a project: who started working, and who added, moved, or finished which tasks | At once, or in one summary every 10 minutes: you choose under **Notifications**. Your own changes are left out |
| You are offline or the server cannot be reached, and when the app is connected again. Until then the app does not read your repositories, and the menu hides the last known tasks and conflicts | After about 30 seconds |
| Your sign-in is about to end | 3 days and 1 day before the token expires |
| You were signed out: the token expired or was removed | Within about a minute |
| An administrator disabled your account. The app connects again by itself after they enable it | At once |
| You signed in, with the email of the account. The browser sign-in uses the account that is open in your browser | At once |

Click a sign-in notification to sign in again. Conflicts, tasks, messages, people who leave, and team news each have their own sound, the same as on the website; notifications about the connection and the sign-in share one more sound. Turn **Show Message Text** off to see only who wrote and where, for example while you share your screen. Turn all sounds or the team news off under **Notifications** in the menu. Do Not Disturb of Windows does not hide the app's own notifications.

### Updates

The tray app asks your server for a new version once a week. When there is one, a small window opens above the clock: choose **Update Now** there, or **Updates > Check Now** in the menu at any time. It waits while a full-screen app or presentation is open. The window shows the download, and closing it stops the download. The app checks the file, restarts by itself, and says **Updated successfully**. The download and the old version are deleted by themselves. `msm.exe` in the same folder is updated too; restart your AI tools so that they use it. Nothing is installed until you click.

The **Updates** menu changes how often it checks: every day, every week, or every month. **Stay on This Version** stops the checks. This is not recommended: you get no security fixes, and the app can stop working when the server changes.

Updates need a server with `https`. The app always takes the version of the server that is selected.

### Help and About

**Help** in the menu opens the setup guide, the documentation, and the FAQ of your server. **About MyScrumMaster** shows the build, when it was installed, and the server and account in use.

### Sign Out

**Sign Out** in the menu removes the access token from this computer and from the server, so you do not need the dashboard. `msm` and AI tools on this computer use the same token, so they are signed out too, and they stop reading your repositories. The repository list on this computer is cleared, so the next account does not share it; only the server address stays. While you are signed out, the menu shows only what works without an account. To change the account or token, sign out and sign in again.

### More Than One Server

The **Servers** menu adds servers, switches between them, and changes the address or token of the current one. Each server keeps its own token and repositories. Only the selected server is watched and sends alerts.

On Windows, tokens in `~/.msm/config.json` are encrypted for your Windows account. If you copy the file to another computer or account, sign in again there.

`msm` and AI agents use the server that watches the repository they work in, or the selected server when none does. Restart the AI tool after you move a repository to another server. `msm login --server <url> --token <token>` also adds a server and selects it.
