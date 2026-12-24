import { useMemo, useState } from 'react';
import type { PlanItemDto, PlanItemStatus } from '../../lib/types';
import { DiagramView } from '../map/DiagramView';
import { PLAN_COLUMNS } from '../plan/planShared';
import { SpotlightCard } from '../reactbits/SpotlightCard';

const SOURCE = `flowchart LR
  Cart[Cart page] --> Check{In stock?}
  Check -- Yes --> Pay[Payment webhook]
  Check -- No --> Tell([Tell the customer])`;

function sampleTask(title: string, status: PlanItemStatus): PlanItemDto {
  return {
    id: title,
    projectId: 'sample',
    repositoryName: 'sample',
    title,
    status,
    priority: 'Medium',
    targetFiles: [],
    createdAtUtc: '',
    updatedAtUtc: '',
  };
}

/** The real diagram view with two sample tasks, so readers can see how a task colors its step. */
export function MapExample() {
  const [status, setStatus] = useState<PlanItemStatus>('InProgress');
  const items = useMemo(() => [sampleTask('Cart page', 'Done'), sampleTask('Payment webhook', status)], [status]);

  return (
    <SpotlightCard className="p-6">
      <h3 className="text-sm font-semibold text-zinc-100">Try It: Move a Task and Watch the Diagram</h3>
      <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">
        &quot;Cart page&quot; and &quot;Payment webhook&quot; are tasks in this sample plan. The other steps are only part of the drawing.
      </p>
      <div role="group" aria-label="Status of Payment webhook" className="mt-4 flex flex-wrap items-center gap-2">
        <span className="text-xs text-zinc-300">Payment webhook:</span>
        {PLAN_COLUMNS.map((column) => (
          <button
            key={column.key}
            type="button"
            aria-pressed={status === column.key}
            onClick={() => setStatus(column.key)}
            className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-medium transition ${
              status === column.key ? 'bg-white/[0.09] text-white' : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-200'
            }`}
          >
            <span className={`h-1.5 w-1.5 rounded-full ${column.dotClass}`} />
            {column.label}
          </button>
        ))}
      </div>
      <div className="mt-4 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
        <DiagramView title="Example checkout flow" source={SOURCE} items={items} />
      </div>
    </SpotlightCard>
  );
}
