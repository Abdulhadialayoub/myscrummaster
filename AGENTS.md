# MyScrumMaster (MSM) — Development & Architecture Rules

This document defines the Backend (.NET 10) and Frontend (`MSM.WEB` React + TypeScript) development standards, folder/layer structure, design system, and verification rules for the **myscrummaster** repository. All AI agents and developers must follow these rules when writing new code or modifying existing code.

---

## 1. General Project Rules

- **Solution and Project Names**: Preserve `MyScrumMaster.slnx` and the `MSM.*` naming scheme (`MSM.COMMON`, `MSM.DAL`, `MSM.BL`, `MSM.UI`, `MSM.CLI`, `MSM.TRAY`, `MSM.Tests`, `MSM.WEB`).
- **Secret Security**: Never commit database passwords, connection strings, PAT tokens, or JWT signing keys to Git-tracked files. For local development, use `.NET User Secrets` for `MSM.UI` and `.env` (covered by `.gitignore`).
- **Language Policy (English Only)**:
  - **English only** across all code, UI copy, error and validation messages (backend API/validators, frontend `api.ts`/forms), Tray alerts, tests, and documentation.
  - All C# / TypeScript class, method, variable, file, DTO field, and API route names must be written in clear, idiomatic English.
- **Clean Code (No Duplication)**:
  - Before adding a function, search for an existing one. Shared code is listed under "Reuse Before You Write" in `docs/backend.md` and `MSM.WEB/README.md`; add new shared helpers to those lists.
  - Write each business rule once, access checks above all. When a second place needs it, move it to a shared helper.
  - Do not add abstractions, options, or parameters that nothing uses yet, and delete code that is no longer used.
  - Follow the rules in `.github/CONTRIBUTING.md`.
- **Documentation**: Keep `README.md` a short entry page. Details belong in `docs/` and `MSM.WEB/README.md` (frontend). Update them in the same change as the code.
- **What's New**: When a change is visible to users, add it to `MSM.WEB/src/lib/updates.ts` in the same change, in plain words for users. It appears on `/updates` and the landing page with the next deploy; there is no API for it.

---

## 2. Backend Standards (.NET 10 — `MSM.*`)

### 2.1 Layered Architecture & Dependency Direction
- `MSM.COMMON`: Shared `record` DTOs, enums, error codes, and `ServiceResult` types (no business logic or EF dependencies).
- `MSM.DAL`: EF Core `MsmDbContext`, PostgreSQL + `pgvector` entities, and repository implementations (depends on `MSM.COMMON`).
- `MSM.BL`: Business logic services, FluentValidation validators, helpers, and option classes (depends on `MSM.COMMON` and `MSM.DAL`).
- `MSM.UI`: ASP.NET Core Web API controllers, SignalR hub, authentication middleware/handlers, and static SPA hosting (`MSM.BL`, `MSM.DAL`, `MSM.COMMON`).
- `MSM.CLI` (`msm`) & `MSM.TRAY` (`msm-tray`): Local Git inspection, MCP stdio server, and Windows system tray application.
- `MSM.Tests`: xUnit unit and security tests.

### 2.2 Mandatory `Abstract/` and `Concrete/` Separation
Interfaces and concrete classes are strictly separated across all projects:
- **Every `interface`** lives in its project's `Abstract/` folder (`namespace <Project>.Abstract;`).
  - Examples: `MSM.DAL/Abstract/`, `MSM.BL/Abstract/`, `MSM.CLI/Abstract/`.
  - `Abstract/` folders and files contain **interfaces only**; never add `class`, `record`, `struct`, or `enum` types there.
- **Every concrete class** (`*Service`, `*Repository`, `*Store`, `*Engine`, `*Publisher`, `*Client`, `*Inspector`, `MsmDbContext`, etc.) lives in its project's `Concrete/` folder (`namespace <Project>.Concrete;`).
  - Examples: `MSM.DAL/Concrete/` (and `MSM.DAL/Concrete/InMemory/` for tests), `MSM.BL/Concrete/`, `MSM.UI/Concrete/`, `MSM.CLI/Concrete/`.
- Never mix interfaces and concrete classes in the same file or folder; do not create mixed `Services/` or `Client/` folders.

