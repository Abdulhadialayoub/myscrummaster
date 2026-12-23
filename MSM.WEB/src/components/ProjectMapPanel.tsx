import { useMemo, useState } from 'react';
import { ChevronDown, FileCode2, GitBranch, Layers, Map as MapIcon, Users } from 'lucide-react';
import { buildProjectMap, countDone, findWorkers, NO_SECTION } from '../lib/projectMap';
import { normalizePlanStatus, type DeveloperActivitySummaryDto, type PlanItemDto } from '../lib/types';
import { PLAN_COLUMNS } from './ProjectPlanPanel';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectMapPanelProps {
  projectId: string | null;
  projectName?: string;
  items: PlanItemDto[];
  developers: DeveloperActivitySummaryDto[];
  loading?: boolean;
  onOpenPlan: () => void;
}

function displayName(dev: DeveloperActivitySummaryDto): string {
  return dev.developerName || dev.developerEmail;
}

function Progress({ done, total, label }: { done: number; total: number; label: string }) {
  const percent = total === 0 ? 0 : Math.round((done / total) * 100);
  return (
    <div className="mt-2">
      <div
        role="progressbar"
        aria-label={label}
        aria-valuenow={percent}
        aria-valuemin={0}
        aria-valuemax={100}
        className="h-1 overflow-hidden rounded-full bg-white/[0.08]"
      >
        <div className="h-full rounded-full bg-emerald-400" style={{ width: `${percent}%` }} />
      </div>
      <div className="mt-1.5 text-[11px] tabular-nums text-zinc-400">
        {done} of {total} done · {percent}%
      </div>
    </div>
  );
}

// Each branch draws its own piece of the vertical line, so the line ends exactly at the last branch.
const BRANCH_CLASS =
  'relative pb-4 pl-5 last:pb-0 before:absolute before:left-0 before:top-0 before:h-full before:w-px before:bg-zinc-500/40 last:before:h-6 after:absolute after:left-0 after:top-6 after:h-px after:w-5 after:bg-zinc-500/40';

