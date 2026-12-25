import { useEffect, useRef } from 'react';
import gsap from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import {
  AppWindow,
  ArrowRight,
  BookOpen,
  Check,
  Github,
  GitPullRequest,
  HelpCircle,
  ListTodo,
  Play,
  Radar,
  ShieldCheck,
  Terminal,
} from 'lucide-react';
import { PublicLayout, type PublicPageKey } from './PublicLayout';
import { UpdateList } from './UpdateList';
import { SOURCE_URL } from '../lib/siteContent';
import { UPDATES } from '../lib/updates';
import { BlurText } from './reactbits/BlurText';
import { CountUp } from './reactbits/CountUp';
import { SpotlightCard } from './reactbits/SpotlightCard';

gsap.registerPlugin(ScrollTrigger);

interface LandingPageProps {
  isAuthenticated: boolean;
  onNavigatePage: (page: PublicPageKey) => void;
  onEnterDashboard: () => void;
  onOpenAuth: () => void;
}

const ENGINEERING_PILLS = [
  { label: 'Zero Source Code Transmitted', accent: true },
  { label: 'Open Source · MIT', accent: false },
  { label: '15 AI Agent Tools (MCP)', accent: false },
  { label: '.NET 10 + SignalR', accent: false },
  { label: 'React 19 + Vite 6', accent: false },
] as const;

const COMPARISON_ROWS = [
  {
    topic: 'Duplicate Work',
    before: 'Two developers unknowingly have their agents build the same service or API endpoint from scratch.',
    after: 'AI agents call msm_check_overlap before writing code and immediately see active teammate work.',
  },
  {
    topic: 'Conflict Detection',
    before: 'Collisions only surface days later when a Pull Request is opened or during merge.',
    after: 'Live Radar and System Tray alert the moment files are saved—before anyone pushes.',
  },
  {
    topic: 'Sprint & Context',
    before: 'Agents scan the entire repo, burning tokens while staying blind to open PRs and sprint cards.',
    after: 'msm_get_plan and msm_get_context deliver only the focused, relevant context.',
  },
  {
    topic: 'Code Privacy',
    before: 'Teams hesitate to upload proprietary source code to third-party analysis services.',
    after: 'Git inspection is 100% read-only; zero lines of source code ever leave your machine.',
  },
];

