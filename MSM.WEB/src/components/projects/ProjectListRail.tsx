import { FolderKanban, Plus, Ticket } from 'lucide-react';
import type { ProjectSummaryDto } from '../../lib/types';

interface ProjectListRailProps {
  projects: ProjectSummaryDto[];
  loading: boolean;
  selectedProjectId: string | null;
  onSelectProject: (project: ProjectSummaryDto) => void;
  onCreate: () => void;
  onJoin: () => void;
}

export function ProjectListRail({
  projects,
  loading,
  selectedProjectId,
  onSelectProject,
  onCreate,
  onJoin,
}: ProjectListRailProps) {
  return (
    <aside className="min-w-0 lg:col-span-4 xl:col-span-3">
      <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
        <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] px-4 py-3">
          <div className="flex items-center gap-2 text-xs font-medium text-zinc-200">
            <FolderKanban className="h-3.5 w-3.5 text-zinc-400" />
            <span>Workspaces ({projects.length})</span>
          </div>
          <button
            type="button"
            onClick={onCreate}
            className="inline-flex items-center gap-1 rounded-md bg-zinc-100 px-2.5 py-1 text-[11px] font-medium text-zinc-950 transition hover:bg-white"
          >
            <Plus className="h-3 w-3" />
            New
          </button>
        </div>

        {loading && projects.length === 0 ? (
          <div className="space-y-2 p-2.5" aria-busy="true" aria-label="Loading projects">
            {[0, 1, 2].map((i) => (
              <div key={i} className="animate-pulse rounded-lg border border-white/[0.05] bg-[#09090B] p-3">
                <div className="h-3.5 w-28 rounded bg-white/[0.08]" />
                <div className="mt-2 h-2.5 w-20 rounded bg-white/[0.05]" />
              </div>
            ))}
          </div>
        ) : projects.length === 0 ? (
          <div className="p-5 text-center text-xs text-zinc-500">
            No workspaces yet.
          </div>
        ) : (
          <div className="divide-y divide-white/[0.05] p-1.5">
            {projects.map((p) => {
              const selected = p.id === selectedProjectId;
              return (
                <button
                  key={p.id}
                  type="button"
                  onClick={() => onSelectProject(p)}
                  className={`group relative flex w-full flex-col rounded-lg px-3 py-2.5 text-left transition ${
                    selected
                      ? 'bg-white/[0.08] text-white'
                      : 'text-zinc-300 hover:bg-white/[0.04] hover:text-white'
                  }`}
                >
                  {selected && (
                    <span
                      aria-hidden="true"
                      className="absolute top-2 bottom-2 left-0.5 w-0.5 rounded-full bg-zinc-100"
                    />
                  )}
                  <div className="flex items-center justify-between gap-2">
                    <span className="truncate text-xs font-medium">{p.name}</span>
                    <span className="shrink-0 rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 text-[10px] font-medium text-zinc-300">
                      {p.currentUserRole}
                    </span>
                  </div>
                  <div className="mt-1.5 flex items-center justify-between gap-2 text-[11px] text-zinc-500">
                    <span className="truncate font-mono text-zinc-400">{p.repositoryName}</span>
                    <span className="shrink-0 tabular-nums">
                      {p.memberCount} {p.memberCount === 1 ? 'member' : 'members'}
                    </span>
                  </div>
                </button>
              );
            })}
          </div>
        )}

        <div className="border-t border-white/[0.06] p-2.5">
          <button
            type="button"
            onClick={onJoin}
            className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
          >
            <Ticket className="h-3.5 w-3.5 text-zinc-400" />
            Join with Invite Code
          </button>
        </div>
      </div>
    </aside>
  );
}
