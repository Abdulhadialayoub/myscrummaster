import { CheckCircle2, Plus, RotateCcw } from 'lucide-react';
import { getInitials } from '../../lib/format';
import { CustomSelect } from '../reactbits/CustomSelect';
import {
  isSamePlanAsInitial,
  MAX_DEMO_TASKS,
  PRIORITY_BADGE_CLASS,
  STATUS_DOT_CLASS,
  STATUS_SEQUENCE,
} from './demoData';
import type { DemoPlan } from './useDemoPlan';

export function DemoPlanView({ plan }: { plan: DemoPlan }) {
  const {
    planTasks,
    planNotice,
    lastAddedTaskId,
    newTaskTitle,
    setNewTaskTitle,
    newTaskOwner,
    setNewTaskOwner,
    todoListRef,
    cycleTaskStatus,
    addTask,
    resetPlan,
  } = plan;

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="text-xs text-zinc-400">
          Click any card to advance its stage or add a sample task. Columns scroll
          independently.
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <span
            role="status"
            aria-live="polite"
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] ${
              planNotice
                ? 'border-emerald-500/25 bg-emerald-500/[0.08] text-emerald-400'
                : 'sr-only'
            }`}
          >
            {planNotice && (
              <>
                <CheckCircle2 className="h-3 w-3 shrink-0" />
                <span className="max-w-[260px] truncate">{planNotice.text}</span>
              </>
            )}
          </span>
          <span className="font-mono text-[10px] text-zinc-500">
            {planTasks.length}/{MAX_DEMO_TASKS} cards
          </span>
          <button
            type="button"
            onClick={resetPlan}
            disabled={isSamePlanAsInitial(planTasks)}
            className="inline-flex items-center gap-1 rounded-md border border-white/[0.10] bg-white/[0.04] px-2 py-1 text-[11px] font-medium text-zinc-300 transition hover:bg-white/[0.08] disabled:cursor-not-allowed disabled:opacity-40"
          >
            <RotateCcw className="h-3 w-3" />
            Reset Demo
          </button>
        </div>
      </div>

      {/* Interactive Quick Add Task Bar */}
      <div className="flex flex-col gap-2 rounded-xl border border-white/[0.08] bg-[#111113] p-2.5 sm:flex-row sm:items-center">
        <input
          type="text"
          value={newTaskTitle}
          onChange={(e) => setNewTaskTitle(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              e.preventDefault();
              addTask();
            }
          }}
          maxLength={90}
          placeholder="e.g. Persist notification sound preferences..."
          className="min-w-0 flex-1 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs text-zinc-100 placeholder:text-zinc-600 focus:border-white/25 focus:outline-none"
        />
        <div className="flex items-center gap-2">
          <CustomSelect
            value={newTaskOwner}
            onChange={setNewTaskOwner}
            ariaLabel="Task Assignee"
            size="sm"
            surface="base"
            className="w-36"
            options={[
              { value: 'Abdulhadi', label: 'Abdulhadi' },
              { value: 'Furkan Melih', label: 'Furkan Melih' },
              { value: 'Muratcan', label: 'Muratcan' },
            ]}
          />
          <button
            type="button"
            onClick={addTask}
            className="inline-flex shrink-0 items-center gap-1 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
          >
            <Plus className="h-3.5 w-3.5" />
            Add Task
          </button>
        </div>
      </div>

      <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
        {STATUS_SEQUENCE.map((columnStatus) => {
          const colTasks = planTasks.filter((t) => t.status === columnStatus);
          return (
            <div
              key={columnStatus}
              className="flex min-w-0 flex-col rounded-xl border border-white/[0.07] bg-[#111113] p-3"
            >
              <div className="mb-2.5 flex items-center justify-between gap-2 text-xs">
                <span className="inline-flex min-w-0 items-center gap-1.5 font-medium text-zinc-200">
                  <span
                    className={`h-1.5 w-1.5 shrink-0 rounded-full ${STATUS_DOT_CLASS[columnStatus]}`}
                  />
                  <span className="truncate">{columnStatus}</span>
                </span>
                <span className="shrink-0 rounded bg-white/[0.05] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400">
                  {colTasks.length}
                </span>
              </div>

              <div
                ref={columnStatus === 'To Do' ? todoListRef : undefined}
                data-lenis-prevent=""
                className="msm-scrollbar -mr-1 max-h-[272px] min-h-0 space-y-2 overflow-y-auto overscroll-contain pr-1"
              >
                {colTasks.length === 0 ? (
                  <div className="rounded-lg border border-dashed border-white/[0.07] px-2 py-5 text-center text-[11px] text-zinc-600">
                    Empty column
                  </div>
                ) : (
                  colTasks.map((task) => (
                    <button
                      key={task.id}
                      type="button"
                      onClick={() => cycleTaskStatus(task.id)}
                      title={`${task.title} · ${task.owner}`}
                      className={`group w-full rounded-lg border bg-[#09090B] p-2.5 text-left transition hover:border-white/[0.20] ${
                        task.id === lastAddedTaskId
                          ? 'border-emerald-500/35 ring-1 ring-emerald-500/20'
                          : 'border-white/[0.07]'
                      }`}
                    >
                      <div className="flex items-start justify-between gap-2">
                        <span
                          className={`shrink-0 rounded px-1.5 py-0.5 text-[9px] font-medium ${PRIORITY_BADGE_CLASS[task.priority]}`}
                        >
                          {task.priority}
                        </span>
                        <span className="shrink-0 text-[10px] text-zinc-600 transition group-hover:text-zinc-300">
                          Advance →
                        </span>
                      </div>
                      <div className="mt-1.5 line-clamp-2 text-xs leading-snug font-medium break-words text-zinc-100">
                        {task.title}
                      </div>
                      <div className="mt-2 space-y-1 border-t border-white/[0.05] pt-1.5">
                        <div className="flex min-w-0 items-center gap-1.5 text-[10px] text-zinc-300">
                          <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[8px] font-semibold text-zinc-300">
                            {getInitials(task.owner)}
                          </span>
                          <span className="truncate">{task.owner}</span>
                        </div>
                        <div className="truncate font-mono text-[10px] text-zinc-500">
                          {task.branch}
                        </div>
                      </div>
                    </button>
                  ))
                )}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
