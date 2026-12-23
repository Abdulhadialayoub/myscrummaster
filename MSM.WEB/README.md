# Frontend Guide (`MSM.WEB`)

React 19, TypeScript, Vite 6, Tailwind CSS v4. The full coding rules are in [AGENTS.md](../AGENTS.md), section 3. Colors, motion, and components are in the [design system](../DESIGN_SYSTEM.md).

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
| `src/App.tsx` | Dashboard shell: sign-in state, sidebar, active tab, live connection |
| `src/components/` | One file per page or panel |
| `src/components/reactbits/` | Reusable UI: cards, drawer, select, toasts, text effects |
| `src/hooks/` | Theme, sound settings, smooth scrolling |
| `src/lib/` | Everything without UI: API, live updates, types, formatting |

## Reuse Before You Write

| Need | Use |
| :--- | :--- |
| Call the API | A function in `lib/api.ts`; never `fetch` in a component |
| Types for API data | `lib/types.ts` |
| Format a date or a user's initials | `lib/format.ts` |
| Copy to the clipboard | `lib/clipboard.ts` |
| Live updates | `lib/signalr.ts` |
| Card, side drawer, dropdown, toast | `SpotlightCard`, `SlideOverDrawer`, `CustomSelect`, `ToastStack` |

## Add a Dashboard Page

1. Add the API call to `lib/api.ts` and its types to `lib/types.ts`.
2. Create `src/components/<Name>Panel.tsx`.
3. Add the tab and its sidebar entry in `App.tsx`.
4. Handle loading (skeleton), error (message and **Retry**), and empty states.
5. Check it at 375px and desktop width, and with the keyboard only.

## Check

```powershell
npm.cmd run build
```

This runs the TypeScript check and the production build. There are no automated UI tests yet, so try your change in the browser.