### 2.3 C# Coding & Formatting Rules (`.editorconfig`)
- **Indentation & File Format**: 4 spaces, UTF-8, LF line endings, trailing newline.
- **Namespaces & Usings**: Use file-scoped namespaces (`namespace MSM.BL.Concrete;`). Leave no unused `using` directives (zero `IDE0005` warnings).
- **DI & Time Management**: Prefer C# primary constructors for Dependency Injection; inject `TimeProvider` instead of calling `DateTime.UtcNow` directly in business logic.
- **Async Methods**: All async methods end with the `Async` suffix and accept `CancellationToken cancellationToken = default`.
- **DTO & Entity Isolation**: Use immutable `record` DTOs under `MSM.COMMON/Dtos/`; never return `MSM.DAL/Entities/` directly from controllers.
- **Validation**: Validate all request DTOs with `FluentValidation` under `MSM.BL/Validators/`.
- **Data Access**: The business layer accesses the database strictly through `MSM.DAL.Abstract` interfaces; production uses PostgreSQL (`pgvector`), and unit tests use `MSM.DAL.Concrete.InMemory`.
- **Authentication & Security**: Supports JWT + PAT (`msm_pat_`). Always read user identity server-side from `ClaimsPrincipal` (never trust client-spoofed email/identity fields). In Production, refuse to start with the default development JWT key and keep default admin seeding disabled.
- **Error Handling & Error Codes**: Never use `throw` / `ValidateAndThrowAsync` for control flow on expected business or validation errors (`400`, `401`, `403`, `404`, `409`); services return `MSM.COMMON.Results.ServiceResult` and controllers produce `ProblemDetails` directly via `MsmControllerBase.ValidateRequestAsync` / `ToActionResult` (so debuggers do not break on routine client errors). Unexpected runtime/database errors (`500`, `503`) are handled by `GlobalExceptionHandler`, and rate limits (`429`) via `OnRejected`, both returning `MSM.COMMON.Errors.ApiErrorCodes`-based `errorCode` and `correlationId`.

### 2.4 Backend Build & Test Verification
Because Visual Studio may be running `MSM.UI` in Debug mode, always run verifications in **`Release` configuration** to avoid file lock errors:
```powershell
dotnet build MyScrumMaster.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet test MSM.Tests/MSM.Tests.csproj -c Release --no-build --disable-build-servers
```
Target: **0 Warnings, 0 Errors** and all tests (`MSM.Tests`) passing.

---

## 3. Frontend Standards (`MSM.WEB` — React 19 + TypeScript + Vite 6 + Tailwind v4)

### 3.1 Tech Stack & Folder Layout
- **Stack**: React 19, TypeScript (strict), Vite 6, Tailwind CSS v4 (`@tailwindcss/vite`), `lucide-react`, `@microsoft/signalr`, `lenis`, `gsap`.
- **Code Format**: 2-space indentation, functional components, and explicit TypeScript interfaces/types.
- **Folders**:
  - `src/components/`: Page and panel components (`LandingPage.tsx`, `DownloadsAndSetupPanel.tsx`, `DocsPage.tsx`, `HelpPage.tsx`, `LiveRadarPanel.tsx`, etc.).
  - `src/components/dashboard/`, `admin/`, `plan/`, `projects/`, `radar/`, `profile/`: Parts of one large page (for example the plan board and its drawers). Split a page that grows past a few hundred lines the same way.
  - `src/components/reactbits/`: Reusable visual effect and UI components (`AuroraBackground.tsx`, `SpotlightCard.tsx`, `SlideOverDrawer.tsx`, etc.).
  - `src/hooks/`: Custom React hooks (`useLiveUpdates.ts`, `useTeamAlerts.ts`, `useSmoothScroll.ts`).
  - `src/lib/api.ts`: Centralizes all HTTP requests through `requestJson` and `ApiError`; avoid scattered `fetch` calls in components.
  - `src/lib/format.ts`: Shared date and initials formatting.
  - `src/lib/serverUrl.ts`: Address of the API (`VITE_API_URL`, or the same site).
  - `src/lib/navigation.ts`: Page paths, tab names, and browser storage keys.
  - `src/lib/signalr.ts`: Live SignalR connection management.
  - `src/lib/types.ts`: TypeScript mirrors of backend DTOs and enum normalizer functions (`normalizeActivityStatus`, `normalizeOverlapStatus`).