export function ProjectMapPanel({
  projectId,
  projectName,
  items,
  developers,
  loading = false,
  onOpenPlan,
}: ProjectMapPanelProps) {
  const [sectionChoice, setSectionChoice] = useState<string | null>(null);
  // Only what the user toggled; finished milestones start collapsed.
  const [toggled, setToggled] = useState<Record<string, boolean>>({});
  const [selectedId, setSelectedId] = useState<string | null>(null);

  const sections = useMemo(
    () =>
      [...new Set(items.map((i) => i.section || NO_SECTION))].sort((a, b) =>
        a.localeCompare(b, undefined, { numeric: true })
      ),
    [items]
  );
  // Falls back to the whole project when the chosen section does not exist, e.g. after switching projects.
  const section = sectionChoice && sections.includes(sectionChoice) ? sectionChoice : null;
  const visible = useMemo(
    () => (section ? items.filter((i) => (i.section || NO_SECTION) === section) : items),
    [items, section]
  );
  const milestones = useMemo(() => buildProjectMap(visible), [visible]);
  const workers = useMemo(
    () => new Map(items.map((item) => [item.id, findWorkers(item, developers)])),
    [items, developers]
  );

  const selected = items.find((i) => i.id === selectedId) ?? null;
  const selectedWorkers = selected ? (workers.get(selected.id) ?? []) : [];
  const workingNow = new Set(visible.flatMap((i) => (workers.get(i.id) ?? []).map((d) => d.developerEmail))).size;

  if (!projectId) {
    return (
      <SpotlightCard className="p-8 text-center">
        <MapIcon className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
        <div className="text-sm font-medium text-zinc-200">Select a project first to view its map</div>
        <p className="mt-1 text-xs text-zinc-500">
          You can create a project under <span className="text-zinc-300">Projects &amp; Team</span> in the sidebar.
        </p>
      </SpotlightCard>
    );
  }

  if (loading && items.length === 0) {
    return (
      <div className="space-y-4" aria-busy="true" aria-label="Loading project map">
        <div className="h-28 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113]" />
        {[0, 1].map((i) => (
          <div key={i} className="ml-5 h-40 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113]" />
        ))}
      </div>
    );
  }

  if (items.length === 0) {
    return (
      <SpotlightCard className="p-8 text-center">
        <MapIcon className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
        <div className="text-sm font-medium text-zinc-200">The map is drawn from your project plan</div>
        <p className="mx-auto mt-1 max-w-md text-xs text-zinc-500">
          Import a plan.md with milestones and sections, or ask your AI agent to call{' '}
          <code className="font-mono text-zinc-300">msm_sync_plan</code>.
        </p>
        <button
          type="button"
          onClick={onOpenPlan}
          className="mt-4 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
        >
          Open Project Plan
        </button>
      </SpotlightCard>
    );
  }

  return (
    <div>
      <SpotlightCard className="p-5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="min-w-0 flex-1 basis-64">
            <h2 className="text-sm font-semibold break-words text-zinc-100">{projectName || 'Project'}</h2>
            <Progress done={countDone(visible)} total={visible.length} label="Project progress" />
          </div>
          <div className="flex items-center gap-2 text-xs text-zinc-400">
            <Users className="h-3.5 w-3.5" />
            {workingNow === 0 ? 'No one on these tasks right now' : `${workingNow} working on these tasks now`}
          </div>
        </div>

        <div role="group" aria-label="Show section" className="mt-4 flex flex-wrap gap-2">
          {[null, ...sections].map((name) => (
            <button
              key={name === null ? 'all' : `section-${name}`}
              type="button"
              aria-pressed={section === name}
              onClick={() => setSectionChoice(name)}
              className={`max-w-full truncate rounded-lg border px-3 py-1.5 text-xs font-medium transition ${
                section === name
                  ? 'border-white/25 bg-white/[0.09] text-white'
                  : 'border-white/[0.08] bg-[#09090B] text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200'
              }`}
            >
              {name ?? 'Whole project'}
            </button>
          ))}
        </div>

        <div className="mt-4 flex flex-wrap gap-x-4 gap-y-1 text-[11px] text-zinc-400">
          {PLAN_COLUMNS.map((col) => (
            <span key={col.key} className="inline-flex items-center gap-1.5">
              <span className={`h-1.5 w-1.5 rounded-full ${col.dotClass}`} />
              {col.label}
            </span>
          ))}
        </div>
      </SpotlightCard>

      <ul className="ml-3 pt-4 sm:ml-6">
        {milestones.map((milestone, index) => {
          const open = toggled[milestone.name] ?? milestone.done < milestone.total;
          const panelId = `map-milestone-${index}`;
          return (
            <li key={milestone.name} className={BRANCH_CLASS}>
              <div className="rounded-xl border border-white/[0.08] bg-[#111113]">
                <button
                  type="button"
                  aria-expanded={open}
                  aria-controls={panelId}
                  onClick={() => setToggled((prev) => ({ ...prev, [milestone.name]: !open }))}
                  className="flex w-full items-start gap-3 rounded-xl p-4 text-left transition hover:bg-white/[0.03]"
                >
                  <div className="min-w-0 flex-1">
                    <div className="text-sm font-semibold break-words text-zinc-100">{milestone.name}</div>
                    <Progress done={milestone.done} total={milestone.total} label={`${milestone.name} progress`} />
                  </div>
                  <ChevronDown
                    className={`h-4 w-4 shrink-0 text-zinc-400 transition-transform ${open ? 'rotate-180' : ''}`}
                  />
                </button>

                {open && (
                  <ul id={panelId} className="mr-4 mb-4 ml-5 pt-1">
                    {milestone.sections.map((group) => (
                      <li key={group.name} className={BRANCH_CLASS}>
                        <div className="grid gap-3 pt-3 lg:grid-cols-[11rem_minmax(0,1fr)]">
                          <div className="flex min-w-0 items-start gap-2 pl-2 text-xs">
                            <Layers className="mt-0.5 h-3.5 w-3.5 shrink-0 text-zinc-500" />
                            <div className="min-w-0">
                              <div className="font-medium break-words text-zinc-200">{group.name}</div>
                              <div className="mt-0.5 text-[11px] tabular-nums text-zinc-400">
                                {group.done} of {group.items.length} done
                              </div>
                            </div>
                          </div>
                          <ul className="grid min-w-0 gap-2 sm:grid-cols-2 2xl:grid-cols-3">
                            {group.items.map((item) => (
                              <li key={item.id} className="min-w-0">
                                <TaskNode
                                  item={item}
                                  workers={workers.get(item.id) ?? []}
                                  onSelect={() => setSelectedId(item.id)}
                                />
                              </li>
                            ))}
                          </ul>
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </li>
          );
        })}
      </ul>

      <SlideOverDrawer
        open={selected !== null}
        title={selected?.title ?? ''}
        subtitle={selected ? [selected.milestone, selected.section].filter(Boolean).join(' / ') || undefined : undefined}
        onClose={() => setSelectedId(null)}
      >
        {selected && (
          <div className="space-y-4 text-xs">
            <dl className="space-y-2 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <Detail
                term="Status"
                value={PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(selected.status))?.label}
              />
              <Detail term="Priority" value={selected.priority} />
              <Detail term="Assignee" value={selected.assigneeName || selected.assigneeEmail || 'Unassigned'} />
              <Detail term="Working now" value={selectedWorkers.map(displayName).join(', ') || 'No one'} />
              <Detail term="Branch" value={selected.linkedBranch} mono />
              <Detail term="Files" value={selected.targetFiles.join(', ')} mono />
            </dl>
            {selected.description && <TextBlock title="Description" text={selected.description} />}
            {selected.acceptanceCriteria && (
              <TextBlock title="Acceptance Criteria" text={selected.acceptanceCriteria} />
            )}
            <button
              type="button"
              onClick={onOpenPlan}
              className="w-full rounded-lg bg-zinc-100 px-4 py-2 font-medium text-zinc-950 transition hover:bg-white"
            >
              Edit in Project Plan
            </button>
          </div>
        )}
      </SlideOverDrawer>
    </div>
  );
}

function TaskNode({
  item,
  workers,
  onSelect,
}: {
  item: PlanItemDto;
  workers: DeveloperActivitySummaryDto[];
  onSelect: () => void;
}) {
  const column = PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(item.status));
  const crowded = workers.length > 1;
  return (
    <button
      type="button"
      onClick={onSelect}
      className={`flex h-full w-full flex-col rounded-lg border bg-[#09090B] p-3 text-left text-xs transition ${
        crowded ? 'border-red-500/40' : 'border-white/[0.08] hover:border-white/[0.15]'
      }`}
    >
      <span className="flex items-start gap-2">
        <span className={`mt-1 h-2 w-2 shrink-0 rounded-full ${column?.dotClass ?? 'bg-zinc-500'}`} />
        <span className="sr-only">{column?.label}:</span>
        <span className="min-w-0 font-medium break-words text-zinc-200">{item.title}</span>
      </span>
      {(workers.length > 0 || item.assigneeName || item.assigneeEmail) && (
        <span className={`mt-2 block pl-4 text-[11px] break-words ${crowded ? 'text-red-400' : 'text-zinc-400'}`}>
          {workers.length > 0
            ? `${crowded ? 'Possible conflict' : 'Working now'}: ${workers.map(displayName).join(', ')}`
            : item.assigneeName || item.assigneeEmail}
        </span>
      )}
      {(item.linkedBranch || item.targetFiles.length > 0) && (
        <span className="mt-1.5 flex min-w-0 flex-wrap gap-x-3 gap-y-1 pl-4 text-[11px] text-zinc-500">
          {item.linkedBranch && (
            <span className="inline-flex min-w-0 items-center gap-1 font-mono">
              <GitBranch className="h-3 w-3 shrink-0" />
              <span className="truncate">{item.linkedBranch}</span>
            </span>
          )}
          {item.targetFiles.length > 0 && (
            <span className="inline-flex items-center gap-1">
              <FileCode2 className="h-3 w-3" />
              {item.targetFiles.length} {item.targetFiles.length === 1 ? 'file' : 'files'}
            </span>
          )}
        </span>
      )}
    </button>
  );
}

function Detail({ term, value, mono = false }: { term: string; value?: string | null; mono?: boolean }) {
  if (!value) return null;
  return (
    <div className="flex gap-3">
      <dt className="w-24 shrink-0 text-zinc-500">{term}</dt>
      <dd className={`min-w-0 break-words text-zinc-200 ${mono ? 'font-mono' : ''}`}>{value}</dd>
    </div>
  );
}

function TextBlock({ title, text }: { title: string; text: string }) {
  return (
    <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
      <div className="font-medium text-zinc-100">{title}</div>
      <p className="mt-1.5 leading-relaxed whitespace-pre-wrap text-zinc-400">{text}</p>
    </div>
  );
}
