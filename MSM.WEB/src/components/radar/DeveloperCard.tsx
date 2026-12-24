import { ArrowRight, Clock, FileCode2, GitBranch } from 'lucide-react';
import { getInitials } from '../../lib/format';
import { normalizeActivityStatus, type DeveloperActivitySummaryDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { formatRelativeTime } from './radarShared';

interface DeveloperCardProps {
  dev: DeveloperActivitySummaryDto;
  conflictFiles: Set<string>;
  onOpen: () => void;
}

export function DeveloperCard({ dev, conflictFiles, onOpen }: DeveloperCardProps) {
  const status = normalizeActivityStatus(dev.status);
  const dotClass =
    status === 'Active'
      ? 'bg-emerald-400'
      : status === 'Idle'
        ? 'bg-amber-400'
        : 'bg-zinc-600';

  const displayName = dev.developerName || dev.developerEmail;
  const initials = getInitials(displayName);
  const hasConflict =
    dev.modifiedFiles.some((f) => conflictFiles.has(f.relativePath.toLowerCase())) ||
    dev.plannedFiles.some((f) => conflictFiles.has(f.toLowerCase()));

  return (
    <SpotlightCard
      data-gsap="radar-card"
      onClick={onOpen}
      className={`cursor-pointer p-5 ${hasConflict ? 'border-red-500/30' : ''}`}
    >
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 items-center gap-3">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-xs font-semibold text-zinc-200">
            {initials}
          </div>
          <div className="min-w-0">
            <div className="truncate text-sm font-medium text-zinc-100">{displayName}</div>
            <div className="truncate text-xs text-zinc-500">{dev.developerEmail}</div>
          </div>
        </div>
        <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 text-[11px] font-medium text-zinc-300">
          <span className={`h-1.5 w-1.5 rounded-full ${dotClass}`} />
          {status}
        </span>
      </div>

      <div className="mt-4 flex flex-wrap items-center gap-3 text-xs text-zinc-500">
        <span className="inline-flex items-center gap-1 rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-zinc-300">
          <GitBranch className="h-3 w-3 text-zinc-500" />
          {dev.activeBranch}
        </span>
        <span className="inline-flex items-center gap-1">
          <Clock className="h-3 w-3" />
          {formatRelativeTime(dev.lastHeartbeatUtc)}
        </span>
        <span className="text-zinc-600">{dev.repositoryName}</span>
      </div>

      {dev.agents?.map((agent) => (
        <div
          key={agent.id}
          className="mt-3 rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-xs break-words text-zinc-300"
        >
          <span className="font-medium text-zinc-100">{agent.name}:</span> {agent.tasks.join(', ')}
        </div>
      ))}

      {dev.claimedTaskSummary && !dev.agents?.length && (
        <div className="mt-3 rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-xs text-zinc-300">
          <span className="font-medium text-zinc-100">Active Task:</span>{' '}
          {dev.claimedTaskSummary}
        </div>
      )}

      <div className="mt-4">
        <div className="mb-1.5 flex items-center justify-between text-xs text-zinc-500">
          <span className="inline-flex items-center gap-1.5">
            <FileCode2 className="h-3.5 w-3.5" />
            Files ({dev.modifiedFiles.length + dev.plannedFiles.length})
          </span>
          <span className="inline-flex items-center gap-1 text-[11px] text-zinc-400">
            Details <ArrowRight className="h-3 w-3" />
          </span>
        </div>
        {dev.modifiedFiles.length === 0 && dev.plannedFiles.length === 0 ? (
          <span className="text-xs text-zinc-600">Clean working tree</span>
        ) : (
          <div className="flex flex-wrap gap-1.5">
            {dev.modifiedFiles.map((f) => {
              const isConflict = conflictFiles.has(f.relativePath.toLowerCase());
              return (
                <span
                  key={`mod:${f.relativePath}`}
                  className={`rounded-md border px-2 py-0.5 font-mono text-[11px] ${
                    isConflict
                      ? 'border-red-500/25 bg-red-500/[0.08] text-red-400'
                      : 'border-white/[0.07] bg-[#09090B] text-zinc-300'
                  }`}
                >
                  {f.relativePath}
                </span>
              );
            })}
            {dev.plannedFiles.map((f) => (
              <span
                key={`plan:${f}`}
                className="rounded-md border border-dashed border-white/[0.12] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-400"
              >
                plan: {f}
              </span>
            ))}
          </div>
        )}
      </div>
    </SpotlightCard>
  );
}
