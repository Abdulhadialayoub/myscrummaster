import { useEffect, useLayoutEffect, useMemo, useRef, useState, type PointerEvent, type ReactNode } from 'react';
import { ArrowLeft, ChevronsDownUp, ChevronsUpDown, Maximize, Minus, Plus } from 'lucide-react';
import { layoutMindMap, milestoneId, sectionId, type MindMapLayout, type MindMapNode } from '../lib/mindMapLayout';
import { buildProjectMap, countDone, findWorkers } from '../lib/projectMap';
import { normalizePlanStatus, type DeveloperActivitySummaryDto, type PlanItemDto } from '../lib/types';
import { ProjectPlanDrawer } from './map/ProjectPlanDrawer';
import { displayName, Progress, TaskDetailsDrawer } from './map/TaskDetailsDrawer';
import { PLAN_COLUMNS } from './plan/planShared';

interface MindMapPageProps {
  projectName?: string;
  items: PlanItemDto[];
  developers: DeveloperActivitySummaryDto[];
  loading: boolean;
  error: string | null;
  onRetry: () => void;
  onBack: () => void;
  onOpenPlan: () => void;
}

const MIN_SCALE = 0.15;
const MAX_SCALE = 2;
/** A phone cannot show a whole map readably, so it starts at the project and the user moves from there. */
const MIN_FIRST_SCALE = 0.5;
const DRAG_THRESHOLD = 4;
/** Bigger plans open with their tasks hidden, so the first view stays readable. */
const MAX_OPEN_TASKS = 40;

interface View {
  x: number;
  y: number;
  scale: number;
}

const clampScale = (scale: number) => Math.min(MAX_SCALE, Math.max(MIN_SCALE, scale));

function fitView(bounds: MindMapLayout['bounds'], width: number, height: number): View {
  const margin = 40;
  const scale = Math.min(
    1,
    clampScale(Math.min((width - margin * 2) / bounds.width, (height - margin * 2) / bounds.height))
  );
  return {
    scale,
    x: width / 2 - (bounds.left + bounds.width / 2) * scale,
    y: height / 2 - (bounds.top + bounds.height / 2) * scale,
  };
}

