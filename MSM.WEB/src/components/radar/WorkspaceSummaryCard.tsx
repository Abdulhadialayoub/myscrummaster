import { ArrowRight, FolderKanban, ShieldAlert } from 'lucide-react';
import type { HubState } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import type { RadarNavigate } from './radarShared';

interface WorkspaceSummaryCardProps {
  projectName?: string;
  memberCount: number;
  repositoryName: string;
  hubState: HubState;
  onNavigateTab: RadarNavigate;
}

export function WorkspaceSummaryCard({
  projectName,
  memberCount,
  repositoryName,
  hubState,
  onNavigateTab,
}: WorkspaceSummaryCardProps) {
  return (
    <SpotlightCard className="p-5">
      <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
        <FolderKanban className="h-4 w-4 text-zinc-400" />
        Workspace Summary
      </div>

      <div className="mt-4 grid grid-cols-2 gap-2.5 text-xs">
        <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
          <div className="text-[11px] text-zinc-500">Project</div>
          <div className="mt-0.5 truncate font-medium text-zinc-100">
            {projectName || 'No project selected'}
          </div>
        </div>
        <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
          <div className="text-[11px] text-zinc-500">Team Members</div>
          <div className="mt-0.5 tabular-nums font-medium text-zinc-100">
            {`${memberCount} ${memberCount === 1 ? 'member' : 'members'}`}
          </div>
        </div>
        <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
          <div className="text-[11px] text-zinc-500">Repository</div>
          <div className="mt-0.5 truncate font-mono text-[11px] text-zinc-200">
            {repositoryName || '—'}
          </div>
        </div>
        <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
          <div className="text-[11px] text-zinc-500">Live Channel</div>
          <div className="mt-0.5 flex items-center gap-1.5 font-medium text-zinc-200">
            <span
              className={`h-1.5 w-1.5 rounded-full ${
                !repositoryName.trim()
                  ? 'bg-zinc-600'
                  : hubState === 'connected'
                    ? 'bg-emerald-400'
                    : hubState === 'reconnecting' || hubState === 'connecting'
                      ? 'bg-amber-400'
                      : 'bg-zinc-600'
              }`}
            />
            {!repositoryName.trim()
              ? 'Waiting for project'
              : hubState === 'connected'
                ? 'SignalR Connected'
                : hubState === 'connecting'
                  ? 'Connecting'
                  : hubState === 'reconnecting'
                    ? 'Reconnecting'
                    : 'Offline'}
          </div>
        </div>
      </div>

      <div className="mt-4 space-y-2 text-xs">
        <button
          type="button"
          onClick={() => onNavigateTab('overlap')}
          className="flex w-full items-center justify-between rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-zinc-300 transition hover:border-white/[0.14] hover:text-white"
        >
          <span className="inline-flex items-center gap-2">
            <ShieldAlert className="h-3.5 w-3.5 text-zinc-400" />
            Overlap &amp; Task Check
          </span>
          <ArrowRight className="h-3.5 w-3.5 text-zinc-500" />
        </button>
        <button
          type="button"
          onClick={() => onNavigateTab('projects')}
          className="flex w-full items-center justify-between rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-zinc-300 transition hover:border-white/[0.14] hover:text-white"
        >
          <span className="inline-flex items-center gap-2">
            <FolderKanban className="h-3.5 w-3.5 text-zinc-400" />
            Project Team &amp; Invite Code
          </span>
          <ArrowRight className="h-3.5 w-3.5 text-zinc-500" />
        </button>
      </div>
    </SpotlightCard>
  );
}
