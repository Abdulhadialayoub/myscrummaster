import { FolderKanban, KeyRound, Terminal } from 'lucide-react';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import type { RadarNavigate } from './radarShared';

export function RadarSkeleton() {
  return (
    <div className="grid gap-4 md:grid-cols-2" aria-busy="true" aria-label="Loading team activity">
      {[0, 1].map((i) => (
        <div
          key={i}
          className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5"
        >
          <div className="flex items-start justify-between gap-3">
            <div className="flex items-center gap-3">
              <div className="h-9 w-9 rounded-full bg-white/[0.07]" />
              <div className="space-y-1.5">
                <div className="h-3.5 w-28 rounded bg-white/[0.08]" />
                <div className="h-2.5 w-36 rounded bg-white/[0.05]" />
              </div>
            </div>
            <div className="h-5 w-16 rounded-full bg-white/[0.06]" />
          </div>
          <div className="mt-4 h-7 rounded-lg bg-white/[0.05]" />
          <div className="mt-3 space-y-2">
            <div className="h-6 rounded bg-white/[0.04]" />
            <div className="h-6 rounded bg-white/[0.04]" />
          </div>
        </div>
      ))}
    </div>
  );
}

export function NoProjectCard({ onNavigateTab }: { onNavigateTab: RadarNavigate }) {
  return (
    <SpotlightCard className="p-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-3">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-400">
            <FolderKanban className="h-4 w-4" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-medium text-zinc-100">
              No workspace yet
            </div>
            <p className="mt-0.5 text-[11px] text-zinc-500">
              Create a new project or join an existing one using a teammate&apos;s invite code to get started.
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => onNavigateTab('projects')}
            className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
          >
            <FolderKanban className="h-3.5 w-3.5" />
            Create / Join Project
          </button>
          <button
            type="button"
            onClick={() => onNavigateTab('downloads')}
            className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
          >
            <KeyRound className="h-3.5 w-3.5 text-zinc-400" />
            Set Up CLI &amp; MCP
          </button>
        </div>
      </div>
    </SpotlightCard>
  );
}

export function NoActivityCard({ onNavigateTab }: { onNavigateTab: RadarNavigate }) {
  return (
    <SpotlightCard className="p-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-3">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-400">
            <Terminal className="h-4 w-4" />
          </div>
          <div className="min-w-0">
            <div className="text-xs font-medium text-zinc-100">
              Waiting for live radar signal
            </div>
            <p className="mt-0.5 truncate text-[11px] text-zinc-500">
              Run{' '}
              <code className="font-mono text-zinc-300">msm watch --repo .</code> locally to
              share your live coding activity.
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => onNavigateTab('downloads')}
            className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
          >
            <KeyRound className="h-3.5 w-3.5 text-zinc-400" />
            Set Up CLI &amp; MCP
          </button>
        </div>
      </div>
    </SpotlightCard>
  );
}