### 3.2 Design System (Linear / Vercel Dark Aesthetic)
- **Color Palette (Monochrome Dark Theme)**:
  - Primary canvas (`<body>`): `#09090B`
  - Elevated card/panel surface: `#111113`
  - Hairline borders: `border-white/[0.08]` (`border-white/[0.15]` on hover)
  - Primary text: `#F4F4F5` / `text-zinc-100`; secondary text: `text-zinc-400`
- **Typography**: `Inter` for UI copy; `JetBrains Mono` (`.font-mono`) for code blocks, branch names, CLI commands, and tokens.
- **Color Discipline**: Avoid noisy multi-color neon gradients. Reserve color strictly for semantic status indicators (`emerald` = active/success, `amber` = related/warning, `rose`/`red` = conflict/error).
- **Background Stacking Rule**: The `#09090B` base background lives on `<body>`; `AuroraBackground` sits at `fixed inset-0 z-0`; page shells use `relative z-10` and must not add opaque `bg-[#09090B]` wrappers that occlude the animated background.
- **Accessibility**: Custom CSS animations in `src/index.css` respect `@media (prefers-reduced-motion: reduce)`.

### 3.3 Routing & Responsive Rules
- **Public Pages**: `/`, `/download`, `/docs`, `/updates`, `/help` routes are managed via `history.pushState` in `PublicLayout.tsx`.
- **Dashboard**: `App.tsx` uses a fluid full-width layout; `components/dashboard/` holds the categorized sidebar (`WORKSPACE`, `MANAGEMENT`, `TOOLS & SUPPORT`).
- **Mobile Compatibility (`375px+`)**:
  - Strictly prevent horizontal page overflow (`overflow-x`).
  - Apply `min-w-0` on grid and flex children to prevent blowout.
  - Use a full-screen menu overlay on mobile; render card layouts instead of wide desktop tables; restrict `overflow-x-auto` to code and table blocks only.

### 3.4 UX & Accessibility Standards
- **Destructive Action Protection**: Never use `window.confirm()` for irreversible actions (deleting items, removing members, revoking tokens); use dark-theme **2-step inline confirmation** (`Confirm` / `Cancel`).
- **Error & Loading States**: Never swallow API errors with silent `catch {}`; `MSM.WEB/src/lib/api.ts` maps backend `errorCode` values and empty-body HTTP status codes to clear English messages (never show raw `HTTP 500`) and provides a **Retry** action. Show layout-matching **skeleton cards** instead of plain loading text. Only opening the whole app shows the animated `StartScreen.tsx`; `ConnectionNotice.tsx` tells the user when live updates stop.
- **Dark Theme Forms, Dropdowns & Autofill**: Lock browser autofill styles (`input:-webkit-autofill`) to dark background (`#09090B`) and light text (`#F4F4F5`); use `src/components/reactbits/CustomSelect.tsx` and `color-scheme: dark` instead of native OS blue `<select>` menus.
- **Feedback (Toast) & Clipboard**: Use the centralized auto-dismissing `ToastStack` for success/info/error feedback; wrap clipboard writes in `try/catch` with visual confirmation.
- **Keyboard & Accessibility**: Preserve `focus-visible` rings on all interactive elements; close modals, drawers, and mobile menus on `Escape` and lock background `body` scroll; include show/hide toggles on password inputs.
- **Continuity & Live Status**: Persist the active Dashboard tab (`activeTab`) across page reloads (`F5`); keep SignalR live connection status visible on both desktop and mobile.

### 3.5 Frontend Build Verification
Use `npm.cmd` instead of `npm` on Windows PowerShell to avoid execution policy blocks:
```powershell
Set-Location "MSM.WEB"; npm.cmd run build; npm.cmd test
```
Target: `tsc -b && vite build` completes with **0 errors** and all tests pass. Put tests next to the file they cover (`*.test.ts(x)`), using `src/test/helpers.ts`.
