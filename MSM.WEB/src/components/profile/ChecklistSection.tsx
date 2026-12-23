import { CheckCircle2, ChevronRight, Circle, ShieldCheck } from 'lucide-react';
import { SpotlightCard } from '../reactbits/SpotlightCard';

export interface ChecklistItem {
  label: string;
  done: boolean;
  hint: string;
  actionLabel: string;
  onAction: () => void;
}

interface ChecklistSectionProps {
  items: ChecklistItem[];
  completedCount: number;
}

export function ChecklistSection({ items, completedCount }: ChecklistSectionProps) {
  const progressPercent = Math.round((completedCount / items.length) * 100);

  return (
    <SpotlightCard className="p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-start gap-3">
          <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
            <ShieldCheck className="h-4 w-4 text-emerald-400" />
          </div>
          <div>
            <h2 className="text-sm font-semibold text-zinc-100">Account Security Checklist</h2>
            <p className="mt-0.5 text-xs text-zinc-400">
              Recommended setup steps for secure, seamless team synchronization.
            </p>
          </div>
        </div>
        <span className="tabular-nums shrink-0 rounded-md border border-white/[0.08] bg-[#09090B] px-3 py-1 text-xs font-medium text-zinc-200">
          {completedCount}/{items.length} completed
        </span>
      </div>

      <div className="mt-4 h-1.5 w-full overflow-hidden rounded-full bg-white/[0.06]">
        <div
          className={`h-full rounded-full transition-all duration-300 ${
            completedCount === items.length ? 'bg-emerald-400' : 'bg-zinc-200'
          }`}
          style={{ width: `${progressPercent}%` }}
        />
      </div>

      <div className="mt-5 grid gap-3 md:grid-cols-2">
        {items.map((item) => (
          <div
            key={item.label}
            className="flex flex-col justify-between gap-4 rounded-xl border border-white/[0.07] bg-[#09090B] p-4 sm:flex-row sm:items-center"
          >
            <div className="flex min-w-0 items-start gap-3">
              {item.done ? (
                <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-emerald-400" />
              ) : (
                <Circle className="mt-0.5 h-4 w-4 shrink-0 text-zinc-600" />
              )}
              <div className="min-w-0">
                <div
                  className={`text-xs font-medium ${
                    item.done ? 'text-zinc-100' : 'text-zinc-200'
                  }`}
                >
                  {item.label}
                </div>
                <div className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                  {item.hint}
                </div>
              </div>
            </div>

            <button
              type="button"
              onClick={item.onAction}
              className="inline-flex min-w-[128px] shrink-0 items-center justify-center gap-1 rounded-lg border border-white/[0.09] bg-[#111113] px-3 py-2 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:text-white"
            >
              <span>{item.actionLabel}</span>
              <ChevronRight className="h-3 w-3 text-zinc-400" />
            </button>
          </div>
        ))}
      </div>
    </SpotlightCard>
  );
}
