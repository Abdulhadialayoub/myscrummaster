# Frontend Guide (`MSM.WEB`)

React 19, TypeScript, Vite 6, Tailwind CSS v4. The full coding rules are in [AGENTS.md](../AGENTS.md), section 3. Colors, motion, and components are in the [design system](../docs/design-system.md).

## Run It

Start the API first ([backend guide](../docs/backend.md)), then:

```powershell
npm.cmd install
npm.cmd run dev
```

Open `http://localhost:5173`. Vite forwards `/api`, `/hubs`, `/health`, and the download links to `http://localhost:5126`. On macOS and Linux, use `npm` instead of `npm.cmd`.

## Folders

| Path | Contents |
| :--- | :--- |
| `src/App.tsx` | Session, project data, and which page or tab is shown |
| `src/components/` | One file per page or panel |
| `src/components/dashboard/` | Dashboard frame: sidebar, header, tab list, loading and connection-error screens |
| `src/components/admin/` | Super Admin page: user list, sign-up log, add-user drawer, inline confirmation, search box and pager |
| `src/components/plan/` | Parts of the Project Plan: board, filters, and the create, import, and detail drawers |
| `src/components/projects/` | Parts of Projects & Team: workspace list, overview, members, delete card, and drawers |
| `src/components/radar/` | Parts of the Live Team Radar: metrics, developer card and drawer, summaries |
| `src/components/map/` | Diagrams of the Project Map, and drawers it shares with the full-page Mind Map (`MindMapPage.tsx`) |
| `src/components/profile/` | One file per profile section, plus 2FA setup, management, and recovery codes |
| `public/demo.mp4`, `demo-poster.jpg` | The demo video of the landing page: a short story with a recording of the real dashboard and sample data. It is made in a separate Remotion project; replace both files to change it |
| `src/components/docs/` | Text of the Docs page: feature guides (`guides.ts`), agent tools, and the live map example |
| `src/components/reactbits/` | Reusable UI: cards, drawer, select, toasts, text effects |
| `src/hooks/` | Live updates, team alerts, theme, sound settings, smooth scrolling |
| `src/lib/` | Everything without UI: API, SignalR connection, page and tab names, types, formatting |
| `src/lib/siteContent.ts` | Page titles, descriptions, and FAQ. The build also writes them into the HTML, `llms.txt`, `robots.txt`, and `sitemap.xml` for search engines and AI assistants (`siteFiles.ts`) |

When a page grows past a few hundred lines, move its parts into a folder like `plan/`. Keep parts that only one page uses in that page's folder.

## Reuse Before You Write

| Need | Use |
| :--- | :--- |
| Call the API | A function in `lib/api.ts`; never `fetch` in a component |
| Show or use the server address | `lib/serverUrl.ts`; never `window.location.origin` |
| Types for API data | `lib/types.ts` |
| Format a date or a user's initials | `lib/format.ts` |
| Check for the Super Admin or show a role name | `lib/roles.ts` |
| AI agent names and logos | `components/AgentIcon.tsx` |
| Copy to the clipboard | `lib/clipboard.ts` |
| React to a live event | `hooks/useLiveUpdates.ts` |
| Play a sound for an event | `playSound` in `lib/sound.ts` |
| Show and write messages | `components/messages/MessageThread.tsx` |
| Text box with @mentions | `components/messages/MessageInput.tsx` |
| Tell users what changed (What's New) | `lib/updates.ts` |
| Page paths, tab names, and storage keys | `lib/navigation.ts` |
| Group the plan by milestone and section, or find who works on a task | `lib/projectMap.ts` |
| Put any Markdown plan into the import format | `lib/tidyPlan.ts` |
| Draw a diagram, or list the diagram kinds | `components/map/DiagramView.tsx`, `lib/diagrams.ts` |
| Address of the source code | `SOURCE_URL` in `lib/siteContent.ts` |
| Plan columns, priority colors, member options | `components/plan/planShared.ts` |
| Card, side drawer, dropdown, toast | `SpotlightCard`, `SlideOverDrawer`, `CustomSelect`, `ToastStack` |

## Add a Dashboard Page

1. Add the API call to `lib/api.ts` and its types to `lib/types.ts`.
2. Create `src/components/<Name>Panel.tsx`.
3. Add the tab name to `lib/navigation.ts`, its sidebar entry to `components/dashboard/dashboardTabs.ts`, and the panel to `App.tsx`.
4. Handle loading (skeleton), error (message and **Retry**), and empty states.
5. Check it at 375px and desktop width, and with the keyboard only.

## Check

```powershell
npm.cmd run build
```

This runs the TypeScript check and the production build. Then run the tests:

```powershell
npm.cmd test
```

Tests use Vitest and Testing Library and live next to the file they cover (`*.test.ts`, `*.test.tsx`). Use `mockApi()` and the sample data in `src/test/helpers.ts`; no server is needed. Tests do not check layout, drag feel, or real browsers, so also try your change in the browser.

## Hosting It Apart From the API

Requests go to the same address as the website unless `VITE_API_URL` is set at build time. See the [deployment guide](../docs/deployment.md), section 9.
