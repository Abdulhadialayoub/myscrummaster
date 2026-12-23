import { ArrowRight, GitCommitHorizontal, GitPullRequest } from 'lucide-react';
import type { ContextItemDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { formatRelativeTime, type RadarNavigate } from './radarShared';

interface RecentActivityCardProps {
  events: ContextItemDto[];
  onNavigateTab: RadarNavigate;
}

export function RecentActivityCard({ events, onNavigateTab }: RecentActivityCardProps) {
  const recentEvents = events.slice(0, 5);

  return (
    <SpotlightCard className="p-5">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
          <GitPullRequest className="h-4 w-4 text-zinc-400" />
          Recent Activity
        </div>
        <button
          type="button"
          onClick={() => onNavigateTab('devops')}
          className="inline-flex items-center gap-1 text-xs font-medium text-zinc-400 transition hover:text-zinc-100"
        >
          View all <ArrowRight className="h-3 w-3" />
        </button>
      </div>

      {recentEvents.length === 0 ? (
        <div className="mt-4 rounded-lg border border-dashed border-white/[0.08] bg-[#09090B] p-4 text-xs">
          <div className="text-zinc-400">No Azure DevOps commits or PRs recorded yet.</div>
          <button
            type="button"
            onClick={() => onNavigateTab('devops')}
            className="mt-2.5 inline-flex items-center gap-1.5 rounded-md border border-white/[0.10] bg-white/[0.04] px-2.5 py-1 text-[11px] font-medium text-zinc-200 transition hover:bg-white/[0.08]"
          >
            Connect DevOps
          </button>
        </div>
      ) : (
        <div className="mt-4 space-y-2.5">
          {recentEvents.map((ev, idx) => (
            <div
              key={`${ev.sourceType}-${ev.occurredAtUtc}-${idx}`}
              className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3 text-xs"
            >
              <div className="flex items-center justify-between gap-2 text-[10px] text-zinc-500">
                <span className="inline-flex items-center gap-1 font-medium text-zinc-300">
                  <GitCommitHorizontal className="h-3 w-3 text-zinc-500" />
                  {ev.sourceType}
                </span>
                <span className="tabular-nums">{formatRelativeTime(ev.occurredAtUtc)}</span>
              </div>
              <div className="mt-1 truncate font-medium text-zinc-100">{ev.title}</div>
              {(ev.authorEmail || ev.branch) && (
                <div className="mt-1 flex items-center gap-2 truncate font-mono text-[10px] text-zinc-500">
                  {ev.branch && <span>{ev.branch}</span>}
                  {ev.authorEmail && <span className="truncate">{ev.authorEmail}</span>}
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </SpotlightCard>
  );
}
