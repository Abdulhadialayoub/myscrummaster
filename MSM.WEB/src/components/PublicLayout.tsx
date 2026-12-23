import { useEffect, useRef, useState, type ReactNode } from 'react';
import gsap from 'gsap';
import { ArrowRight, ArrowUpRight, ChevronRight, Download, Github, Menu, ShieldCheck, X } from 'lucide-react';
import { BrandLogo } from './BrandLogo';
import { ThemeToggleButton } from './ThemeToggleButton';
import { AuroraBackground } from './reactbits/AuroraBackground';
import { ShinyText } from './reactbits/ShinyText';
import { useSmoothScroll } from '../hooks/useSmoothScroll';

export type PublicPageKey = 'home' | 'download' | 'docs' | 'help';

interface PublicLayoutProps {
  activePage: PublicPageKey;
  isAuthenticated: boolean;
  onNavigatePage: (page: PublicPageKey) => void;
  onEnterDashboard: () => void;
  onOpenAuth: () => void;
  children: ReactNode;
}

const GITHUB_REPO_URL = 'https://github.com/Abdulhadialayoub/myscrummaster';

const NAV_ITEMS: { key: PublicPageKey; label: string; desc: string }[] = [
  { key: 'home', label: 'Home', desc: 'Interactive product demo and overview' },
  { key: 'download', label: 'Download & Setup', desc: 'CLI, System Tray, and IDE MCP wizard' },
  { key: 'docs', label: 'Docs', desc: 'Architecture, read-only Git, and MCP reference' },
  { key: 'help', label: 'Help & FAQ', desc: 'Troubleshooting and frequently asked questions' },
];

