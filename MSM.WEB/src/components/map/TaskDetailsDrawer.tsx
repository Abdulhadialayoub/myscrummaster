import { normalizePlanStatus, type DeveloperActivitySummaryDto, type PlanItemDto } from '../../lib/types';
import { PLAN_COLUMNS } from '../plan/planShared';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';

export function displayName(dev: DeveloperActivitySummaryDto): string {
  return dev.developerName || dev.developerEmail;
}

export function Progress({ done, total, label }: { done: number; total: number; label: string }) {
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

interface TaskDetailsDrawerProps {
  item: PlanItemDto | null;
  workers: DeveloperActivitySummaryDto[];
  onClose: () => void;
  onOpenPlan: () => void;
}

/** Read-only details of one task, opened from the project map and the mind map. */
export function TaskDetailsDrawer({ item, workers, onClose, onOpenPlan }: TaskDetailsDrawerProps) {
  return (
    <SlideOverDrawer
      open={item !== null}
      title={item?.title ?? ''}
      subtitle={item ? [item.milestone, item.section].filter(Boolean).join(' / ') || undefined : undefined}
      onClose={onClose}
    >
      {item && (
        <div className="space-y-4 text-xs">
          <dl className="space-y-2 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
            <Detail term="Status" value={PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(item.status))?.label} />
            <Detail term="Priority" value={item.priority} />
            <Detail term="Assignee" value={item.assigneeName || item.assigneeEmail || 'Unassigned'} />
            <Detail term="Working now" value={workers.map(displayName).join(', ') || 'No one'} />
            <Detail term="Branch" value={item.linkedBranch} mono />
            <Detail term="Files" value={item.targetFiles.join(', ')} mono />
          </dl>
          {item.description && <TextBlock title="Description" text={item.description} />}
          {item.acceptanceCriteria && <TextBlock title="Acceptance Criteria" text={item.acceptanceCriteria} />}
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
