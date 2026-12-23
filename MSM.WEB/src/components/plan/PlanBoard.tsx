import { useState, type DragEvent } from 'react';
import { FileCode2, GitBranch, GripVertical, User } from 'lucide-react';
import { normalizePlanStatus, type PlanItemDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { PLAN_COLUMNS, priorityStyle, type ColumnKey, type PlanColumn } from './planShared';

export function PlanBoardSkeleton() {
  return (
    <div
      className="grid gap-4 md:grid-cols-2 xl:grid-cols-4"
      aria-busy="true"
      aria-label="Loading project plan"
    >
      {[0, 1, 2, 3].map((colIdx) => (
        <div
          key={colIdx}
          className="animate-pulse rounded-xl border border-white/[0.07] bg-[#0D0D0F] p-3"
        >
          <div className="mb-3 flex items-center justify-between px-1">
            <div className="h-3.5 w-20 rounded bg-white/[0.08]" />
            <div className="h-5 w-6 rounded bg-white/[0.05]" />
          </div>
          <div className="space-y-2.5">
            {[0, 1].map((cardIdx) => (
              <div
                key={cardIdx}
                className="rounded-xl border border-white/[0.07] bg-[#111113] p-3.5"
              >
                <div className="h-3.5 w-3/4 rounded bg-white/[0.08]" />
                <div className="mt-2 h-2.5 w-full rounded bg-white/[0.05]" />
                <div className="mt-3 flex gap-2">
                  <div className="h-4 w-20 rounded bg-white/[0.05]" />
                  <div className="h-4 w-12 rounded bg-white/[0.04]" />
                </div>
              </div>
            ))}
          </div>
        </div>
      ))}
    </div>
  );
}

interface PlanBoardProps {
  items: PlanItemDto[];
  onOpenItem: (itemId: string) => void;
  onMoveItem: (item: PlanItemDto, column: PlanColumn) => void;
}

export function PlanBoard({ items, onOpenItem, onMoveItem }: PlanBoardProps) {
  const [draggingItemId, setDraggingItemId] = useState<string | null>(null);
  const [dragOverColumn, setDragOverColumn] = useState<ColumnKey | null>(null);

  function handleDrop(e: DragEvent<HTMLDivElement>, column: PlanColumn) {
    e.preventDefault();
    const draggedId = e.dataTransfer.getData('text/plain') || draggingItemId;
    setDraggingItemId(null);
    setDragOverColumn(null);

    const item = items.find((i) => i.id === draggedId);
    if (item && normalizePlanStatus(item.status) !== column.key) {
      onMoveItem(item, column);
    }
  }

  return (
    <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
      {PLAN_COLUMNS.map((col) => {
        const colItems = items.filter((item) => normalizePlanStatus(item.status) === col.key);
        const isDropTarget = dragOverColumn === col.key;
        return (
          <div
            key={col.key}
            onDragOver={(e) => {
              e.preventDefault();
              e.dataTransfer.dropEffect = 'move';
              if (dragOverColumn !== col.key) {
                setDragOverColumn(col.key);
              }
            }}
            onDragLeave={(e) => {
              if (!e.currentTarget.contains(e.relatedTarget as Node | null)) {
                setDragOverColumn((prev) => (prev === col.key ? null : prev));
              }
            }}
            onDrop={(e) => handleDrop(e, col)}
            className={`flex flex-col rounded-xl border p-3 transition-colors ${
              isDropTarget
                ? 'border-white/30 bg-white/[0.03] ring-1 ring-white/15'
                : 'border-white/[0.07] bg-[#0D0D0F]'
            }`}
          >
            <div className="mb-3 flex items-center justify-between px-1">
              <div className="flex items-center gap-2 text-xs font-medium text-zinc-200">
                <span className={`h-2 w-2 rounded-full ${col.dotClass}`} />
                {col.label}
              </div>
              <span className="tabular-nums rounded-md bg-white/[0.05] px-2 py-0.5 text-[11px] text-zinc-400">
                {colItems.length}
              </span>
            </div>

            <div className="min-h-[84px] flex-1 space-y-2.5">
              {colItems.length === 0 ? (
                <div
                  className={`rounded-lg border border-dashed p-4 text-center text-[11px] transition-colors ${
                    isDropTarget
                      ? 'border-white/25 bg-white/[0.03] text-zinc-300'
                      : 'border-white/[0.07] text-zinc-600'
                  }`}
                >
                  {isDropTarget ? 'Drop card here' : 'No tasks'}
                </div>
              ) : (
                colItems.map((item) => (
                  <PlanCard
                    key={item.id}
                    item={item}
                    dragging={draggingItemId === item.id}
                    onDragStart={() => setDraggingItemId(item.id)}
                    onDragEnd={() => {
                      setDraggingItemId(null);
                      setDragOverColumn(null);
                    }}
                    onOpen={() => onOpenItem(item.id)}
                  />
                ))
              )}
            </div>
          </div>
        );
      })}
    </div>
  );
}

interface PlanCardProps {
  item: PlanItemDto;
  dragging: boolean;
  onDragStart: () => void;
  onDragEnd: () => void;
  onOpen: () => void;
}

function PlanCard({ item, dragging, onDragStart, onDragEnd, onOpen }: PlanCardProps) {
  return (
    <SpotlightCard
      draggable
      onDragStart={(e) => {
        e.dataTransfer.effectAllowed = 'move';
        e.dataTransfer.setData('text/plain', item.id);
        onDragStart();
      }}
      onDragEnd={onDragEnd}
      onClick={onOpen}
      className={`cursor-grab p-3.5 active:cursor-grabbing ${
        dragging ? 'scale-[0.98] opacity-45' : ''
      }`}
    >
      <div className="flex items-start justify-between gap-2">
        <div className="flex min-w-0 items-start gap-1.5">
          <GripVertical className="mt-0.5 h-3.5 w-3.5 shrink-0 text-zinc-600" />
          <span className="text-xs font-medium leading-snug text-zinc-100">{item.title}</span>
        </div>
        <span
          className={`shrink-0 rounded-md border px-1.5 py-0.5 text-[10px] font-medium ${priorityStyle(
            item.priority
          )}`}
        >
          {item.priority}
        </span>
      </div>

      {(item.milestone || item.section) && (
        <div className="mt-1.5 text-[11px] break-words text-zinc-400">
          {[item.milestone, item.section].filter(Boolean).join(' / ')}
        </div>
      )}

      {item.description && (
        <p className="mt-1.5 line-clamp-2 text-[11px] text-zinc-500">{item.description}</p>
      )}

      <div className="mt-3 flex flex-wrap items-center gap-2 text-[11px] text-zinc-500">
        {item.linkedBranch && (
          <span className="inline-flex items-center gap-1 rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 font-mono text-zinc-300">
            <GitBranch className="h-3 w-3 text-zinc-500" />
            {item.linkedBranch}
          </span>
        )}
        {item.targetFiles.length > 0 && (
          <span className="inline-flex items-center gap-1">
            <FileCode2 className="h-3 w-3" />
            {item.targetFiles.length}{' '}
            {item.targetFiles.length === 1 ? 'file' : 'files'}
          </span>
        )}
      </div>

      {item.assigneeEmail && (
        <div className="mt-2.5 flex items-center gap-1.5 text-[11px] text-zinc-400">
          <User className="h-3 w-3 text-zinc-500" />
          <span className="truncate">{item.assigneeName || item.assigneeEmail}</span>
        </div>
      )}
    </SpotlightCard>
  );
}