export function PublicLayout({
  activePage,
  isAuthenticated,
  onNavigatePage,
  onEnterDashboard,
  onOpenAuth,
  children,
}: PublicLayoutProps) {
  useSmoothScroll();
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [scrolled, setScrolled] = useState(false);
  const mainRef = useRef<HTMLElement>(null);

  useEffect(() => {
    const syncScrollState = () => {
      const next = window.scrollY > 8;
      setScrolled((prev) => (prev === next ? prev : next));
    };

    syncScrollState();
    window.addEventListener('scroll', syncScrollState, { passive: true });
    return () => window.removeEventListener('scroll', syncScrollState);
  }, []);

  useEffect(() => {
    const main = mainRef.current;
    if (!main || activePage === 'home') return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      const staggerTargets = main.querySelectorAll('[data-page-stagger]');
      if (staggerTargets.length > 0) {
        gsap.fromTo(
          staggerTargets,
          { opacity: 0, y: 14 },
          {
            opacity: 1,
            y: 0,
            duration: 0.4,
            stagger: 0.07,
            ease: 'power3.out',
            clearProps: 'transform',
          }
        );
      } else {
        gsap.fromTo(
          main,
          { opacity: 0, y: 10 },
          { opacity: 1, y: 0, duration: 0.32, ease: 'power3.out', clearProps: 'transform' }
        );
      }
    }, mainRef);

    return () => ctx.revert();
  }, [activePage]);

  useEffect(() => {
    if (!mobileNavOpen) return;

    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';

    function handleKeyDown(e: KeyboardEvent) {
      if (e.key === 'Escape') {
        setMobileNavOpen(false);
      }
    }

    function handleResize() {
      if (window.innerWidth >= 768) {
        setMobileNavOpen(false);
      }
    }

    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('resize', handleResize);
    return () => {
      document.body.style.overflow = previousOverflow;
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('resize', handleResize);
    };
  }, [mobileNavOpen]);

  function go(page: PublicPageKey) {
    setMobileNavOpen(false);
    onNavigatePage(page);
  }

  return (
    <div className="relative flex min-h-screen flex-col text-zinc-100">
      <AuroraBackground variant="hero" showGitGraph={activePage === 'home'} />

      <header
        className={`sticky top-0 z-30 border-b transition-colors duration-200 ${
          scrolled
            ? 'border-white/[0.06] bg-[#09090B]/80 backdrop-blur-md'
            : 'border-transparent bg-transparent'
        }`}
      >        <div className="mx-auto flex max-w-[1380px] items-center justify-between gap-4 px-4 py-3.5 sm:px-6 lg:px-10">
          <button
            type="button"
            onClick={() => go('home')}
            className="flex items-center gap-2.5 text-left"
          >
            <div className="flex h-8 w-8 items-center justify-center rounded-lg border border-white/[0.12] bg-white/[0.04] text-zinc-100">
              <BrandLogo className="h-4 w-4" />
            </div>
            <div>
              <span className="text-sm font-semibold tracking-tight text-zinc-100">MyScrumMaster</span>{' '}
              <ShinyText text="Project Brain" className="text-xs font-medium" />
            </div>
          </button>

          <nav className="hidden items-center gap-1 md:flex">
            {NAV_ITEMS.map((item) => {
              const active = activePage === item.key;
              return (
                <button
                  key={item.key}
                  type="button"
                  onClick={() => go(item.key)}
                  className={`rounded-lg px-3 py-1.5 text-xs font-medium transition lg:px-3.5 lg:text-[13px] ${
                    active
                      ? 'bg-white/[0.09] text-white'
                      : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-100'
                  }`}
                >
                  {item.label}
                </button>
              );
            })}
          </nav>

          <div className="flex items-center gap-2">
            <a
              href={GITHUB_REPO_URL}
              target="_blank"
              rel="noreferrer"
              aria-label="View MyScrumMaster on GitHub"
              title="GitHub Repository (MIT)"
              className="hidden items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.02] px-2.5 py-1.5 text-xs font-medium text-zinc-400 transition hover:border-white/[0.16] hover:bg-white/[0.06] hover:text-zinc-100 md:inline-flex"
            >
              <Github className="h-3.5 w-3.5" />
              <span className="hidden lg:inline">GitHub</span>
            </a>

            {isAuthenticated ? (
              <button
                type="button"
                onClick={onEnterDashboard}
                className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                Back to Dashboard
                <ArrowRight className="h-3.5 w-3.5" />
              </button>
            ) : (
              <>
                <button
                  type="button"
                  onClick={onOpenAuth}
                  className="hidden rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07] sm:inline-flex"
                >
                  Sign In
                </button>
                <button
                  type="button"
                  onClick={onOpenAuth}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  Get Started
                  <ArrowRight className="h-3.5 w-3.5" />
                </button>
              </>
            )}

            <ThemeToggleButton />

            <button
              type="button"
              onClick={() => setMobileNavOpen(true)}
              aria-label="Open menu"
              className="rounded-lg border border-white/[0.08] bg-[#111113] p-1.5 text-zinc-300 hover:text-white md:hidden"
            >
              <Menu className="h-4 w-4" />
            </button>
          </div>
        </div>
      </header>

      {/* Full-Screen Mobile Navigation Overlay */}
      {mobileNavOpen && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label="Mobile Navigation"
          className="fixed inset-0 z-50 flex flex-col bg-[#09090B] md:hidden"
        >
          {/* Overlay Top Bar */}
          <div className="flex items-center justify-between border-b border-white/[0.06] px-4 py-3.5">
            <button
              type="button"
              onClick={() => go('home')}
              className="flex items-center gap-2.5 text-left"
            >
              <div className="flex h-8 w-8 items-center justify-center rounded-lg border border-white/[0.12] bg-white/[0.04] text-zinc-100">
                <BrandLogo className="h-4 w-4" />
              </div>
              <div>
                <span className="text-sm font-semibold tracking-tight text-zinc-100">MyScrumMaster</span>{' '}
                <ShinyText text="Project Brain" className="text-xs font-medium" />
              </div>
            </button>

            <div className="flex items-center gap-2">
              <ThemeToggleButton />
              <button
                type="button"
                onClick={() => setMobileNavOpen(false)}
                aria-label="Close menu"
                className="rounded-lg border border-white/[0.10] bg-[#111113] p-2 text-zinc-300 transition hover:border-white/[0.18] hover:text-white"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
          </div>

          {/* Scrollable Navigation Links */}
          <div data-lenis-prevent="" className="flex-1 overflow-y-auto px-4 py-6">
            <div className="mb-2 px-2 text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
              Pages
            </div>
            <div className="space-y-2">
              {NAV_ITEMS.map((item) => {
                const active = activePage === item.key;
                return (
                  <button
                    key={item.key}
                    type="button"
                    onClick={() => go(item.key)}
                    className={`flex w-full items-center justify-between gap-3 rounded-xl border px-4 py-3.5 text-left transition ${
                      active
                        ? 'border-white/[0.14] bg-white/[0.08] text-white'
                        : 'border-white/[0.06] bg-[#111113] text-zinc-200 hover:border-white/[0.12]'
                    }`}
                  >
                    <div>
                      <div className="text-sm font-medium">{item.label}</div>
                      <div className="mt-0.5 text-xs text-zinc-500">{item.desc}</div>
                    </div>
                    <ChevronRight className={`h-4 w-4 shrink-0 ${active ? 'text-white' : 'text-zinc-600'}`} />
                  </button>
                );
              })}
            </div>

            <div className="mt-6 border-t border-white/[0.06] pt-5">
              <div className="mb-2.5 px-2 text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                Open Source
              </div>
              <a
                href={GITHUB_REPO_URL}
                target="_blank"
                rel="noreferrer"
                onClick={() => setMobileNavOpen(false)}
                className="flex w-full items-center justify-between gap-3 rounded-xl border border-white/[0.08] bg-[#111113] px-4 py-3 text-left transition hover:border-white/[0.14]"
              >
                <div className="flex items-center gap-2.5">
                  <Github className="h-4 w-4 shrink-0 text-zinc-300" />
                  <div>
                    <div className="text-sm font-medium text-zinc-100">GitHub Repository</div>
                    <div className="text-xs text-zinc-500">MIT Licensed · Source &amp; Releases</div>
                  </div>
                </div>
                <ArrowUpRight className="h-4 w-4 shrink-0 text-zinc-500" />
              </a>
            </div>

            <div className="mt-6 border-t border-white/[0.06] pt-5">
              <div className="mb-2.5 px-2 text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                Direct Downloads (Windows)
              </div>
              <div className="grid grid-cols-2 gap-2.5">
                <a
                  href="/downloads/msm-win-x64.exe"
                  download="msm.exe"
                  onClick={() => setMobileNavOpen(false)}
                  className="inline-flex items-center justify-center gap-1.5 rounded-xl border border-white/[0.08] bg-[#111113] px-3 py-2.5 text-xs font-medium text-zinc-200"
                >
                  <Download className="h-3.5 w-3.5 text-zinc-400" />
                  msm.exe
                </a>
                <a
                  href="/downloads/msm-tray-win-x64.exe"
                  download="msm-tray.exe"
                  onClick={() => setMobileNavOpen(false)}
                  className="inline-flex items-center justify-center gap-1.5 rounded-xl border border-white/[0.08] bg-[#111113] px-3 py-2.5 text-xs font-medium text-zinc-200"
                >
                  <Download className="h-3.5 w-3.5 text-zinc-400" />
                  msm-tray.exe
                </a>
              </div>
            </div>
          </div>

          {/* Pinned Bottom Action Bar */}
          <div className="space-y-2.5 border-t border-white/[0.06] bg-[#0B0B0D] p-4">
            {isAuthenticated ? (
              <button
                type="button"
                onClick={() => {
                  setMobileNavOpen(false);
                  onEnterDashboard();
                }}
                className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-zinc-100 py-3 text-sm font-medium text-zinc-950 transition hover:bg-white"
              >
                Back to Dashboard
                <ArrowRight className="h-4 w-4" />
              </button>
            ) : (
              <>
                <button
                  type="button"
                  onClick={() => {
                    setMobileNavOpen(false);
                    onOpenAuth();
                  }}
                  className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-zinc-100 py-3 text-sm font-medium text-zinc-950 transition hover:bg-white"
                >
                  Get Started
                  <ArrowRight className="h-4 w-4" />
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setMobileNavOpen(false);
                    onOpenAuth();
                  }}
                  className="inline-flex w-full items-center justify-center rounded-xl border border-white/[0.10] bg-white/[0.03] py-3 text-sm font-medium text-zinc-200 transition hover:bg-white/[0.07]"
                >
                  Sign In
                </button>
              </>
            )}

            <div className="pt-1 text-center text-[11px] text-zinc-600">
              Read-Only Git · © 2026 MyScrumMaster
            </div>
          </div>
        </div>
      )}

      <main
        ref={mainRef}
        className="relative z-10 mx-auto w-full max-w-[1380px] flex-1 px-4 sm:px-6 lg:px-10"
      >
        {children}
      </main>

      <footer className="relative z-10 border-t border-white/[0.06] bg-[#0B0B0D]/90 backdrop-blur-sm">
        <div className="mx-auto max-w-[1380px] px-4 py-10 sm:px-6 lg:px-10">
          <div className="grid gap-8 sm:grid-cols-2 lg:grid-cols-5">
            <div className="space-y-3 lg:col-span-2">
              <button
                type="button"
                onClick={() => go('home')}
                className="flex items-center gap-2.5 text-left"
              >
                <div className="flex h-8 w-8 items-center justify-center rounded-lg border border-white/[0.12] bg-white/[0.04] text-zinc-100">
                  <BrandLogo className="h-4 w-4" />
                </div>
                <div>
                  <span className="text-sm font-semibold tracking-tight text-zinc-100">MyScrumMaster</span>{' '}
                  <ShinyText text="Project Brain" className="text-xs font-medium" />
                </div>
              </button>
              <p className="max-w-xs text-xs leading-relaxed text-zinc-500">
                Pre-push conflict radar, shared project plans, and real-time team awareness for engineering teams using AI coding agents.
              </p>
              <div className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-400">
                <ShieldCheck className="h-3.5 w-3.5 text-emerald-400" />
                Read-Only Git · 0 Lines of Source Code Uploaded
              </div>
            </div>

            <div className="space-y-2.5 text-xs">
              <div className="font-medium text-zinc-200">Platform</div>
              <div className="flex flex-col items-start gap-2 text-zinc-500">
                <button type="button" onClick={() => go('home')} className="transition hover:text-zinc-200">
                  Home
                </button>
                <button type="button" onClick={() => go('download')} className="transition hover:text-zinc-200">
                  Download &amp; Setup
                </button>
                <button
                  type="button"
                  onClick={isAuthenticated ? onEnterDashboard : onOpenAuth}
                  className="transition hover:text-zinc-200"
                >
                  {isAuthenticated ? 'Go to Dashboard' : 'Sign In / Sign Up'}
                </button>
              </div>
            </div>

            <div className="space-y-2.5 text-xs">
              <div className="font-medium text-zinc-200">Resources</div>
              <div className="flex flex-col items-start gap-2 text-zinc-500">
                <button type="button" onClick={() => go('docs')} className="transition hover:text-zinc-200">
                  Documentation
                </button>
                <button type="button" onClick={() => go('help')} className="transition hover:text-zinc-200">
                  Help &amp; FAQ
                </button>
                <a
                  href={GITHUB_REPO_URL}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1 transition hover:text-zinc-200"
                >
                  GitHub (MIT)
                  <ArrowUpRight className="h-3 w-3" />
                </a>
              </div>
            </div>

            <div className="space-y-2.5 text-xs">
              <div className="font-medium text-zinc-200">Downloads</div>
              <div className="flex flex-col items-start gap-2 text-zinc-500">
                <a href="/downloads/msm-win-x64.exe" download="msm.exe" className="transition hover:text-zinc-200">
                  msm.exe (Windows CLI)
                </a>
                <a href="/downloads/msm-tray-win-x64.exe" download="msm-tray.exe" className="transition hover:text-zinc-200">
                  msm-tray.exe (System Tray)
                </a>
                <a href="/install.ps1" target="_blank" rel="noreferrer" className="transition hover:text-zinc-200">
                  install.ps1 (PowerShell)
                </a>
              </div>
            </div>
          </div>

          <div className="mt-8 flex flex-wrap items-center justify-between gap-3 border-t border-white/[0.06] pt-6 text-[11px] text-zinc-500">
            <span>© 2026 MyScrumMaster</span>
            <span>MyScrumMaster — AI Team Project Brain</span>
          </div>
        </div>
      </footer>
    </div>
  );
}
