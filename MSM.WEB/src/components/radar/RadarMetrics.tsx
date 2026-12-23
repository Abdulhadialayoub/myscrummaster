import { normalizeActivityStatus, type DeveloperActivitySummaryDto, type PlanItemDto } from '../../lib/types';
import { CountUp } from '../reactbits/CountUp';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { countByPlanStatus } from './radarShared';

interface RadarMetricsProps {
  developers: DeveloperActivitySummaryDto[];
  planItems: PlanItemDto[];
  conflictCount: number;
}

export function RadarMetrics({ developers, planItems, conflictCount }: RadarMetricsProps) {
  const activeCount = developers.filter((d) => normalizeActivityStatus(d.status) === 'Active').length;
  const idleCount = developers.filter((d) => normalizeActivityStatus(d.status) === 'Idle').length;
  const claimCount = developers.filter((d) => Boolean(d.claimedTaskSummary)).length;

  const plan = countByPlanStatus(planItems);
  const totalPlan = planItems.length;
  const completionPct = totalPlan > 0 ? Math.round((plan.Done / totalPlan) * 100) : 0;

  return (
    <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
      <SpotlightCard className="p-4">
        <div className="flex items-center justify-between text-xs text-zinc-500">
          <span>Active Developers</span>
          <span className={`h-2 w-2 rounded-full ${activeCount > 0 ? 'bg-emerald-400' : 'bg-zinc-600'}`} />
        </div>
        <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
          <CountUp value={activeCount} />
        </div>
        <div className="mt-1 text-[11px] text-zinc-500">
          {idleCount} idle · {claimCount} {claimCount === 1 ? 'task' : 'tasks'} claimed
        </div>
      </SpotlightCard>

      <SpotlightCard className="p-4">
        <div className="flex items-center justify-between text-xs text-zinc-500">
          <span>Plan Progress</span>
          <span className="tabular-nums font-mono text-[11px] text-zinc-300">
            {plan.Done}/{totalPlan}
          </span>
        </div>
        <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
          <CountUp value={completionPct} />%
        </div>
        <div className="mt-2 flex h-1.5 w-full overflow-hidden rounded-full bg-white/[0.06]">
          {totalPlan > 0 && (
            <>
              <div
                className="h-full bg-emerald-400"
                style={{ width: `${(plan.Done / totalPlan) * 100}%` }}
              />
              <div
                className="h-full bg-zinc-200"
                style={{ width: `${(plan.InReview / totalPlan) * 100}%` }}
              />
              <div
                className="h-full bg-amber-400"
                style={{ width: `${(plan.InProgress / totalPlan) * 100}%` }}
              />
            </>
          )}
        </div>
      </SpotlightCard>

      <SpotlightCard className="p-4">
        <div className="flex items-center justify-between text-xs text-zinc-500">
          <span>Active Tasks</span>
          <span className="h-2 w-2 rounded-full bg-amber-400/80" />
        </div>
        <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
          <CountUp value={plan.InProgress + plan.InReview} />
        </div>
        <div className="mt-1 text-[11px] text-zinc-500">
          {plan.InProgress} in progress · {plan.InReview} in review
        </div>
      </SpotlightCard>

      <SpotlightCard className={`p-4 ${conflictCount > 0 ? 'border-red-500/30' : ''}`}>
        <div className="flex items-center justify-between text-xs text-zinc-500">
          <span>File Conflicts</span>
          <span
            className={`h-2 w-2 rounded-full ${
              conflictCount > 0 ? 'bg-red-400' : 'bg-zinc-700'
            }`}
          />
        </div>
        <div
          className={`mt-1.5 tabular-nums text-2xl font-semibold tracking-tight ${
            conflictCount > 0 ? 'text-red-400' : 'text-zinc-100'
          }`}
        >
          <CountUp value={conflictCount} />
        </div>
        <div className="mt-1 text-[11px] text-zinc-500">
          {conflictCount > 0 ? 'Parallel work detected' : 'No active conflicts'}
        </div>
      </SpotlightCard>
    </div>
  );
}