/** The whole plan as one large map: drag to move, scroll to zoom, click to open. */
export function MindMapPage({
  projectName = 'Project',
  items,
  developers,
  loading,
  error,
  onRetry,
  onBack,
  onOpenPlan,
}: MindMapPageProps) {
  const canvasRef = useRef<HTMLDivElement>(null);
  const dragRef = useRef<{ x: number; y: number; moved: boolean } | null>(null);
  const [view, setView] = useState<View>({ x: 0, y: 0, scale: 1 });
  const [closedChoice, setClosedChoice] = useState<ReadonlySet<string> | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [planOpen, setPlanOpen] = useState(false);

  const milestones = useMemo(() => buildProjectMap(items), [items]);
  const allSections = useMemo(
    () => milestones.flatMap((m) => m.sections.map((s) => sectionId(m, s))),
    [milestones]
  );
  const closed = useMemo(
    () => closedChoice ?? new Set(items.length > MAX_OPEN_TASKS ? allSections : []),
    [closedChoice, items.length, allSections]
  );
  const layout = useMemo(() => layoutMindMap(milestones, closed), [milestones, closed]);
  const workers = useMemo(
    () => new Map(items.map((item) => [item.id, findWorkers(item, developers)])),
    [items, developers]
  );
  const hasMap = items.length > 0;
  const selected = items.find((i) => i.id === selectedId) ?? null;

  function fit(target = layout) {
    const canvas = canvasRef.current;
    if (canvas) setView(fitView(target.bounds, canvas.clientWidth, canvas.clientHeight));
  }

  const layoutRef = useRef(layout);
  layoutRef.current = layout;
  // Only when the map first appears: live updates must not move what the user is looking at.
  useLayoutEffect(() => {
    const canvas = canvasRef.current;
    if (!hasMap || !canvas) return;
    const { clientWidth, clientHeight } = canvas;
    const fitted = fitView(layoutRef.current.bounds, clientWidth, clientHeight);
    setView(
      fitted.scale < MIN_FIRST_SCALE
        ? { scale: MIN_FIRST_SCALE, x: clientWidth / 2, y: clientHeight / 2 }
        : fitted
    );
  }, [hasMap]);

  function zoom(factor: number, clientX?: number, clientY?: number) {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const rect = canvas.getBoundingClientRect();
    const px = clientX === undefined ? rect.width / 2 : clientX - rect.left;
    const py = clientY === undefined ? rect.height / 2 : clientY - rect.top;
    setView((prev) => {
      const scale = clampScale(prev.scale * factor);
      const ratio = scale / prev.scale;
      return { scale, x: px - (px - prev.x) * ratio, y: py - (py - prev.y) * ratio };
    });
  }

  const zoomRef = useRef(zoom);
  zoomRef.current = zoom;
  // React's own wheel listener is passive, so it cannot stop the browser from zooming the page.
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    function handleWheel(e: WheelEvent) {
      e.preventDefault();
      zoomRef.current(Math.exp(-e.deltaY * (e.ctrlKey ? 0.01 : 0.0015)), e.clientX, e.clientY);
    }
    canvas.addEventListener('wheel', handleWheel, { passive: false });
    return () => canvas.removeEventListener('wheel', handleWheel);
  }, [hasMap]);

  function handlePointerDown(e: PointerEvent) {
    if (e.button === 0 && e.isPrimary) dragRef.current = { x: e.clientX, y: e.clientY, moved: false };
  }

  function handlePointerMove(e: PointerEvent) {
    const drag = dragRef.current;
    if (!drag || !e.isPrimary) return;
    const dx = e.clientX - drag.x;
    const dy = e.clientY - drag.y;
    if (!drag.moved) {
      if (Math.hypot(dx, dy) < DRAG_THRESHOLD) return;
      // Capturing only now lets a plain click still reach the button under the pointer.
      canvasRef.current?.setPointerCapture(e.pointerId);
    }
    dragRef.current = { x: e.clientX, y: e.clientY, moved: true };
    setView((prev) => ({ ...prev, x: prev.x + dx, y: prev.y + dy }));
  }

  function stopDrag() {
    dragRef.current = null;
  }

  function showNode(node: MindMapNode) {
    const canvas = canvasRef.current;
    if (!canvas) return;
    setView((prev) => ({
      ...prev,
      x: canvas.clientWidth / 2 - (node.x + node.width / 2) * prev.scale,
      y: canvas.clientHeight / 2 - (node.y + node.height / 2) * prev.scale,
    }));
  }

  function toggle(id: string) {
    const next = new Set(closed);
    if (!next.delete(id)) next.add(id);
    setClosedChoice(next);
  }

  const anyClosed = closed.size > 0;
  function toggleAll() {
    const next = new Set(anyClosed ? [] : allSections);
    setClosedChoice(next);
    fit(layoutMindMap(milestones, next));
  }

  return (
    <div className="flex h-dvh flex-col overflow-hidden text-zinc-100">
      <header className="flex flex-wrap items-center gap-x-5 gap-y-2 border-b border-white/[0.08] bg-[#0C0C0E] px-4 py-3">
        <button
          type="button"
          onClick={onBack}
          className="inline-flex items-center gap-1.5 text-xs text-zinc-400 transition hover:text-zinc-100"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Dashboard
        </button>
        <h1 className="min-w-0 truncate text-sm font-semibold">{projectName} · Mind Map</h1>
        <div className="flex flex-wrap gap-x-4 gap-y-1 text-[11px] text-zinc-400 sm:ml-auto">
          {PLAN_COLUMNS.map((col) => (
            <span key={col.key} className="inline-flex items-center gap-1.5">
              <span className={`h-1.5 w-1.5 rounded-full ${col.dotClass}`} />
              {col.label} {items.filter((i) => normalizePlanStatus(i.status) === col.key).length}
            </span>
          ))}
        </div>
      </header>

      {error && (
        <div role="alert" className="flex items-center gap-3 border-b border-red-500/25 px-4 py-2 text-xs text-red-400">
          <span className="min-w-0 flex-1">{error}</span>
          <button type="button" onClick={onRetry} className="font-medium underline underline-offset-4">
            Try Again
          </button>
        </div>
      )}

      {!hasMap ? (
        <div className="flex flex-1 items-center justify-center p-6 text-center text-sm text-zinc-400">
          {loading ? (
            <div
              aria-busy="true"
              aria-label="Loading mind map"
              className="h-24 w-60 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113]"
            />
          ) : (
            <div>
              <p>This project has no tasks yet. Add some to see them as a map.</p>
              <button
                type="button"
                onClick={onOpenPlan}
                className="mt-4 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                Open Project Plan
              </button>
            </div>
          )}
        </div>
      ) : (
        <div className="relative min-h-0 flex-1">
          <div
            ref={canvasRef}
            data-lenis-prevent=""
            onPointerDown={handlePointerDown}
            onPointerMove={handlePointerMove}
            onPointerUp={stopDrag}
            onPointerCancel={stopDrag}
            // Tabbing to a node outside the view makes the browser scroll this box; the map moves instead.
            onScroll={(e) => e.currentTarget.scrollTo(0, 0)}
            className="absolute inset-0 cursor-grab touch-none overflow-hidden select-none active:cursor-grabbing"
          >
            <div
              className="absolute top-0 left-0 origin-top-left"
              style={{ transform: `translate(${view.x}px, ${view.y}px) scale(${view.scale})` }}
            >
              <svg aria-hidden="true" className="absolute h-px w-px overflow-visible">
                {layout.edges.map((edge) => (
                  <path key={edge.id} d={edge.path} fill="none" className="stroke-zinc-500/50" strokeWidth={1.5} />
                ))}
              </svg>
              {layout.nodes.map((node) => (
                <div
                  key={node.id}
                  className="absolute"
                  style={{ left: node.x, top: node.y, width: node.width, height: node.height }}
                  onFocus={(e) => {
                    if (e.target.matches(':focus-visible')) showNode(node);
                  }}
                >
                  {node.kind === 'project' && (
                    <button
                      type="button"
                      onClick={() => setPlanOpen(true)}
                      title="Read the whole plan"
                      className="block h-full w-full rounded-2xl border border-white/25 bg-[#161618] px-4 py-2.5 text-left transition hover:border-white/50"
                    >
                      <div className="truncate text-sm font-semibold">{projectName}</div>
                      <Progress done={countDone(items)} total={items.length} label="Project progress" />
                      <div className="text-[11px] text-zinc-400 underline underline-offset-2">Read the whole plan</div>
                    </button>
                  )}
                  {node.kind === 'milestone' && (
                    <GroupNode
                      name={node.milestone.name}
                      open={node.open}
                      onToggle={() => toggle(milestoneId(node.milestone))}
                    >
                      <Progress
                        done={node.milestone.done}
                        total={node.milestone.total}
                        label={`${node.milestone.name} progress`}
                      />
                    </GroupNode>
                  )}
                  {node.kind === 'section' && (
                    <GroupNode name={node.section.name} open={node.open} onToggle={() => toggle(node.id)}>
                      <div className="mt-0.5 text-[11px] tabular-nums text-zinc-400">
                        {node.section.done} of {node.section.items.length} done
                      </div>
                    </GroupNode>
                  )}
                  {node.kind === 'task' && (
                    <TaskNode
                      task={node.task}
                      workers={workers.get(node.task.id) ?? []}
                      onSelect={() => setSelectedId(node.task.id)}
                    />
                  )}
                </div>
              ))}
            </div>
          </div>

          <div className="absolute right-4 bottom-4 flex gap-1 rounded-xl border border-white/[0.08] bg-[#111113] p-1">
            <ToolButton label={anyClosed ? 'Show all tasks' : 'Hide tasks'} onClick={toggleAll}>
              {anyClosed ? <ChevronsUpDown className="h-4 w-4" /> : <ChevronsDownUp className="h-4 w-4" />}
            </ToolButton>
            <ToolButton label="Zoom out" onClick={() => zoom(1 / 1.25)}>
              <Minus className="h-4 w-4" />
            </ToolButton>
            <ToolButton label="Zoom in" onClick={() => zoom(1.25)}>
              <Plus className="h-4 w-4" />
            </ToolButton>
            <ToolButton label="Fit to screen" onClick={() => fit()}>
              <Maximize className="h-4 w-4" />
            </ToolButton>
          </div>
        </div>
      )}

      <ProjectPlanDrawer
        open={planOpen}
        projectName={projectName}
        milestones={milestones}
        onClose={() => setPlanOpen(false)}
        onSelectTask={(task) => {
          setPlanOpen(false);
          setSelectedId(task.id);
        }}
      />

      <TaskDetailsDrawer
        item={selected}
        workers={selected ? (workers.get(selected.id) ?? []) : []}
        onClose={() => setSelectedId(null)}
        onOpenPlan={onOpenPlan}
      />
    </div>
  );
}

