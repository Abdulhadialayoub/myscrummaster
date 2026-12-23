import { useEffect, useMemo, useRef, useState, type ChangeEvent, type DragEvent, type FormEvent } from 'react';
import {
  Bot,
  Columns2,
  ExternalLink,
  Eye,
  FileCode2,
  FileText,
  GitBranch,
  GripVertical,
  ListTodo,
  Pencil,
  Plus,
  Search,
  Sparkles,
  Trash2,
  Upload,
  User,
  X,
} from 'lucide-react';
import { api, ApiError } from '../lib/api';
import { parseMarkdownPlan, SAMPLE_MARKDOWN_PLAN } from '../lib/markdownPlan';
import { normalizePlanStatus, toSafeHttpUrl, type PlanItemDto, type PlanItemStatus, type ProjectMemberDto } from '../lib/types';
import { MarkdownPreview } from './MarkdownPreview';
import { CustomSelect, type SelectOption } from './reactbits/CustomSelect';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectPlanPanelProps {
  token: string;
  projectId: string | null;
  projectName?: string;
  items: PlanItemDto[];
  loading?: boolean;
  onRefresh: () => void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

type ColumnKey = 'Todo' | 'InProgress' | 'InReview' | 'Done';
function distinctNames(values: (string | null | undefined)[]): string[] {
  return [...new Set(values.filter((v): v is string => Boolean(v)))].sort((a, b) => a.localeCompare(b));
}

type DrawerMode = 'create' | 'import' | 'detail' | null;

export const PLAN_COLUMNS: { key: ColumnKey; statusValue: 0 | 1 | 2 | 3; label: string; dotClass: string }[] = [
  { key: 'Todo', statusValue: 0, label: 'To Do', dotClass: 'bg-zinc-500' },
  { key: 'InProgress', statusValue: 1, label: 'In Progress', dotClass: 'bg-amber-400' },
  { key: 'InReview', statusValue: 2, label: 'In Review', dotClass: 'bg-zinc-200' },
  { key: 'Done', statusValue: 3, label: 'Done', dotClass: 'bg-emerald-400' },
];

function priorityStyle(priority: string): string {
  switch (priority.toLowerCase()) {
    case 'critical':
      return 'border-red-500/25 bg-red-500/[0.08] text-red-400';
    case 'high':
      return 'border-amber-500/25 bg-amber-500/[0.08] text-amber-400';
    default:
      return 'border-white/[0.08] bg-[#09090B] text-zinc-400';
  }
}

function buildMemberSelectOptions(
  members: ProjectMemberDto[],
  leadingOptions: SelectOption[],
  includeRoleBadge: boolean,
  fallbackEmail?: string | null,
  fallbackName?: string | null
): SelectOption[] {
  const options: SelectOption[] = [...leadingOptions];
  if (
    fallbackEmail &&
    !members.some((m) => m.email.toLowerCase() === fallbackEmail.toLowerCase())
  ) {
    options.push({
      value: fallbackEmail,
      label: fallbackName || fallbackEmail,
      description: fallbackName ? fallbackEmail : undefined,
    });
  }

  for (const m of members) {
    options.push({
      value: m.email,
      label: m.displayName || m.email,
      description: m.displayName ? m.email : undefined,
      badge: includeRoleBadge ? m.role : undefined,
    });
  }

  return options;
}

export function ProjectPlanPanel({
  token,
  projectId,
  projectName,
  items,
  loading = false,
  onRefresh,
  onNotify,
}: ProjectPlanPanelProps) {
  const [drawer, setDrawer] = useState<DrawerMode>(null);
  const [selectedItemId, setSelectedItemId] = useState<string | null>(null);
  const [searchQuery, setSearchQuery] = useState('');
  const [assigneeFilter, setAssigneeFilter] = useState<string>('all');
  const [milestoneFilter, setMilestoneFilter] = useState('');
  const [sectionFilter, setSectionFilter] = useState('');
  const [confirmDelete, setConfirmDelete] = useState(false);

  const [members, setMembers] = useState<ProjectMemberDto[]>([]);
  const [draggingItemId, setDraggingItemId] = useState<string | null>(null);
  const [dragOverColumn, setDragOverColumn] = useState<ColumnKey | null>(null);
  const [optimisticStatuses, setOptimisticStatuses] = useState<Record<string, PlanItemStatus>>({});

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [acceptanceCriteria, setAcceptanceCriteria] = useState('');
  const [priority, setPriority] = useState('Medium');
  const [assigneeEmail, setAssigneeEmail] = useState('');
  const [linkedBranch, setLinkedBranch] = useState('');
  const [targetFilesText, setTargetFilesText] = useState('');
  const [milestone, setMilestone] = useState('');
  const [section, setSection] = useState('');

  const [markdown, setMarkdown] = useState<string>(SAMPLE_MARKDOWN_PLAN);
  const [importMode, setImportMode] = useState<'split' | 'edit' | 'preview'>('split');
  const [fileDragActive, setFileDragActive] = useState(false);
  const mdFileInputRef = useRef<HTMLInputElement>(null);

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  useEffect(() => {
    setOptimisticStatuses({});
  }, [items]);

  useEffect(() => {
    setSelectedItemId(null);
    setConfirmDelete(false);
    setDrawer(null);
    setMilestoneFilter('');
    setSectionFilter('');
  }, [projectId]);

  const selectedItem = useMemo<PlanItemDto | null>(() => {
    if (!selectedItemId) return null;
    const found = items.find((i) => i.id === selectedItemId);
    if (!found) return null;
    const optimisticStatus = optimisticStatuses[found.id];
    return optimisticStatus !== undefined ? { ...found, status: optimisticStatus } : found;
  }, [items, selectedItemId, optimisticStatuses]);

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

  const parsedMarkdown = useMemo(
    () => parseMarkdownPlan(drawer === 'import' ? markdown : ''),
    [drawer, markdown]
  );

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

  async function handleCreate(e: FormEvent) {
    e.preventDefault();
    if (!projectId) return;
    setError(null);
    setFeedback(null);
    setBusy(true);
    try {
      const files = targetFilesText
        .split(/[,\n]/)
        .map((s) => s.trim())
        .filter(Boolean);

      await api.createPlanItem(token, projectId, {
        title,
        description: description || undefined,
        acceptanceCriteria: acceptanceCriteria || undefined,
        priority,
        assigneeEmail: assigneeEmail || undefined,
        linkedBranch: linkedBranch || undefined,
        targetFiles: files,
        milestone: milestone || undefined,
        section: section || undefined,
      });

      setTitle('');
      setDescription('');
      setAcceptanceCriteria('');
      setAssigneeEmail('');
      setLinkedBranch('');
      setTargetFilesText('');
      setDrawer(null);
      setFeedback('New task added to the project plan.');
      onNotify?.('New task added to the project plan.', 'success');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to add task.');
    } finally {
      setBusy(false);
    }
  }

  async function readMarkdownFile(file: File) {
    setError(null);
    if (file.size > 512 * 1024) {
      setError('File size must not exceed 512 KB.');
      return;
    }

    try {
      const content = await file.text();
      setMarkdown(content);
      onNotify?.(`Loaded ${file.name} into preview.`, 'info');
    } catch {
      setError('Failed to read the Markdown file.');
    }
  }

  function handleMarkdownFileChange(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (file) {
      void readMarkdownFile(file);
    }
  }

  function handleMarkdownFileDrop(e: DragEvent<HTMLDivElement>) {
    e.preventDefault();
    setFileDragActive(false);
    const file = e.dataTransfer.files?.[0];
    if (file) {
      void readMarkdownFile(file);
    }
  }

  async function handleImportMarkdown(e: FormEvent) {
    e.preventDefault();
    if (!projectId) return;
    setError(null);
    setFeedback(null);
    setBusy(true);
    try {
      const created = await api.importMarkdownPlan(token, projectId, markdown);
      setDrawer(null);
      const msg = `Synced ${created.length} ${created.length === 1 ? 'task' : 'tasks'} from Markdown plan.`;
      setFeedback(msg);
      onNotify?.(msg, 'success');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to import Markdown.');
    } finally {
      setBusy(false);
    }
  }

  async function handleChangeStatus(item: PlanItemDto, statusValue: number) {
    if (!projectId) return;
    setError(null);
    setBusy(true);
    try {
      await api.updatePlanItem(token, projectId, item.id, { status: statusValue });
      setOptimisticStatuses((prev) => ({ ...prev, [item.id]: statusValue as PlanItemStatus }));
      onNotify?.('Task status updated.', 'success');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to update status.');
    } finally {
      setBusy(false);
    }
  }

  async function handleChangeAssignee(item: PlanItemDto, nextEmail: string) {
    if (!projectId) return;
    setError(null);
    setBusy(true);
    try {
      const updated = await api.updatePlanItem(token, projectId, item.id, { assigneeEmail: nextEmail });
      onNotify?.(
        nextEmail ? `Assigned task to ${updated.assigneeName || nextEmail}.` : 'Task unassigned.',
        'success'
      );
      onRefresh();
    } catch (err) {
      const msg = err instanceof ApiError ? err.message : 'Failed to update assignee.';
      setError(msg);
      onNotify?.(msg, 'error');
    } finally {
      setBusy(false);
    }
  }

  async function handleDropOnColumn(
    e: DragEvent<HTMLDivElement>,
    targetCol: (typeof PLAN_COLUMNS)[number]
  ) {
    e.preventDefault();
    const draggedId = e.dataTransfer.getData('text/plain') || draggingItemId;
    setDraggingItemId(null);
    setDragOverColumn(null);

    if (!projectId || !draggedId) return;
    const item = items.find((i) => i.id === draggedId);
    if (!item) return;

    const currentStatusKey = normalizePlanStatus(optimisticStatuses[item.id] ?? item.status);
    if (currentStatusKey === targetCol.key) return;

    setError(null);
    setOptimisticStatuses((prev) => ({ ...prev, [item.id]: targetCol.statusValue }));

    try {
      await api.updatePlanItem(token, projectId, item.id, { status: targetCol.statusValue });
      onNotify?.(`'${item.title}' → ${targetCol.label}`, 'success');
      onRefresh();
    } catch (err) {
      setOptimisticStatuses((prev) => {
        const next = { ...prev };
        delete next[item.id];
        return next;
      });
      const msg = err instanceof ApiError ? err.message : 'Failed to move card.';
      setError(msg);
      onNotify?.(msg, 'error');
    }
  }

  async function handleDelete(item: PlanItemDto) {
    if (!projectId) return;
    setError(null);
    setBusy(true);
    try {
      await api.deletePlanItem(token, projectId, item.id);
      setConfirmDelete(false);
      setDrawer(null);
      setSelectedItemId(null);
      onNotify?.('Task deleted from plan.', 'info');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to delete task.');
    } finally {
      setBusy(false);
    }
  }

  const milestones = distinctNames(items.map((i) => i.milestone));
  const sections = distinctNames(items.map((i) => i.section));
  const isFiltered =
    searchQuery.trim() !== '' || assigneeFilter !== 'all' || milestoneFilter !== '' || sectionFilter !== '';

  const normalizedQuery = searchQuery.trim().toLowerCase();
  const filteredItems = items.filter((item) => {
    const matchesSearch =
      !normalizedQuery ||
      [
        item.title,
        item.description ?? '',
        item.assigneeName ?? '',
        item.assigneeEmail ?? '',
        item.linkedBranch ?? '',
        ...item.targetFiles,
      ].some((field) => field.toLowerCase().includes(normalizedQuery));

    const matchesAssignee =
      assigneeFilter === 'all'
        ? true
        : assigneeFilter === 'unassigned'
          ? !item.assigneeEmail
          : (item.assigneeEmail ?? '').toLowerCase() === assigneeFilter.toLowerCase();

    return (
      matchesSearch &&
      matchesAssignee &&
      (!milestoneFilter || item.milestone === milestoneFilter) &&
      (!sectionFilter || item.section === sectionFilter)
    );
  });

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
              onClick={() => {
                setError(null);
                setDrawer('import');
              }}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
            >
              <FileText className="h-3.5 w-3.5 text-zinc-400" />
              Import Markdown
            </button>
            <button
              type="button"
              onClick={() => {
                setError(null);
                setDrawer('create');
              }}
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

      {/* Search & Filter Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2.5">
          <div className="relative min-w-48 flex-1 sm:max-w-xs">
            <Search className="pointer-events-none absolute top-2.5 left-3 h-3.5 w-3.5 text-zinc-500" />
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Search tasks, files, branches, or assignees..."
              className="w-full rounded-lg border border-white/[0.08] bg-[#111113] py-2 pr-8 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
            {searchQuery && (
              <button
                type="button"
                onClick={() => setSearchQuery('')}
                aria-label="Clear search"
                className="absolute top-2 right-2 rounded p-0.5 text-zinc-500 transition hover:text-zinc-200"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            )}
          </div>

          <CustomSelect
            size="sm"
            surface="elevated"
            ariaLabel="Filter by assignee"
            className="w-full sm:w-56"
            value={assigneeFilter}
            onChange={setAssigneeFilter}
            options={buildMemberSelectOptions(
              members,
              [
                { value: 'all', label: 'All Assignees' },
                { value: 'unassigned', label: 'Unassigned' },
              ],
              false
            )}
          />

          {milestones.length > 0 && (
            <CustomSelect
              size="sm"
              surface="elevated"
              ariaLabel="Filter by milestone"
              className="w-full sm:w-48"
              value={milestoneFilter}
              onChange={setMilestoneFilter}
              options={[
                { value: '', label: 'All Milestones' },
                ...milestones.map((name) => ({ value: name, label: name })),
              ]}
            />
          )}

          {sections.length > 0 && (
            <CustomSelect
              size="sm"
              surface="elevated"
              ariaLabel="Filter by section"
              className="w-full sm:w-44"
              value={sectionFilter}
              onChange={setSectionFilter}
              options={[
                { value: '', label: 'All Sections' },
                ...sections.map((name) => ({ value: name, label: name })),
              ]}
            />
          )}
        </div>

        <span className="tabular-nums text-[11px] text-zinc-500">
          {isFiltered
            ? `${filteredItems.length} / ${items.length} tasks matched`
            : `${items.length} ${items.length === 1 ? 'task' : 'tasks'} total`}
        </span>
      </div>

      {/* 4-Column Kanban Board */}
      {loading && items.length === 0 ? (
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
      ) : (
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
        {PLAN_COLUMNS.map((col) => {
          const colItems = filteredItems.filter(
            (item) => normalizePlanStatus(optimisticStatuses[item.id] ?? item.status) === col.key
          );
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
              onDrop={(e) => void handleDropOnColumn(e, col)}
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
                  colItems.map((item) => {
                    const isDragging = draggingItemId === item.id;
                    return (
                      <SpotlightCard
                        key={item.id}
                        draggable
                        onDragStart={(e) => {
                          e.dataTransfer.effectAllowed = 'move';
                          e.dataTransfer.setData('text/plain', item.id);
                          setDraggingItemId(item.id);
                        }}
                        onDragEnd={() => {
                          setDraggingItemId(null);
                          setDragOverColumn(null);
                        }}
                        onClick={() => {
                          setError(null);
                          setConfirmDelete(false);
                          setSelectedItemId(item.id);
                          setDrawer('detail');
                        }}
                        className={`cursor-grab p-3.5 active:cursor-grabbing ${
                          isDragging ? 'scale-[0.98] opacity-45' : ''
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
                  })
                )}
              </div>
            </div>
          );
        })}
        </div>
      )}

      {/* Drawer: Create Task */}
      <SlideOverDrawer
        open={drawer === 'create'}
        title="Create New Plan Task"
        subtitle="Add a task card visible to both your team and AI agents."
        onClose={() => setDrawer(null)}
      >
        <form onSubmit={handleCreate} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Task Title</label>
            <input
              type="text"
              required
              minLength={2}
              value={title}
              onChange={(e) => setTitle(e.target.value)}
              placeholder="e.g. Order cancellation service"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Description</label>
            <textarea
              rows={3}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Technical scope..."
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Acceptance Criteria (Rules for AI Agents)
            </label>
            <textarea
              rows={2}
              value={acceptanceCriteria}
              onChange={(e) => setAcceptanceCriteria(e.target.value)}
              placeholder="e.g. Must be idempotent and include unit tests"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-zinc-300">Priority</label>
              <CustomSelect
                size="md"
                surface="base"
                ariaLabel="Priority"
                value={priority}
                onChange={setPriority}
                options={[
                  { value: 'Low', label: 'Low' },
                  { value: 'Medium', label: 'Medium' },
                  { value: 'High', label: 'High' },
                  { value: 'Critical', label: 'Critical' },
                ]}
              />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-zinc-300">Assignee</label>
              <CustomSelect
                size="md"
                surface="base"
                ariaLabel="Assignee"
                value={assigneeEmail}
                onChange={setAssigneeEmail}
                options={buildMemberSelectOptions(
                  members,
                  [{ value: '', label: 'Unassigned' }],
                  true
                )}
              />
            </div>
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <div className="min-w-0">
              <label htmlFor="plan-milestone" className="mb-1.5 block text-xs font-medium text-zinc-300">
                Milestone
              </label>
              <input
                id="plan-milestone"
                type="text"
                list="plan-milestones"
                maxLength={200}
                value={milestone}
                onChange={(e) => setMilestone(e.target.value)}
                placeholder="e.g. Login"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              <datalist id="plan-milestones">
                {milestones.map((name) => (
                  <option key={name} value={name} />
                ))}
              </datalist>
            </div>
            <div className="min-w-0">
              <label htmlFor="plan-section" className="mb-1.5 block text-xs font-medium text-zinc-300">
                Section
              </label>
              <input
                id="plan-section"
                type="text"
                list="plan-sections"
                maxLength={200}
                value={section}
                onChange={(e) => setSection(e.target.value)}
                placeholder="e.g. Backend"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              <datalist id="plan-sections">
                {sections.map((name) => (
                  <option key={name} value={name} />
                ))}
              </datalist>
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Target Branch</label>
            <input
              type="text"
              value={linkedBranch}
              onChange={(e) => setLinkedBranch(e.target.value)}
              placeholder="feature/order-cancel"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Target Files</label>
            <input
              type="text"
              value={targetFilesText}
              onChange={(e) => setTargetFilesText(e.target.value)}
              placeholder="Services/OrderService.cs, Controllers/OrderController.cs"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          {error && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
              {error}
            </div>
          )}
          <button
            type="submit"
            disabled={busy}
            className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
          >
            {busy ? 'Adding...' : 'Add Task to Plan'}
          </button>
        </form>
      </SlideOverDrawer>

      {/* Drawer: Markdown Import with Live Preview */}
      <SlideOverDrawer
        open={drawer === 'import'}
        size="lg"
        title="Import from Markdown Plan"
        subtitle="Use ## Milestone: Name, ### Section, then - [ ] (To Do), - [/] (In Progress), or - [x] (Done). Importing again updates tasks instead of duplicating them."
        onClose={() => setDrawer(null)}
      >
        <form onSubmit={handleImportMarkdown} className="space-y-4">
          <input
            ref={mdFileInputRef}
            type="file"
            accept=".md,.markdown,.txt"
            onChange={handleMarkdownFileChange}
            className="hidden"
          />

          {/* Editor Mode & File Toolbar */}
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="inline-flex rounded-lg border border-white/[0.08] bg-[#09090B] p-0.5 text-[11px]">
              {(
                [
                  { key: 'split', label: 'Split', icon: Columns2 },
                  { key: 'edit', label: 'Edit', icon: Pencil },
                  { key: 'preview', label: 'Preview', icon: Eye },
                ] as const
              ).map((tab) => {
                const Icon = tab.icon;
                const active = importMode === tab.key;
                return (
                  <button
                    key={tab.key}
                    type="button"
                    onClick={() => setImportMode(tab.key)}
                    className={`inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 font-medium transition ${
                      active ? 'bg-white/[0.10] text-white' : 'text-zinc-400 hover:text-zinc-200'
                    }`}
                  >
                    <Icon className="h-3 w-3" />
                    <span>{tab.label}</span>
                  </button>
                );
              })}
            </div>

            <div className="flex flex-wrap items-center gap-1.5">
              <button
                type="button"
                onClick={() => mdFileInputRef.current?.click()}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
              >
                <Upload className="h-3 w-3 text-zinc-400" />
                <span>Upload .md</span>
              </button>
              <button
                type="button"
                onClick={() => {
                  setMarkdown(SAMPLE_MARKDOWN_PLAN);
                  setError(null);
                }}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-2.5 py-1.5 text-[11px] font-medium text-zinc-400 transition hover:border-white/[0.16] hover:text-zinc-200"
              >
                <Sparkles className="h-3 w-3" />
                <span>Sample Template</span>
              </button>
            </div>
          </div>

          {/* Editor & Live Rendered Preview */}
          <div
            onDragOver={(e) => {
              if (e.dataTransfer.types.includes('Files')) {
                e.preventDefault();
                setFileDragActive(true);
              }
            }}
            onDragLeave={() => setFileDragActive(false)}
            onDrop={handleMarkdownFileDrop}
            className={`grid gap-3 rounded-xl transition ${
              importMode === 'split' ? 'md:grid-cols-2' : 'grid-cols-1'
            } ${fileDragActive ? 'ring-1 ring-white/30' : ''}`}
          >
            {importMode !== 'preview' && (
              <div className="min-w-0">
                <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                  <span>Markdown Source</span>
                  <span>Drag &amp; drop .md files supported</span>
                </div>
                <textarea
                  required
                  rows={11}
                  value={markdown}
                  onChange={(e) => setMarkdown(e.target.value)}
                  placeholder="## Milestone: Login&#10;### Backend&#10;- [ ] [High] Task title `Services/AuthService.cs`"
                  className="msm-scrollbar h-[250px] w-full resize-none rounded-xl border border-white/[0.08] bg-[#09090B] p-3 font-mono text-xs leading-relaxed text-zinc-200 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                />
              </div>
            )}

            {importMode !== 'edit' && (
              <div className="min-w-0">
                <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                  <span>Live Markdown Preview</span>
                  <span>
                    {parsedMarkdown.counts.total}{' '}
                    {parsedMarkdown.counts.total === 1 ? 'task' : 'tasks'} detected
                  </span>
                </div>
                <div className="msm-scrollbar h-[250px] overflow-y-auto rounded-xl border border-white/[0.08] bg-[#09090B] p-3.5">
                  <MarkdownPreview markdown={markdown} />
                </div>
              </div>
            )}
          </div>

          {/* Parsed Kanban Task Preview */}
          <div className="rounded-xl border border-white/[0.08] bg-[#09090B] p-3.5">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/[0.06] pb-2.5">
              <div className="text-xs font-medium text-zinc-200">
                Tasks to Sync ({parsedMarkdown.counts.total})
              </div>
              <div className="flex flex-wrap items-center gap-1.5 text-[10px]">
                <span className="rounded border border-white/[0.08] bg-[#111113] px-2 py-0.5 text-zinc-400">
                  To Do: {parsedMarkdown.counts.todo}
                </span>
                <span className="rounded border border-amber-500/20 bg-amber-500/10 px-2 py-0.5 text-amber-300">
                  In Progress: {parsedMarkdown.counts.inProgress}
                </span>
                <span className="rounded border border-emerald-500/20 bg-emerald-500/10 px-2 py-0.5 text-emerald-300">
                  Done: {parsedMarkdown.counts.done}
                </span>
              </div>
            </div>

            {parsedMarkdown.tasks.length === 0 ? (
              <div className="py-4 text-center text-[11px] text-zinc-500">
                No task lines detected yet. Add lines like{' '}
                <code className="font-mono text-zinc-300">- [ ] Task title</code>,{' '}
                <code className="font-mono text-zinc-300">- [/] In progress</code>, or{' '}
                <code className="font-mono text-zinc-300">- [x] Completed</code>.
              </div>
            ) : (
              <div className="msm-scrollbar mt-2.5 max-h-44 space-y-1.5 overflow-y-auto pr-1">
                {parsedMarkdown.tasks.map((task, idx) => (
                  <div
                    key={`${task.title}-${idx}`}
                    className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-white/[0.06] bg-[#111113] px-3 py-2 text-[11px]"
                  >
                    <div className="flex min-w-0 flex-1 items-center gap-2">
                      <span
                        className={`h-2 w-2 shrink-0 rounded-full ${
                          task.status === 'Done'
                            ? 'bg-emerald-400'
                            : task.status === 'InProgress'
                              ? 'bg-amber-400'
                              : 'bg-zinc-500'
                        }`}
                      />
                      <span className="truncate font-medium text-zinc-200">{task.title}</span>
                    </div>

                    <div className="flex flex-wrap items-center gap-1.5">
                      {(task.milestone || task.section) && (
                        <span className="rounded border border-white/[0.06] bg-[#09090B] px-1.5 py-0.5 text-[10px] text-zinc-500">
                          {[task.milestone, task.section].filter(Boolean).join(' / ')}
                        </span>
                      )}
                      {task.targetFiles.length > 0 && (
                        <span className="inline-flex items-center gap-1 rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400">
                          <FileCode2 className="h-2.5 w-2.5" />
                          {task.targetFiles.length}
                        </span>
                      )}
                      <span
                        className={`rounded border px-1.5 py-0.5 text-[10px] font-medium ${priorityStyle(
                          task.priority
                        )}`}
                      >
                        {task.priority}
                      </span>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          {error && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
              {error}
            </div>
          )}
          <button
            type="submit"
            disabled={busy || parsedMarkdown.counts.total === 0}
            className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:cursor-not-allowed disabled:opacity-45"
          >
            {busy
              ? 'Importing...'
              : parsedMarkdown.counts.total > 0
                ? `Sync ${parsedMarkdown.counts.total} ${parsedMarkdown.counts.total === 1 ? 'Task' : 'Tasks'} to Plan`
                : 'Import Checklist Items'}
          </button>
        </form>
      </SlideOverDrawer>

      {/* Drawer: Task Detail */}
      <SlideOverDrawer
        open={drawer === 'detail' && selectedItem !== null}
        title={selectedItem?.title ?? ''}
        subtitle={
          selectedItem
            ? [`Priority: ${selectedItem.priority}`, selectedItem.milestone, selectedItem.section]
                .filter(Boolean)
                .join(' · ')
            : undefined
        }
        onClose={() => {
          setConfirmDelete(false);
          setSelectedItemId(null);
          setDrawer(null);
        }}
      >
        {selectedItem && (
          <div className="space-y-5 text-xs">
            <div>
              <div className="mb-2 font-medium text-zinc-300">Change Status</div>
              <div className="grid grid-cols-2 gap-2">
                {PLAN_COLUMNS.map((col) => {
                  const active =
                    normalizePlanStatus(optimisticStatuses[selectedItem.id] ?? selectedItem.status) === col.key;
                  return (
                    <button
                      key={col.key}
                      type="button"
                      disabled={busy || active}
                      onClick={() => void handleChangeStatus(selectedItem, col.statusValue)}
                      className={`inline-flex items-center gap-2 rounded-lg border px-3 py-2 font-medium transition ${
                        active
                          ? 'border-white/25 bg-white/[0.09] text-white'
                          : 'border-white/[0.08] bg-[#09090B] text-zinc-400 hover:border-white/[0.16] hover:text-zinc-200'
                      }`}
                    >
                      <span className={`h-1.5 w-1.5 rounded-full ${col.dotClass}`} />
                      {col.label}
                    </button>
                  );
                })}
              </div>
            </div>

            <div>
              <label className="mb-2 block font-medium text-zinc-300">Assignee</label>
              <CustomSelect
                size="sm"
                surface="base"
                ariaLabel="Assignee"
                disabled={busy}
                value={selectedItem.assigneeEmail ?? ''}
                onChange={(val) => void handleChangeAssignee(selectedItem, val)}
                options={buildMemberSelectOptions(
                  members,
                  [{ value: '', label: 'Unassigned' }],
                  true,
                  selectedItem.assigneeEmail,
                  selectedItem.assigneeName
                )}
              />
            </div>

            {selectedItem.description && (
              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
                <div className="font-medium text-zinc-100">Description</div>
                <p className="mt-1.5 leading-relaxed text-zinc-400">{selectedItem.description}</p>
              </div>
            )}

            {selectedItem.acceptanceCriteria && (
              <div className="rounded-xl border border-white/[0.08] bg-[#09090B] p-4">
                <div className="font-medium text-zinc-100">Acceptance Criteria</div>
                <p className="mt-1.5 leading-relaxed text-zinc-300">{selectedItem.acceptanceCriteria}</p>
              </div>
            )}

            <div className="space-y-2 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div>
                <span className="text-zinc-500">Assignee:</span>{' '}
                <span className="text-zinc-200">
                  {selectedItem.assigneeName || selectedItem.assigneeEmail || 'Unassigned'}
                </span>
              </div>
              {selectedItem.linkedBranch && (
                <div>
                  <span className="text-zinc-500">Branch:</span>{' '}
                  <code className="font-mono text-zinc-200">{selectedItem.linkedBranch}</code>
                </div>
              )}
              {toSafeHttpUrl(selectedItem.linkedPrUrl) && (
                <a
                  href={toSafeHttpUrl(selectedItem.linkedPrUrl)!}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1.5 text-zinc-200 underline decoration-white/20 hover:text-white"
                >
                  <ExternalLink className="h-3.5 w-3.5" />
                  Open Azure DevOps PR
                </a>
              )}
            </div>

            {selectedItem.targetFiles.length > 0 && (
              <div>
                <div className="mb-2 font-medium text-zinc-300">Target Files</div>
                <div className="flex flex-wrap gap-1.5">
                  {selectedItem.targetFiles.map((f) => (
                    <code
                      key={f}
                      className="rounded-md border border-white/[0.07] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                    >
                      {f}
                    </code>
                  ))}
                </div>
              </div>
            )}

            {error && (
              <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-red-400">
                {error}
              </div>
            )}

            {confirmDelete ? (
              <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-3">
                <div className="mb-2.5 text-[11px] font-medium text-red-300">
                  This task will be permanently deleted from the plan. Confirm?
                </div>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => void handleDelete(selectedItem)}
                    className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-red-500/35 bg-red-500/20 py-2 text-xs font-medium text-red-200 transition hover:bg-red-500/30 disabled:opacity-50"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                    {busy ? 'Deleting...' : 'Confirm Delete'}
                  </button>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => setConfirmDelete(false)}
                    className="rounded-lg border border-white/[0.10] bg-white/[0.04] px-3.5 py-2 text-xs font-medium text-zinc-300 transition hover:bg-white/[0.08]"
                  >
                    Cancel
                  </button>
                </div>
              </div>
            ) : (
              <button
                type="button"
                disabled={busy}
                onClick={() => setConfirmDelete(true)}
                className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg border border-red-500/25 bg-red-500/[0.07] py-2 text-xs font-medium text-red-400 transition hover:bg-red-500/15"
              >
                <Trash2 className="h-3.5 w-3.5" />
                Delete Task from Plan
              </button>
            )}
          </div>
        )}
      </SlideOverDrawer>
    </div>
  );
}
