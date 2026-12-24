import { useEffect, useState } from 'react';
import { Bot, FileText, ListTodo, Plus } from 'lucide-react';
import { api, ApiError } from '../lib/api';
import type { NotifyFn, PlanItemDto, PlanItemStatus, ProjectMemberDto } from '../lib/types';
import { CreateTaskDrawer } from './plan/CreateTaskDrawer';
import { ImportPlanDrawer } from './plan/ImportPlanDrawer';
import { PlanBoard, PlanBoardSkeleton } from './plan/PlanBoard';
import { PlanFilterBar } from './plan/PlanFilterBar';
import { EMPTY_PLAN_FILTERS, matchesPlanFilters, type PlanColumn, type PlanFilters } from './plan/planShared';
import { TaskDetailDrawer } from './plan/TaskDetailDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectPlanPanelProps {
  token: string;
  projectId: string | null;
  projectName?: string;
  items: PlanItemDto[];
  loading?: boolean;
  onRefresh: () => void;
  /** Changes when the notes of an open task must be reloaded. */
  messagesKey: string;
  onNotify?: NotifyFn;
}

function distinctNames(values: (string | null | undefined)[]): string[] {
  return [...new Set(values.filter((v): v is string => Boolean(v)))].sort((a, b) => a.localeCompare(b));
}

export function ProjectPlanPanel({
  token,
  projectId,
  projectName,
  items,
  loading = false,
  onRefresh,
  messagesKey,
  onNotify,
}: ProjectPlanPanelProps) {
  const [drawer, setDrawer] = useState<'create' | 'import' | null>(null);
  const [selectedItemId, setSelectedItemId] = useState<string | null>(null);
  const [filters, setFilters] = useState<PlanFilters>(EMPTY_PLAN_FILTERS);
  const [members, setMembers] = useState<ProjectMemberDto[]>([]);
  // Shows a moved card in its new column until the server data arrives.
  const [optimisticStatuses, setOptimisticStatuses] = useState<Record<string, PlanItemStatus>>({});
  const [feedback, setFeedback] = useState<string | null>(null);

  useEffect(() => {
    setOptimisticStatuses({});
  }, [items]);

  useEffect(() => {
    setSelectedItemId(null);
    setDrawer(null);
    setFilters((prev) => ({ ...prev, milestone: '', section: '' }));
  }, [projectId]);

  useEffect(() => {
    if (!projectId) {
      setMembers([]);
      return;
    }

    let cancelled = false;
    api
      .getProjectDetail(token, projectId)
      .then((detail) => {
        if (!cancelled) {
          setMembers(detail.members);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setMembers([]);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [token, projectId]);

  if (!projectId) {
    return (
      <SpotlightCard className="p-8 text-center">
        <ListTodo className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
        <div className="text-sm font-medium text-zinc-200">Select a project first to view its plan</div>
        <p className="mt-1 text-xs text-zinc-500">
          You can create a project under <span className="text-zinc-300">Projects &amp; Team</span> in the sidebar.
        </p>
      </SpotlightCard>
    );
  }

  async function handleMoveItem(item: PlanItemDto, column: PlanColumn) {
    if (!projectId) return;
    setOptimisticStatuses((prev) => ({ ...prev, [item.id]: column.statusValue }));
    try {
      await api.updatePlanItem(token, projectId, item.id, { status: column.statusValue });
      onNotify?.(`'${item.title}' → ${column.label}`, 'success');
      onRefresh();
    } catch (err) {
      setOptimisticStatuses((prev) => {
        const next = { ...prev };
        delete next[item.id];
        return next;
      });
      onNotify?.(err instanceof ApiError ? err.message : 'Failed to move card.', 'error');
    }
  }

  function handleSaved(message: string) {
    setDrawer(null);
    setFeedback(message);
    onNotify?.(message, 'success');
    onRefresh();
  }

  const currentItems = items.map((item) => {
    const status = optimisticStatuses[item.id];
    return status === undefined ? item : { ...item, status };
  });
  const filteredItems = currentItems.filter((item) => matchesPlanFilters(item, filters));
  const milestones = distinctNames(items.map((i) => i.milestone));
  const sections = distinctNames(items.map((i) => i.section));

  const drawerProps = {
    token,
    projectId,
    onClose: () => setDrawer(null),
    onFeedback: setFeedback,
    onSaved: handleSaved,
  };

  return (
    <div className="space-y-5">
      {/* Info + Action Bar */}
      <SpotlightCard className="p-4">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-start gap-3">
            <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-300">
              <Bot className="h-4 w-4" />
            </div>
            <div>
              <div className="text-sm font-medium text-zinc-100">
                Shared Project Plan {projectName ? `· ${projectName}` : ''}
              </div>
              <p className="mt-0.5 text-xs text-zinc-400">
                Drag cards across columns, create new tasks, or assign teammates. AI agents read this
                board via <code className="font-mono text-zinc-200">msm_get_plan</code>.
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => setDrawer('import')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
            >
              <FileText className="h-3.5 w-3.5 text-zinc-400" />
              Import Markdown
            </button>
            <button
              type="button"
              onClick={() => setDrawer('create')}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <Plus className="h-3.5 w-3.5" />
              New Task
            </button>
          </div>
        </div>
      </SpotlightCard>

      {feedback && (
        <div className="rounded-lg border border-emerald-500/25 bg-emerald-500/[0.08] px-4 py-2.5 text-xs text-emerald-400">
          {feedback}
        </div>
      )}

      <PlanFilterBar
        filters={filters}
        members={members}
        milestones={milestones}
        sections={sections}
        matchedCount={filteredItems.length}
        totalCount={items.length}
        onChange={(changes) => setFilters((prev) => ({ ...prev, ...changes }))}
      />

      {loading && items.length === 0 ? (
        <PlanBoardSkeleton />
      ) : (
        <PlanBoard
          items={filteredItems}
          onOpenItem={setSelectedItemId}
          onMoveItem={(item, column) => void handleMoveItem(item, column)}
        />
      )}

      <CreateTaskDrawer
        {...drawerProps}
        open={drawer === 'create'}
        members={members}
        milestones={milestones}
        sections={sections}
      />
      <ImportPlanDrawer {...drawerProps} open={drawer === 'import'} onNotify={onNotify} />
      <TaskDetailDrawer
        token={token}
        projectId={projectId}
        item={currentItems.find((i) => i.id === selectedItemId) ?? null}
        members={members}
        onClose={() => setSelectedItemId(null)}
        onStatusChanged={(itemId, status) =>
          setOptimisticStatuses((prev) => ({ ...prev, [itemId]: status }))
        }
        onRefresh={onRefresh}
        messagesKey={messagesKey}
        onNotify={onNotify}
      />
    </div>
  );
}