function GroupNode({
  name,
  open,
  onToggle,
  children,
}: {
  name: string;
  open: boolean;
  onToggle: () => void;
  children: ReactNode;
}) {
  return (
    <button
      type="button"
      aria-expanded={open}
      onClick={onToggle}
      title={name}
      className={`block h-full w-full rounded-xl border bg-[#111113] px-3.5 py-2 text-left transition hover:border-white/25 ${
        open ? 'border-white/[0.15]' : 'border-dashed border-zinc-500'
      }`}
    >
      <div className="truncate text-xs font-semibold text-zinc-100">{name}</div>
      {children}
    </button>
  );
}

function TaskNode({
  task,
  workers,
  onSelect,
}: {
  task: PlanItemDto;
  workers: DeveloperActivitySummaryDto[];
  onSelect: () => void;
}) {
  const column = PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(task.status));
  const crowded = workers.length > 1;
  const people =
    workers.length > 0
      ? `${crowded ? 'Possible conflict' : 'Working now'}: ${workers.map(displayName).join(', ')}`
      : task.assigneeName || task.assigneeEmail || 'Unassigned';
  return (
    <button
      type="button"
      onClick={onSelect}
      title={task.title}
      className={`block h-full w-full rounded-lg border bg-[#09090B] px-3 py-2 text-left text-xs transition ${
        crowded ? 'border-red-500/50' : workers.length > 0 ? 'border-emerald-500/40' : 'border-white/[0.08] hover:border-white/25'
      }`}
    >
      <span className="flex items-center gap-2">
        <span className={`h-2 w-2 shrink-0 rounded-full ${column?.dotClass ?? 'bg-zinc-500'}`} />
        <span className="sr-only">{column?.label}:</span>
        <span className="truncate font-medium text-zinc-200">{task.title}</span>
      </span>
      <span className={`mt-1 block truncate pl-4 text-[11px] ${crowded ? 'text-red-400' : 'text-zinc-400'}`}>{people}</span>
    </button>
  );
}

function ToolButton({ label, onClick, children }: { label: string; onClick: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      onClick={onClick}
      className="rounded-lg p-2.5 text-zinc-400 transition hover:bg-white/[0.06] hover:text-zinc-100"
    >
      {children}
    </button>
  );
}
