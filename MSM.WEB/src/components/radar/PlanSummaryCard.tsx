import { ArrowRight, GitBranch, ListTodo } from 'lucide-react';
import { normalizePlanStatus, type PlanItemDto } from '../../lib/types';
import { PLAN_COLUMNS } from '../plan/planShared';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { countByPlanStatus, type RadarNavigate } from './radarShared';

interface PlanSummaryCardProps {
  projectName?: string;
  planItems: PlanItemDto[];
  onNavigateTab: RadarNavigate;
}

/** Running work first, finished work last. */
const STATUS_ORDER = ['InProgress', 'InReview', 'Todo', 'Done'];

export function PlanSummaryCard({ projectName, planItems, onNavigateTab }: PlanSummaryCardProps) {
  const plan = countByPlanStatus(planItems);
  const totalPlan = planItems.length;
  const rank = (item: PlanItemDto) => STATUS_ORDER.indexOf(normalizePlanStatus(item.status));
  const highlightedTasks = [...planItems].sort((a, b) => rank(a) - rank(b)).slice(0, 4);

  return (
    <SpotlightCard className="p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
          <ListTodo className="h-4 w-4 text-zinc-400" />
          Project Plan Summary
          {projectName && <span className="text-xs font-normal text-zinc-500">· {projectName}</span>}
        </div>
        <button
          type="button"
          onClick={() => onNavigateTab('plan')}
          className="inline-flex items-center gap-1 text-xs font-medium text-zinc-300 transition hover:text-white"
        >
          Open Kanban Board
          <ArrowRight className="h-3.5 w-3.5" />
        </button>
      </div>

      {/* Segmented Progress Bar + Status Pills */}
      <div className="mt-4">
        <div className="flex h-2 w-full overflow-hidden rounded-full bg-white/[0.06]">
          {totalPlan > 0 && (
            <>
              <div
                className="h-full bg-emerald-400 transition-all"
                style={{ width: `${(plan.Done / totalPlan) * 100}%` }}
              />
              <div
                className="h-full bg-zinc-200 transition-all"
                style={{ width: `${(plan.InReview / totalPlan) * 100}%` }}
              />
              <div
                className="h-full bg-amber-400 transition-all"
                style={{ width: `${(plan.InProgress / totalPlan) * 100}%` }}
              />
              <div
                className="h-full bg-zinc-600 transition-all"
                style={{ width: `${(plan.Todo / totalPlan) * 100}%` }}
              />
            </>
          )}
        </div>

        <div className="mt-3 flex flex-wrap items-center gap-2 text-[11px]">
          <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
            <span className="h-1.5 w-1.5 rounded-full bg-zinc-500" />
            To Do <strong className="tabular-nums text-zinc-100">{plan.Todo}</strong>
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
            <span className="h-1.5 w-1.5 rounded-full bg-amber-400" />
            In Progress <strong className="tabular-nums text-zinc-100">{plan.InProgress}</strong>
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
            <span className="h-1.5 w-1.5 rounded-full bg-zinc-200" />
            In Review <strong className="tabular-nums text-zinc-100">{plan.InReview}</strong>
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
            <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
            Done <strong className="tabular-nums text-zinc-100">{plan.Done}</strong>
          </span>
        </div>
      </div>

      {/* Highlighted Tasks */}
      {highlightedTasks.length === 0 ? (
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-lg border border-dashed border-white/[0.08] bg-[#09090B] p-4 text-xs">
          <span className="text-zinc-500">No tasks added to the project plan yet.</span>
          <button
            type="button"
            onClick={() => onNavigateTab('plan')}
            className="rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1.5 font-medium text-zinc-200 transition hover:bg-white/[0.08]"
          >
            Add First Task
          </button>
        </div>
      ) : (
        <div className="mt-4 divide-y divide-white/[0.06] overflow-hidden rounded-xl border border-white/[0.07] bg-[#09090B]">
          {highlightedTasks.map((task) => {
            const column = PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(task.status));
            return (
              <button
                key={task.id}
                type="button"
                onClick={() => onNavigateTab('plan')}
                className="flex w-full items-center justify-between gap-3 px-4 py-2.5 text-left text-xs transition hover:bg-white/[0.03]"
              >
                <div className="flex min-w-0 items-center gap-2.5">
                  <span className={`h-2 w-2 shrink-0 rounded-full ${column?.dotClass}`} />
                  <span className="truncate font-medium text-zinc-100">{task.title}</span>
                  {task.linkedBranch && (
                    <span className="hidden shrink-0 items-center gap-1 rounded border border-white/[0.08] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400 sm:inline-flex">
                      <GitBranch className="h-2.5 w-2.5" />
                      {task.linkedBranch}
                    </span>
                  )}
                </div>
                <div className="flex shrink-0 items-center gap-2 text-[11px] text-zinc-500">
                  {task.assigneeName || task.assigneeEmail ? (
                    <span className="hidden max-w-[120px] truncate md:inline">
                      {task.assigneeName || task.assigneeEmail}
                    </span>
                  ) : null}
                  <span className="rounded border border-white/[0.07] bg-[#111113] px-1.5 py-0.5 text-[10px] text-zinc-400">
                    {task.priority}
                  </span>
                </div>
              </button>
            );
          })}
        </div>
      )}
    </SpotlightCard>
  );
}
