import { Menu, RefreshCw } from 'lucide-react';
import type { HubState } from '../../lib/types';
import { SoundToggleButton } from '../SoundToggleButton';
import { ThemeToggleButton } from '../ThemeToggleButton';

interface DashboardHeaderProps {
  title: string;
  subtitle: string;
  /** False for the Super Admin, who has no project to show or refresh. */
  showProject: boolean;
  repositoryName: string;
  hubState: HubState;
  loading: boolean;
  onOpenMenu: () => void;
  onRefresh: () => void;
}

export function DashboardHeader({
  title,
  subtitle,
  showProject,
  repositoryName,
  hubState,
  loading,
  onOpenMenu,
  onRefresh,
}: DashboardHeaderProps) {
  return (
    <header className="sticky top-0 z-20 border-b border-white/[0.06] bg-[#09090B]/80 backdrop-blur-md">
      <div className="flex w-full items-center justify-between gap-4 px-5 py-3.5 sm:px-8">
        <div className="flex min-w-0 items-center gap-3">
          <button
            type="button"
            onClick={onOpenMenu}
            aria-label="Open menu"
            className="rounded-lg border border-white/[0.08] bg-[#111113] p-2 text-zinc-300 hover:text-white lg:hidden"
          >
            <Menu className="h-4 w-4" />
          </button>
          <div className="min-w-0">
            <h1 className="truncate text-sm font-semibold tracking-tight text-zinc-100 sm:text-base">
              {title}
            </h1>
            <p className="hidden truncate text-xs text-zinc-500 sm:block">{subtitle}</p>
          </div>
        </div>

        <div className="flex items-center gap-2">
          {showProject && (
            <>
              <span
                title={!repositoryName.trim() ? 'No active project selected' : `SignalR: ${hubState}`}
                className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.08] bg-[#111113] px-2 py-1 text-[11px] text-zinc-300"
              >
                <span className="relative flex h-1.5 w-1.5 shrink-0">
                  {hubState === 'connected' && (
                    <span className="msm-pulse-ring absolute inline-flex h-full w-full rounded-full bg-emerald-400" />
                  )}
                  <span
                    className={`relative inline-flex h-1.5 w-1.5 rounded-full ${
                      hubState === 'connected'
                        ? 'bg-emerald-400'
                        : hubState === 'reconnecting' || hubState === 'connecting'
                          ? 'bg-amber-400'
                          : 'bg-zinc-600'
                    }`}
                  />
                </span>
                <span className="hidden sm:inline">
                  {!repositoryName.trim()
                    ? 'No project'
                    : hubState === 'connected'
                      ? 'Live'
                      : hubState === 'connecting'
                        ? 'Connecting'
                        : hubState === 'reconnecting'
                          ? 'Reconnecting'
                          : 'Offline'}
                </span>
              </span>
              {repositoryName.trim() && (
                <span className="hidden rounded-md border border-white/[0.08] bg-[#111113] px-2.5 py-1 font-mono text-xs text-zinc-300 md:inline-block">
                  {repositoryName}
                </span>
              )}
              <button
                type="button"
                onClick={onRefresh}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />
                <span className="hidden sm:inline">Refresh</span>
              </button>
            </>
          )}
          <SoundToggleButton />
          <ThemeToggleButton />
        </div>
      </div>
    </header>
  );
}
