# 🎨 MyScrumMaster (MSM) — UI Design System & Motion Architecture (`DESIGN_SYSTEM.md`)

> **Concept:** *"Mission Control / Neural Radar"*  
> A **TailwindCSS v4 + GSAP + Lenis + React Bits** design guide built for high-focus, low-fatigue dark surfaces where live team awareness stands out cleanly.  
> Serves as the single source of truth for both human developers and AI coding agents creating screens or components.

---

## 📑 Table of Contents
- [1. Visual Identity & Color Palette](#1-visual-identity--color-palette)
- [2. Typography & Numeric Hierarchy](#2-typography--numeric-hierarchy)
- [3. Smooth Scroll Architecture (Lenis + GSAP Ticker)](#3-smooth-scroll-architecture-lenis--gsap-ticker)
- [4. Animation Rules (GSAP)](#4-animation-rules-gsap)
- [5. React Bits Component Catalog](#5-react-bits-component-catalog)
- [6. When to Use / When to Avoid](#6-when-to-use--when-to-avoid)
- [7. Accessibility (`prefers-reduced-motion`)](#7-accessibility-prefers-reduced-motion)
- [8. New Component / AI Agent Checklist](#8-new-component--ai-agent-checklist)

---

## 1. Visual Identity & Color Palette

The dashboard is not a marketing brochure—it is a **real-time coordination radar** developers keep open all day. Surfaces stay dark and calm, while status signals remain sharp and immediately distinguishable.

### Surface & Border Layers
| Layer | Tailwind Token | Usage |
| :--- | :--- | :--- |
| **Base Canvas** | `#09090B` (`<body>`) + `.msm-grid-bg` | Page backdrop, subtle radar dot grid, and input wells |
| **Card Surface** | `bg-[#111113]` / `bg-zinc-900/80` + `backdrop-blur-sm` | Developer cards, KPI tiles, panels |
| **Inner Block / Code Surface** | `bg-[#09090B]/70` | Active task callout, file pills, webhook cards |
| **Hairline Border** | `border border-white/[0.08]` | All card and table frames (`1px` subtle hairline; `border-white/[0.15]` on hover) |

### Semantic Status Colors
| State | Color | Spotlight RGBA | Usage |
| :--- | :--- | :--- | :--- |
| **Primary Focus / Brand** | Neutral / Indigo (`indigo-400` / `indigo-500`) | `rgba(99, 102, 241, 0.16)` | Primary actions, active tab, default `SpotlightCard` |
| **`Active` (Live)** | Emerald (`emerald-400`) | `rgba(16, 185, 129, 0.18)` | Developers active within 15 min, newly created PAT |
| **`Idle`** | Amber (`amber-400`) | `rgba(245, 158, 11, 0.16)` | Sessions between 15 min–4 hr, `InProgress` warnings |
| **`Stale`** | Zinc / Slate (`zinc-400`) | `rgba(148, 163, 184, 0.12)` | Sessions older than 4 hours |
| **`DirectConflict`** | Rose (`rose-400` / `rose-500`) | `rgba(244, 63, 94, 0.20)` | Developer cards touching the same file and conflict radar banners |
| **DevOps PR / Push** | Purple / Sky | — | PR events (`purple-300`), Git push events (`sky-300`) |
| **Project Roles (`ProjectsPanel`)** | Indigo / Cyan / Zinc | — | `Owner` (`indigo-300`), `Maintainer` (`cyan-300`), `Member` (`zinc-300`), `Invited` (`amber-300`) |

---

## 2. Typography & Numeric Hierarchy

* **Headings:** `text-lg font-semibold text-white` (page/modal titles), `text-sm font-semibold text-white` (panel headings).
* **Secondary & Label Copy:** `text-xs text-zinc-400`.
* **Code, File Paths, Branches & Token Prefixes:** Always `font-mono` (e.g., `Services/AuthService.cs`, `msm_pat_...`).
* **KPI Counters & Scores:** Always `tabular-nums` to prevent horizontal jitter during count animations.

---

## 3. Smooth Scroll Architecture (Lenis + GSAP Ticker)

Scrolling across `MSM.WEB` is managed by [useSmoothScroll.ts](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/hooks/useSmoothScroll.ts) and initialized once at the root in `App.tsx`.

* **GSAP Ticker Sync:** Lenis does not spawn its own `requestAnimationFrame` loop; it runs synchronized with `gsap.ticker` with `gsap.ticker.lagSmoothing(0)`.
* **Parameter Budget:**
  * `duration: 1.05` (smooth yet snappy developer feel)
  * `smoothWheel: true`
* **Cleanup:** Unmounting calls `gsap.ticker.remove(update)` and `lenis.destroy()`.
* **Accessibility:** When `prefers-reduced-motion: reduce` is enabled, Lenis is skipped and native browser scrolling is preserved.

---

## 4. Animation Rules (GSAP)

In developer tools, motion should guide attention and convey polish—never slow the user down.

### Mandatory Technical Rules
1. **GPU-Friendly Properties Only:** Animate `transform` (`x`, `y`, `scale`), `opacity`, and brief subtle `filter: blur(...)`. Never animate `width`, `height`, `top`, `left`, or `margin`.
2. **Mandatory `gsap.context()`:** Every React component must wrap GSAP calls inside `useEffect` with `gsap.context(() => { ... }, containerRef)` and return `() => ctx.revert()` (essential for React 19 StrictMode double-mount safety).
3. **Speed Budget:**
   * Micro-transitions / tab switches: `0.25s – 0.35s` (`power2.out`)
   * Card / panel entrances: `0.40s – 0.55s` (`power3.out`)
   * List / radar card `stagger`: `0.05s – 0.07s` (total stagger completes within `~0.4s`)
4. **Landing Page ScrollTrigger Rule ([LandingPage.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/LandingPage.tsx)):**
   * Bento and architecture sections reveal once via `ScrollTrigger` (`start: 'top 84%'`, `once: true`) and never re-hide when scrolling back up.

---

## 5. React Bits Component Catalog

React Bits-inspired primitives live under `MSM.WEB/src/components/reactbits/`, tailored for TailwindCSS v4 + GSAP:

| Component | File | Purpose & Usage |
| :--- | :--- | :--- |
| **`AuroraBackground`** | [AuroraBackground.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/AuroraBackground.tsx) | Low-opacity (`opacity-25`–`40`), `pointer-events-none` ambient backdrop (`fixed inset-0 z-0`). Used in public pages and the dashboard shell. |
| **`SpotlightCard`** | [SpotlightCard.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/SpotlightCard.tsx) | Cursor-tracking radial light (`radial-gradient`) card container. Uses `rose` for conflicts, `emerald` for newly minted PATs, and subtle white/indigo by default. |
| **`BlurText`** | [BlurText.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/BlurText.tsx) | Word-by-word `blur(6px) + y: 8` → crisp reveal for hero and section headings. |
| **`ShinyText`** | [ShinyText.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/ShinyText.tsx) | Subtle metallic sweep via `msm-shiny-sweep` keyframe for live badges and navbar subtitles. |
| **`CountUp`** | [CountUp.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/CountUp.tsx) | Animates KPI values smoothly from previous to target count with `tabular-nums`. |
| **`SlideOverDrawer`** | [SlideOverDrawer.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/components/reactbits/SlideOverDrawer.tsx) | Right-aligned GSAP slide-over drawer (closes on `Escape` and backdrop click; used for creating projects, joining via invite code, and adding members). |

### Application Shell (Collapsible Left Sidebar)
* [App.tsx](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/App.tsx) provides a collapsible desktop sidebar (`w-64` ↔ `w-[76px]`) and a full-screen mobile navigation drawer, keeping the primary workspace clean and uncluttered.

---

## 6. When to Use / When to Avoid

* **Use for:**
  * KPI summary cards (`SpotlightCard` + `CountUp`)
  * Developer Radar cards and conflict highlights (`SpotlightCard` + GSAP stagger)
  * Hero / welcome headlines (`AuroraBackground` + `BlurText`)
  * Tab content transitions (`opacity + y` GSAP entrance)
* **Avoid for:**
  * Glow or spotlight effects inside form `<input>` / `<textarea>` fields
  * Wrapping dozens of small file chips individually in `BlurText` or `SpotlightCard`
  * Continuous spinning or pulsing animations on token table rows (`<tr>`)

---

## 7. Accessibility (`prefers-reduced-motion`)

Motion-sensitive users are protected system-wide:
* `@media (prefers-reduced-motion: reduce)` in [index.css](file:///c:/Users/hadi2/OneDrive/Desktop/Project/MyScrumMasterApi/MSM.WEB/src/index.css) disables CSS keyframe animations (`msm-shiny-sweep`, `msm-aurora-drift`).
* `useSmoothScroll`, `BlurText`, `CountUp`, and all `gsap.context()` effects check `window.matchMedia('(prefers-reduced-motion: reduce)').matches` and jump immediately to the resting state when active.

---

## 8. New Component / AI Agent Checklist

When adding a new page or card in `MSM.WEB`:
1. Use `SpotlightCard` for card containers (`border-white/[0.08] bg-[#111113]`).
2. Use `CountUp` for numeric KPI metrics.
3. Wrap all GSAP animations in `gsap.context(..., ref)` with `ctx.revert()` cleanup and `prefers-reduced-motion` checks.
4. Style file paths, branch names, and token strings with `font-mono`.
5. Verify zero errors with `Set-Location MSM.WEB; npm.cmd run build` (`tsc -b && vite build`).