export function LandingPage({
  isAuthenticated,
  onNavigatePage,
  onEnterDashboard,
  onOpenAuth,
}: LandingPageProps) {
  const rootRef = useRef<HTMLDivElement>(null);
  const videoRef = useRef<HTMLVideoElement>(null);

  useEffect(() => {
    const root = rootRef.current;
    if (!root) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    videoRef.current?.play().catch(() => undefined);

    const ctx = gsap.context(() => {
      gsap.fromTo(
        '[data-hero-stagger]',
        { opacity: 0, y: 14 },
        {
          opacity: 1,
          y: 0,
          duration: 0.5,
          stagger: 0.07,
          ease: 'power3.out',
          clearProps: 'transform',
        }
      );

      gsap.fromTo(
        '[data-reveal-bento]',
        { opacity: 0, y: 16 },
        {
          opacity: 1,
          y: 0,
          duration: 0.45,
          stagger: 0.06,
          ease: 'power2.out',
          clearProps: 'transform',
          scrollTrigger: {
            trigger: '[data-bento-grid]',
            start: 'top 85%',
            once: true,
          },
        }
      );

      gsap.fromTo(
        '[data-reveal-arch]',
        { opacity: 0, y: 14 },
        {
          opacity: 1,
          y: 0,
          duration: 0.45,
          stagger: 0.08,
          ease: 'power2.out',
          clearProps: 'transform',
          scrollTrigger: {
            trigger: '[data-arch-grid]',
            start: 'top 85%',
            once: true,
          },
        }
      );
    }, root);

    return () => ctx.revert();
  }, []);

  function watchDemo() {
    const video = videoRef.current;
    if (!video) return;
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    video.scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'center' });
    video.currentTime = 0;
    // The controls stay usable when the browser does not allow it.
    video.play().catch(() => undefined);
  }

  return (
    <PublicLayout
      activePage="home"
      isAuthenticated={isAuthenticated}
      onNavigatePage={onNavigatePage}
      onEnterDashboard={onEnterDashboard}
      onOpenAuth={onOpenAuth}
    >
      <div ref={rootRef}>
        {/* Hero */}
        <section className="pt-12 pb-12 sm:pt-16 md:pt-24 md:pb-20">
          <div className="mx-auto max-w-4xl text-center">
            <div
              data-hero-stagger=""
              className="mb-6 inline-flex items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.03] px-3.5 py-1 text-xs font-medium text-zinc-300"
            >
              <span className="relative flex h-1.5 w-1.5">
                <span className="msm-pulse-ring absolute inline-flex h-full w-full rounded-full bg-emerald-400" />
                <span className="relative inline-flex h-1.5 w-1.5 rounded-full bg-emerald-400" />
              </span>
              <span>Real-Time Team Awareness · Read-Only Git + MCP</span>
            </div>

            <h1
              data-hero-stagger=""
              className="text-3xl font-semibold tracking-tight text-zinc-50 sm:text-5xl lg:text-6xl lg:leading-[1.08]"
            >
              <BlurText className="justify-center" text="Ship in parallel without waiting or colliding." />
            </h1>

            <p
              data-hero-stagger=""
              className="mx-auto mt-5 max-w-2xl text-sm leading-relaxed text-zinc-400 sm:text-base lg:text-lg"
            >
              <span className="text-zinc-200">Live project awareness</span> for teams using
              Antigravity, Cursor, Claude, and Codex — everyone starts new features in parallel while
              AI agents stay instantly aware of each other’s branches and files before push.
            </p>

            <div
              data-hero-stagger=""
              className="mt-8 flex flex-col items-stretch justify-center gap-3 sm:flex-row sm:flex-wrap sm:items-center"
            >
              <button
                type="button"
                onClick={isAuthenticated ? onEnterDashboard : onOpenAuth}
                className="inline-flex items-center justify-center gap-2 rounded-lg bg-zinc-100 px-6 py-3 text-sm font-medium text-zinc-950 transition hover:bg-white"
              >
                {isAuthenticated ? 'Open Dashboard' : 'Get Started'}
                <ArrowRight className="h-4 w-4" />
              </button>
              <button
                type="button"
                onClick={watchDemo}
                className="inline-flex items-center justify-center gap-2 rounded-lg border border-white/[0.12] bg-white/[0.04] px-6 py-3 text-sm font-medium text-zinc-100 transition hover:border-white/[0.20] hover:bg-white/[0.08]"
              >
                <Play className="h-3.5 w-3.5 text-emerald-400" />
                Watch the Demo
              </button>
              <a
                href={SOURCE_URL}
                target="_blank"
                rel="noopener"
                className="inline-flex items-center justify-center gap-2 rounded-lg px-4 py-3 text-sm font-medium text-zinc-300 transition hover:bg-white/[0.04] hover:text-white"
              >
                <Github className="h-4 w-4" />
                View the code on GitHub
              </a>
            </div>

            {/* Engineering Credibility Strip */}
            <div
              data-hero-stagger=""
              aria-label="Engineering highlights"
              className="mt-7 flex flex-wrap items-center justify-center gap-2"
            >
              {ENGINEERING_PILLS.map((pill) => (
                <span
                  key={pill.label}
                  className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#111113]/80 px-3 py-1 font-mono text-[11px] text-zinc-400"
                >
                  {pill.accent && (
                    <span
                      aria-hidden="true"
                      className="h-1.5 w-1.5 shrink-0 rounded-full bg-emerald-400"
                    />
                  )}
                  <span>{pill.label}</span>
                </span>
              ))}
            </div>
          </div>

          <div data-hero-stagger="" className="mt-12 sm:mt-16">
            <div className="relative mx-auto w-full max-w-6xl rounded-[20px] border border-white/[0.07] bg-white/[0.02] p-1 sm:p-1.5">
              <div
                aria-hidden="true"
                className="pointer-events-none absolute inset-x-10 top-0 z-10 h-px bg-gradient-to-r from-transparent via-white/25 to-transparent"
              />
              <video
                ref={videoRef}
                src="/demo.mp4"
                poster="/demo-poster.jpg"
                controls
                muted
                loop
                playsInline
                preload="none"
                width={1920}
                height={1080}
                aria-label="Product story with captions; turn on the sound for the voice. Two people change the same file and get a merge conflict. With MyScrumMaster, a Markdown plan becomes a board, a warning arrives before the push, AI agents follow the shared plan, changes send notifications in real time, and the whole project is on one map. It is open source on GitHub."
                className="block h-auto w-full rounded-[15px] bg-[#09090B]"
              />
            </div>
          </div>
        </section>

        {/* Impact Metrics */}
        <section className="pb-14">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <SpotlightCard className="p-5 sm:p-6">
              <div className="flex items-baseline gap-1.5 tabular-nums">
                <span className="text-2xl font-semibold tracking-tight text-zinc-100 sm:text-3xl">
                  <CountUp value={3} />
                </span>
                <span className="text-sm font-medium text-zinc-400">layers</span>
              </div>
              <div className="mt-2 text-xs font-medium text-zinc-200 sm:text-[13px]">
                Hybrid Conflict Analysis
              </div>
              <p className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                File matching, active task intent, and similar task wording
              </p>
            </SpotlightCard>

            <SpotlightCard className="p-5 sm:p-6">
              <div className="flex items-baseline gap-1.5 tabular-nums">
                <span className="text-2xl font-semibold tracking-tight text-zinc-100 sm:text-3xl">
                  <CountUp value={5} />
                </span>
                <span className="text-sm font-medium text-zinc-400">IDEs</span>
              </div>
              <div className="mt-2 text-xs font-medium text-zinc-200 sm:text-[13px]">
                One-Command MCP Setup
              </div>
              <p className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                First-class support for Antigravity, Cursor, Claude Code, Codex, and OpenCode
              </p>
            </SpotlightCard>

            <SpotlightCard className="p-5 sm:p-6">
              <div className="flex items-baseline gap-1.5 tabular-nums">
                <span className="text-2xl font-semibold tracking-tight text-zinc-100 sm:text-3xl">
                  <CountUp value={15} />
                </span>
                <span className="text-sm font-medium text-zinc-400">tools</span>
              </div>
              <div className="mt-2 text-xs font-medium text-zinc-200 sm:text-[13px]">
                Live MCP Toolset
              </div>
              <p className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                Overlap checks, task claiming, scoped context, and shared sprint plans
              </p>
            </SpotlightCard>

            <SpotlightCard className="p-5 sm:p-6">
              <div className="flex items-baseline gap-1.5 tabular-nums">
                <span className="text-2xl font-semibold tracking-tight text-zinc-100 sm:text-3xl">
                  <CountUp value={0} />
                </span>
                <span className="text-sm font-medium text-zinc-400">lines</span>
              </div>
              <div className="mt-2 flex items-center gap-1.5 text-xs font-medium text-zinc-200 sm:text-[13px]">
                <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
                <span>Source Code Uploaded</span>
              </div>
              <p className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                100% read-only Git; only file paths, branch names, and line stats
              </p>
            </SpotlightCard>
          </div>
        </section>

        {/* Before vs After Comparison (Desktop Table + Mobile Cards) */}
        <section className="py-10">
          <div className="mb-6 max-w-2xl">
            <h2 className="text-xl font-semibold tracking-tight text-zinc-100 sm:text-2xl">
              What Changes? (Before vs After)
            </h2>
            <p className="mt-1.5 text-sm text-zinc-400">
              Turns your team’s isolated AI agents into a synchronized engineering team.
            </p>
          </div>

          <div className="hidden overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113] md:block">
            <table className="w-full text-left text-xs sm:text-[13px]">
              <thead className="bg-[#09090B] text-zinc-500">
                <tr>
                  <th className="px-5 py-3.5 font-medium">Area</th>
                  <th className="px-5 py-3.5 font-medium">Isolated AI Agents</th>
                  <th className="px-5 py-3.5 font-medium text-zinc-200">MyScrumMaster</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/[0.06]">
                {COMPARISON_ROWS.map((row) => (
                  <tr key={row.topic}>
                    <td className="px-5 py-4 font-medium text-zinc-100">{row.topic}</td>
                    <td className="px-5 py-4 text-zinc-500">{row.before}</td>
                    <td className="px-5 py-4 text-zinc-200">
                      <span className="inline-flex items-start gap-1.5">
                        <Check className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-400" />
                        <span>{row.after}</span>
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="space-y-3 md:hidden">
            {COMPARISON_ROWS.map((row) => (
              <SpotlightCard key={row.topic} className="p-4 text-xs">
                <div className="font-semibold text-zinc-100">{row.topic}</div>
                <div className="mt-2 rounded-lg border border-white/[0.06] bg-[#09090B] p-2.5 text-zinc-500">
                  <span className="block text-[10px] font-medium tracking-wider uppercase text-zinc-600">
                    Before
                  </span>
                  {row.before}
                </div>
                <div className="mt-2 rounded-lg border border-emerald-500/20 bg-emerald-500/[0.05] p-2.5 text-zinc-200">
                  <span className="block text-[10px] font-medium tracking-wider uppercase text-emerald-400">
                    With MyScrumMaster
                  </span>
                  {row.after}
                </div>
              </SpotlightCard>
            ))}
          </div>
        </section>

        {/* Core Platform Modules */}
        <section className="py-10">
          <div className="mb-6 max-w-xl">
            <h2 className="text-xl font-semibold tracking-tight text-zinc-100 sm:text-2xl">
              Platform Modules
            </h2>
            <p className="mt-1.5 text-sm text-zinc-400">
              Web Dashboard, local CLI, Windows System Tray, and MCP server working seamlessly together.
            </p>
          </div>

          <div data-bento-grid="" className="grid gap-4 md:grid-cols-2">
            <SpotlightCard data-reveal-bento="" className="p-6">
              <div className="mb-3 flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                <Radar className="h-4 w-4" />
              </div>
              <h3 className="text-sm font-semibold text-zinc-100">Pre-Push Conflict Radar</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Streams active branches, added/removed line counts, and touched methods in real time
                over SignalR. Stale sessions (4+ hours) are filtered out automatically.
              </p>
            </SpotlightCard>

            <SpotlightCard data-reveal-bento="" className="p-6">
              <div className="mb-3 flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                <ListTodo className="h-4 w-4" />
              </div>
              <h3 className="text-sm font-semibold text-zinc-100">Shared Project Plan (Kanban + MCP)</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Generate a sprint board from Markdown checklists in one click. Agents read tasks via{' '}
                <code className="font-mono text-zinc-300">msm_get_plan</code> and update
                card status as they progress.
              </p>
            </SpotlightCard>

            <SpotlightCard data-reveal-bento="" className="p-6">
              <div className="mb-3 flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                <GitPullRequest className="h-4 w-4" />
              </div>
              <h3 className="text-sm font-semibold text-zinc-100">Azure DevOps Webhook &amp; Sync</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Ingests Push and Pull Request events via Service Hooks or read-only REST sync into a
                unified timeline with direct links to every PR.
              </p>
            </SpotlightCard>

            <SpotlightCard data-reveal-bento="" className="p-6">
              <div className="mb-3 flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                <AppWindow className="h-4 w-4" />
              </div>
              <h3 className="text-sm font-semibold text-zinc-100">CLI + Windows System Tray</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Zero-SDK <code className="font-mono text-zinc-300">msm.exe</code> installed via a
                single PowerShell command, paired with{' '}
                <code className="font-mono text-zinc-300">msm-tray.exe</code> for quiet desktop
                conflict alerts.
              </p>
            </SpotlightCard>
          </div>
        </section>

        {/* 3-Step Flow */}
        <section className="py-10">
          <div className="mb-6 max-w-xl">
            <h2 className="text-xl font-semibold tracking-tight text-zinc-100 sm:text-2xl">
              How It Works in 3 Steps
            </h2>
          </div>

          <div data-arch-grid="" className="grid gap-4 md:grid-cols-3">
            <SpotlightCard data-reveal-arch="" className="p-5">
              <div className="font-mono text-[11px] text-zinc-500">01 · ONE-LINE INSTALL</div>
              <h3 className="mt-1.5 text-sm font-semibold text-zinc-100">Install &amp; Connect IDE</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Run <code className="font-mono text-zinc-300">install.ps1</code> from the Download
                page, then wire up Antigravity, Cursor, Claude, Codex, or OpenCode with{' '}
                <code className="font-mono text-zinc-300">msm setup --ide all</code>.
              </p>
            </SpotlightCard>

            <SpotlightCard data-reveal-arch="" className="p-5">
              <div className="font-mono text-[11px] text-zinc-500">02 · WORKSPACE</div>
              <h3 className="mt-1.5 text-sm font-semibold text-zinc-100">Link Team &amp; Repo</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Create a workspace for your existing Git repository and invite teammates with a
                project invite code (<code className="font-mono text-zinc-300">MSM-XXXX-XXXX</code>).
              </p>
            </SpotlightCard>

            <SpotlightCard data-reveal-arch="" className="p-5">
              <div className="font-mono text-[11px] text-zinc-500">03 · AUTO COORDINATION</div>
              <h3 className="mt-1.5 text-sm font-semibold text-zinc-100">Zero Duplicate Work</h3>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                Your IDE launches <code className="font-mono text-zinc-300">msm mcp-serve</code> in
                the background so every teammate sees live activity across Dashboard and System Tray.
              </p>
            </SpotlightCard>
          </div>
        </section>

        {/* Latest update */}
        <section className="py-10">
          <div className="mb-6 flex flex-wrap items-end justify-between gap-3">
            <h2 className="text-xl font-semibold tracking-tight text-zinc-100 sm:text-2xl">What’s New</h2>
            <button
              type="button"
              onClick={() => onNavigatePage('updates')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-4 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
            >
              See All Updates
              <ArrowRight className="h-3.5 w-3.5" />
            </button>
          </div>
          <UpdateList updates={UPDATES.slice(0, 1)} />
        </section>

        {/* Bottom Dedicated Navigation CTA */}
        <section className="py-10 pb-16">
          <SpotlightCard className="p-6">
            <div className="flex flex-wrap items-center justify-between gap-5">
              <div>
                <div className="flex items-center gap-2 text-base font-semibold text-zinc-100">
                  <ShieldCheck className="h-4 w-4 text-emerald-400" />
                  Ready to connect your team?
                </div>
                <p className="mt-1 text-xs text-zinc-400">
                  Jump directly to CLI downloads, the full MCP/CLI reference, or the troubleshooting FAQ.
                </p>
              </div>

              <div className="flex w-full flex-col gap-2.5 sm:w-auto sm:flex-row sm:flex-wrap sm:items-center">
                <button
                  type="button"
                  onClick={() => onNavigatePage('download')}
                  className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  <Terminal className="h-3.5 w-3.5" />
                  Download &amp; Setup
                </button>
                <button
                  type="button"
                  onClick={() => onNavigatePage('docs')}
                  className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-4 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
                >
                  <BookOpen className="h-3.5 w-3.5" />
                  Documentation
                </button>
                <button
                  type="button"
                  onClick={() => onNavigatePage('help')}
                  className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-4 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
                >
                  <HelpCircle className="h-3.5 w-3.5" />
                  Help &amp; FAQ
                </button>
              </div>
            </div>
          </SpotlightCard>
        </section>
      </div>
    </PublicLayout>
  );
}
