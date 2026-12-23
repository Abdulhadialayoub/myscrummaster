import { useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import {
  AlertTriangle,
  ArrowRight,
  Check,
  Clock,
  Copy,
  FileCode2,
  FolderKanban,
  GitBranch,
  GitCommitHorizontal,
  GitPullRequest,
  KeyRound,
  ListTodo,
  ShieldAlert,
  Terminal,
} from 'lucide-react';
import { copyText } from '../lib/clipboard';
import { getInitials } from '../lib/format';
import {
  normalizeActivityStatus,
  normalizePlanStatus,
  type ContextItemDto,
  type DeveloperActivitySummaryDto,
  type PlanItemDto,
} from '../lib/types';
import { CountUp } from './reactbits/CountUp';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface LiveRadarPanelProps {
  projectName?: string;
  memberCount?: number;
  repositoryName: string;
  hubState: 'connected' | 'reconnecting' | 'disconnected';
  developers: DeveloperActivitySummaryDto[];
  planItems: PlanItemDto[];
  events: ContextItemDto[];
  loading: boolean;
  onNavigateTab: (
    tab: 'plan' | 'overlap' | 'devops' | 'projects' | 'tokens' | 'downloads'
  ) => void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

interface FileConflict {
  file: string;
  owners: string[];
}

function detectDirectConflicts(developers: DeveloperActivitySummaryDto[]): FileConflict[] {
  const fileMap = new Map<string, Map<string, string>>();

  for (const dev of developers) {
    if (normalizeActivityStatus(dev.status) === 'Stale') continue;
    const ownerKey = dev.developerEmail.trim().toLowerCase();
    const label = dev.developerName || dev.developerEmail;
    const files = [
      ...dev.modifiedFiles.map((f) => f.relativePath),
      ...dev.plannedFiles,
    ];
    for (const file of files) {
      const normalized = file.trim().toLowerCase();
      if (!normalized) continue;
      let owners = fileMap.get(normalized);
      if (!owners) {
        owners = new Map();
        fileMap.set(normalized, owners);
      }
      if (!owners.has(ownerKey)) {
        owners.set(ownerKey, label);
      }
    }
  }

  const conflicts: FileConflict[] = [];
  for (const [file, owners] of fileMap.entries()) {
    if (owners.size > 1) {
      conflicts.push({ file, owners: Array.from(owners.values()) });
    }
  }
  return conflicts;
}

function formatRelativeTime(iso: string): string {
  const diffSec = Math.max(0, Math.floor((Date.now() - new Date(iso).getTime()) / 1000));
  if (diffSec < 60) return `${diffSec}s ago`;
  const diffMin = Math.floor(diffSec / 60);
  if (diffMin < 60) return `${diffMin}m ago`;
  const diffHour = Math.floor(diffMin / 60);
  if (diffHour < 24) return `${diffHour}h ago`;
  return `${Math.floor(diffHour / 24)}d ago`;
}

function planStatusMeta(status: PlanItemDto['status']) {
  const normalized = normalizePlanStatus(status);
  switch (normalized) {
    case 'InProgress':
      return { label: 'In Progress', dotClass: 'bg-amber-400', order: 0 };
    case 'InReview':
      return { label: 'In Review', dotClass: 'bg-zinc-200', order: 1 };
    case 'Todo':
      return { label: 'To Do', dotClass: 'bg-zinc-500', order: 2 };
    default:
      return { label: 'Done', dotClass: 'bg-emerald-400', order: 3 };
  }
}

export function LiveRadarPanel({
  projectName,
  memberCount,
  repositoryName,
  hubState,
  developers,
  planItems,
  events,
  loading,
  onNavigateTab,
  onNotify,
}: LiveRadarPanelProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const [selectedDev, setSelectedDev] = useState<DeveloperActivitySummaryDto | null>(null);
  const [copiedBranch, setCopiedBranch] = useState(false);

  const activeCount = developers.filter((d) => normalizeActivityStatus(d.status) === 'Active').length;
  const idleCount = developers.filter((d) => normalizeActivityStatus(d.status) === 'Idle').length;
  const claimCount = developers.filter((d) => Boolean(d.claimedTaskSummary)).length;
  const conflicts = detectDirectConflicts(developers);
  const conflictFiles = new Set(conflicts.map((c) => c.file));

  const todoCount = planItems.filter((i) => normalizePlanStatus(i.status) === 'Todo').length;
  const inProgressCount = planItems.filter((i) => normalizePlanStatus(i.status) === 'InProgress').length;
  const inReviewCount = planItems.filter((i) => normalizePlanStatus(i.status) === 'InReview').length;
  const doneCount = planItems.filter((i) => normalizePlanStatus(i.status) === 'Done').length;
  const totalPlan = planItems.length;
  const completionPct = totalPlan > 0 ? Math.round((doneCount / totalPlan) * 100) : 0;

  const highlightedTasks = [...planItems]
    .sort((a, b) => planStatusMeta(a.status).order - planStatusMeta(b.status).order)
    .slice(0, 4);

  const recentEvents = events.slice(0, 5);

  useEffect(() => {
    const container = containerRef.current;
    if (!container || loading || developers.length === 0) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        '[data-gsap="radar-card"]',
        { opacity: 0, y: 12 },
        {
          opacity: 1,
          y: 0,
          duration: 0.35,
          stagger: 0.05,
          ease: 'power2.out',
          clearProps: 'transform',
        }
      );
    }, container);

    return () => ctx.revert();
  }, [developers.length, loading]);

  const hasProject = Boolean(projectName || repositoryName.trim());

  async function handleCopyBranchSync(branch: string) {
    const trimmed = branch.trim();
    if (!/^[A-Za-z0-9._/\-]+$/.test(trimmed)) {
      onNotify?.('Branch name was not copied because it contains unsafe characters.', 'error');
      return;
    }

    try {
      await copyText(`git fetch origin && git checkout -- ${trimmed}`);
      setCopiedBranch(true);
      onNotify?.('Branch command copied.', 'success');
      setTimeout(() => setCopiedBranch(false), 1800);
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  const selectedDevConflicts = selectedDev
    ? conflicts.filter((c) => {
        const allFiles = [
          ...selectedDev.modifiedFiles.map((f) => f.relativePath.toLowerCase()),
          ...selectedDev.plannedFiles.map((f) => f.toLowerCase()),
        ];
        return allFiles.includes(c.file);
      })
    : [];

  return (
    <div ref={containerRef} className="space-y-5">
      {/* Top 4 KPI Metrics */}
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
              {doneCount}/{totalPlan}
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
                  style={{ width: `${(doneCount / totalPlan) * 100}%` }}
                />
                <div
                  className="h-full bg-zinc-200"
                  style={{ width: `${(inReviewCount / totalPlan) * 100}%` }}
                />
                <div
                  className="h-full bg-amber-400"
                  style={{ width: `${(inProgressCount / totalPlan) * 100}%` }}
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
            <CountUp value={inProgressCount + inReviewCount} />
          </div>
          <div className="mt-1 text-[11px] text-zinc-500">
            {inProgressCount} in progress · {inReviewCount} in review
          </div>
        </SpotlightCard>

        <SpotlightCard className={`p-4 ${conflicts.length > 0 ? 'border-red-500/30' : ''}`}>
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>File Conflicts</span>
            <span
              className={`h-2 w-2 rounded-full ${
                conflicts.length > 0 ? 'bg-red-400' : 'bg-zinc-700'
              }`}
            />
          </div>
          <div
            className={`mt-1.5 tabular-nums text-2xl font-semibold tracking-tight ${
              conflicts.length > 0 ? 'text-red-400' : 'text-zinc-100'
            }`}
          >
            <CountUp value={conflicts.length} />
          </div>
          <div className="mt-1 text-[11px] text-zinc-500">
            {conflicts.length > 0 ? 'Parallel work detected' : 'No active conflicts'}
          </div>
        </SpotlightCard>
      </div>

      {/* Conflict Alert Banner */}
      {conflicts.length > 0 && (
        <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-4">
          <div className="flex items-center gap-2 text-xs font-semibold text-red-400">
            <AlertTriangle className="h-4 w-4" />
            Live Conflict Radar: Parallel edits detected on the same files
          </div>
          <ul className="mt-2 space-y-1 text-xs text-zinc-300">
            {conflicts.map((c) => (
              <li key={c.file}>
                <code className="rounded border border-red-500/20 bg-[#09090B] px-1.5 py-0.5 font-mono text-red-300">
                  {c.file}
                </code>{' '}
                — <span className="text-zinc-400">{c.owners.join(', ')}</span>
              </li>
            ))}
          </ul>
        </div>
      )}

      {/* Main 12-Column Living Overview Grid */}
      <div className="grid gap-5 xl:grid-cols-12">
        {/* Left 8 Cols: Live Developer Radar + Project Plan Summary */}
        <div className="min-w-0 space-y-5 xl:col-span-8">
          {loading ? (
            <div className="grid gap-4 md:grid-cols-2" aria-busy="true" aria-label="Loading team activity">
              {[0, 1].map((i) => (
                <div
                  key={i}
                  className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="flex items-center gap-3">
                      <div className="h-9 w-9 rounded-full bg-white/[0.07]" />
                      <div className="space-y-1.5">
                        <div className="h-3.5 w-28 rounded bg-white/[0.08]" />
                        <div className="h-2.5 w-36 rounded bg-white/[0.05]" />
                      </div>
                    </div>
                    <div className="h-5 w-16 rounded-full bg-white/[0.06]" />
                  </div>
                  <div className="mt-4 h-7 rounded-lg bg-white/[0.05]" />
                  <div className="mt-3 space-y-2">
                    <div className="h-6 rounded bg-white/[0.04]" />
                    <div className="h-6 rounded bg-white/[0.04]" />
                  </div>
                </div>
              ))}
            </div>
          ) : !hasProject ? (
            <SpotlightCard className="p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex min-w-0 items-center gap-3">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-400">
                    <FolderKanban className="h-4 w-4" />
                  </div>
                  <div className="min-w-0">
                    <div className="text-xs font-medium text-zinc-100">
                      No workspace yet
                    </div>
                    <p className="mt-0.5 text-[11px] text-zinc-500">
                      Create a new project or join an existing one using a teammate&apos;s invite code to get started.
                    </p>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => onNavigateTab('projects')}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
                  >
                    <FolderKanban className="h-3.5 w-3.5" />
                    Create / Join Project
                  </button>
                  <button
                    type="button"
                    onClick={() => onNavigateTab('downloads')}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
                  >
                    <KeyRound className="h-3.5 w-3.5 text-zinc-400" />
                    Set Up CLI &amp; MCP
                  </button>
                </div>
              </div>
            </SpotlightCard>
          ) : developers.length === 0 ? (
            <SpotlightCard className="p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex min-w-0 items-center gap-3">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-400">
                    <Terminal className="h-4 w-4" />
                  </div>
                  <div className="min-w-0">
                    <div className="text-xs font-medium text-zinc-100">
                      Waiting for live radar signal
                    </div>
                    <p className="mt-0.5 truncate text-[11px] text-zinc-500">
                      Run{' '}
                      <code className="font-mono text-zinc-300">msm watch --repo .</code> locally to
                      share your live coding activity.
                    </p>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => onNavigateTab('downloads')}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
                  >
                    <KeyRound className="h-3.5 w-3.5 text-zinc-400" />
                    Set Up CLI &amp; MCP
                  </button>
                </div>
              </div>
            </SpotlightCard>
          ) : (
            <div className="grid gap-4 md:grid-cols-2">
              {developers.map((dev) => {
                const status = normalizeActivityStatus(dev.status);
                const dotClass =
                  status === 'Active'
                    ? 'bg-emerald-400'
                    : status === 'Idle'
                      ? 'bg-amber-400'
                      : 'bg-zinc-600';

                const displayName = dev.developerName || dev.developerEmail;
                const initials = getInitials(displayName);
                const hasConflict =
                  dev.modifiedFiles.some((f) => conflictFiles.has(f.relativePath.toLowerCase())) ||
                  dev.plannedFiles.some((f) => conflictFiles.has(f.toLowerCase()));

                return (
                  <SpotlightCard
                    key={`${dev.repositoryName}:${dev.developerEmail}`}
                    data-gsap="radar-card"
                    onClick={() => setSelectedDev(dev)}
                    className={`cursor-pointer p-5 ${hasConflict ? 'border-red-500/30' : ''}`}
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div className="flex min-w-0 items-center gap-3">
                        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-xs font-semibold text-zinc-200">
                          {initials}
                        </div>
                        <div className="min-w-0">
                          <div className="truncate text-sm font-medium text-zinc-100">{displayName}</div>
                          <div className="truncate text-xs text-zinc-500">{dev.developerEmail}</div>
                        </div>
                      </div>
                      <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 text-[11px] font-medium text-zinc-300">
                        <span className={`h-1.5 w-1.5 rounded-full ${dotClass}`} />
                        {status}
                      </span>
                    </div>

                    <div className="mt-4 flex flex-wrap items-center gap-3 text-xs text-zinc-500">
                      <span className="inline-flex items-center gap-1 rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-zinc-300">
                        <GitBranch className="h-3 w-3 text-zinc-500" />
                        {dev.activeBranch}
                      </span>
                      <span className="inline-flex items-center gap-1">
                        <Clock className="h-3 w-3" />
                        {formatRelativeTime(dev.lastHeartbeatUtc)}
                      </span>
                      <span className="text-zinc-600">{dev.repositoryName}</span>
                    </div>

                    {dev.claimedTaskSummary && (
                      <div className="mt-3 rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-xs text-zinc-300">
                        <span className="font-medium text-zinc-100">Active Task:</span>{' '}
                        {dev.claimedTaskSummary}
                      </div>
                    )}

                    <div className="mt-4">
                      <div className="mb-1.5 flex items-center justify-between text-xs text-zinc-500">
                        <span className="inline-flex items-center gap-1.5">
                          <FileCode2 className="h-3.5 w-3.5" />
                          Files ({dev.modifiedFiles.length + dev.plannedFiles.length})
                        </span>
                        <span className="inline-flex items-center gap-1 text-[11px] text-zinc-400">
                          Details <ArrowRight className="h-3 w-3" />
                        </span>
                      </div>
                      {dev.modifiedFiles.length === 0 && dev.plannedFiles.length === 0 ? (
                        <span className="text-xs text-zinc-600">Clean working tree</span>
                      ) : (
                        <div className="flex flex-wrap gap-1.5">
                          {dev.modifiedFiles.map((f) => {
                            const isConflict = conflictFiles.has(f.relativePath.toLowerCase());
                            return (
                              <span
                                key={`mod:${f.relativePath}`}
                                className={`rounded-md border px-2 py-0.5 font-mono text-[11px] ${
                                  isConflict
                                    ? 'border-red-500/25 bg-red-500/[0.08] text-red-400'
                                    : 'border-white/[0.07] bg-[#09090B] text-zinc-300'
                                }`}
                              >
                                {f.relativePath}
                              </span>
                            );
                          })}
                          {dev.plannedFiles.map((f) => (
                            <span
                              key={`plan:${f}`}
                              className="rounded-md border border-dashed border-white/[0.12] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-400"
                            >
                              plan: {f}
                            </span>
                          ))}
                        </div>
                      )}
                    </div>
                  </SpotlightCard>
                );
              })}
            </div>
          )}

          {/* Project Plan Summary Card */}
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
                      style={{ width: `${(doneCount / totalPlan) * 100}%` }}
                    />
                    <div
                      className="h-full bg-zinc-200 transition-all"
                      style={{ width: `${(inReviewCount / totalPlan) * 100}%` }}
                    />
                    <div
                      className="h-full bg-amber-400 transition-all"
                      style={{ width: `${(inProgressCount / totalPlan) * 100}%` }}
                    />
                    <div
                      className="h-full bg-zinc-600 transition-all"
                      style={{ width: `${(todoCount / totalPlan) * 100}%` }}
                    />
                  </>
                )}
              </div>

              <div className="mt-3 flex flex-wrap items-center gap-2 text-[11px]">
                <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
                  <span className="h-1.5 w-1.5 rounded-full bg-zinc-500" />
                  To Do <strong className="tabular-nums text-zinc-100">{todoCount}</strong>
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
                  <span className="h-1.5 w-1.5 rounded-full bg-amber-400" />
                  In Progress <strong className="tabular-nums text-zinc-100">{inProgressCount}</strong>
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
                  <span className="h-1.5 w-1.5 rounded-full bg-zinc-200" />
                  In Review <strong className="tabular-nums text-zinc-100">{inReviewCount}</strong>
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-zinc-300">
                  <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
                  Done <strong className="tabular-nums text-zinc-100">{doneCount}</strong>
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
                  const meta = planStatusMeta(task.status);
                  return (
                    <button
                      key={task.id}
                      type="button"
                      onClick={() => onNavigateTab('plan')}
                      className="flex w-full items-center justify-between gap-3 px-4 py-2.5 text-left text-xs transition hover:bg-white/[0.03]"
                    >
                      <div className="flex min-w-0 items-center gap-2.5">
                        <span className={`h-2 w-2 shrink-0 rounded-full ${meta.dotClass}`} />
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
        </div>

        {/* Right 4 Cols: Recent Repo Events + Workspace Summary */}
        <div className="min-w-0 space-y-5 xl:col-span-4">
          <SpotlightCard className="p-5">
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
                <GitPullRequest className="h-4 w-4 text-zinc-400" />
                Recent Activity
              </div>
              <button
                type="button"
                onClick={() => onNavigateTab('devops')}
                className="inline-flex items-center gap-1 text-xs font-medium text-zinc-400 transition hover:text-zinc-100"
              >
                View all <ArrowRight className="h-3 w-3" />
              </button>
            </div>

            {recentEvents.length === 0 ? (
              <div className="mt-4 rounded-lg border border-dashed border-white/[0.08] bg-[#09090B] p-4 text-xs">
                <div className="text-zinc-400">No Azure DevOps commits or PRs recorded yet.</div>
                <button
                  type="button"
                  onClick={() => onNavigateTab('devops')}
                  className="mt-2.5 inline-flex items-center gap-1.5 rounded-md border border-white/[0.10] bg-white/[0.04] px-2.5 py-1 text-[11px] font-medium text-zinc-200 transition hover:bg-white/[0.08]"
                >
                  Connect DevOps
                </button>
              </div>
            ) : (
              <div className="mt-4 space-y-2.5">
                {recentEvents.map((ev, idx) => (
                  <div
                    key={`${ev.sourceType}-${ev.occurredAtUtc}-${idx}`}
                    className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3 text-xs"
                  >
                    <div className="flex items-center justify-between gap-2 text-[10px] text-zinc-500">
                      <span className="inline-flex items-center gap-1 font-medium text-zinc-300">
                        <GitCommitHorizontal className="h-3 w-3 text-zinc-500" />
                        {ev.sourceType}
                      </span>
                      <span className="tabular-nums">{formatRelativeTime(ev.occurredAtUtc)}</span>
                    </div>
                    <div className="mt-1 truncate font-medium text-zinc-100">{ev.title}</div>
                    {(ev.authorEmail || ev.branch) && (
                      <div className="mt-1 flex items-center gap-2 truncate font-mono text-[10px] text-zinc-500">
                        {ev.branch && <span>{ev.branch}</span>}
                        {ev.authorEmail && <span className="truncate">{ev.authorEmail}</span>}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            )}
          </SpotlightCard>

          <SpotlightCard className="p-5">
            <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
              <FolderKanban className="h-4 w-4 text-zinc-400" />
              Workspace Summary
            </div>

            <div className="mt-4 grid grid-cols-2 gap-2.5 text-xs">
              <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
                <div className="text-[11px] text-zinc-500">Project</div>
                <div className="mt-0.5 truncate font-medium text-zinc-100">
                  {projectName || 'No project selected'}
                </div>
              </div>
              <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
                <div className="text-[11px] text-zinc-500">Team Members</div>
                <div className="mt-0.5 tabular-nums font-medium text-zinc-100">
                  {memberCount !== undefined
                    ? `${memberCount} ${memberCount === 1 ? 'member' : 'members'}`
                    : `${developers.length} ${developers.length === 1 ? 'member' : 'members'}`}
                </div>
              </div>
              <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
                <div className="text-[11px] text-zinc-500">Repository</div>
                <div className="mt-0.5 truncate font-mono text-[11px] text-zinc-200">
                  {repositoryName || '—'}
                </div>
              </div>
              <div className="rounded-lg border border-white/[0.06] bg-[#09090B] p-3">
                <div className="text-[11px] text-zinc-500">Live Channel</div>
                <div className="mt-0.5 flex items-center gap-1.5 font-medium text-zinc-200">
                  <span
                    className={`h-1.5 w-1.5 rounded-full ${
                      !repositoryName.trim()
                        ? 'bg-zinc-600'
                        : hubState === 'connected'
                          ? 'bg-emerald-400'
                          : hubState === 'reconnecting'
                            ? 'bg-amber-400'
                            : 'bg-zinc-600'
                    }`}
                  />
                  {!repositoryName.trim()
                    ? 'Waiting for project'
                    : hubState === 'connected'
                      ? 'SignalR Connected'
                      : hubState === 'reconnecting'
                        ? 'Reconnecting'
                        : 'Offline'}
                </div>
              </div>
            </div>

            <div className="mt-4 space-y-2 text-xs">
              <button
                type="button"
                onClick={() => onNavigateTab('overlap')}
                className="flex w-full items-center justify-between rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-zinc-300 transition hover:border-white/[0.14] hover:text-white"
              >
                <span className="inline-flex items-center gap-2">
                  <ShieldAlert className="h-3.5 w-3.5 text-zinc-400" />
                  Overlap &amp; Task Check
                </span>
                <ArrowRight className="h-3.5 w-3.5 text-zinc-500" />
              </button>
              <button
                type="button"
                onClick={() => onNavigateTab('projects')}
                className="flex w-full items-center justify-between rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 text-zinc-300 transition hover:border-white/[0.14] hover:text-white"
              >
                <span className="inline-flex items-center gap-2">
                  <FolderKanban className="h-3.5 w-3.5 text-zinc-400" />
                  Project Team &amp; Invite Code
                </span>
                <ArrowRight className="h-3.5 w-3.5 text-zinc-500" />
              </button>
            </div>
          </SpotlightCard>
        </div>
      </div>

      {/* Developer Detail Slide-Over Drawer */}
      <SlideOverDrawer
        open={selectedDev !== null}
        title={selectedDev ? selectedDev.developerName || selectedDev.developerEmail : ''}
        subtitle={selectedDev ? `${selectedDev.repositoryName} · ${selectedDev.activeBranch}` : undefined}
        onClose={() => setSelectedDev(null)}
      >
        {selectedDev && (
          <div className="space-y-5 text-xs">
            <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div className="flex items-center justify-between">
                <span className="font-mono text-zinc-300">{selectedDev.developerEmail}</span>
                <span className="rounded-full border border-white/[0.08] bg-white/[0.04] px-2.5 py-0.5 font-medium text-zinc-200">
                  {normalizeActivityStatus(selectedDev.status)}
                </span>
              </div>
              <div className="mt-2 text-zinc-500">
                Last Heartbeat: {new Date(selectedDev.lastHeartbeatUtc).toLocaleString('en-US')}
              </div>
            </div>

            {selectedDevConflicts.length > 0 && (
              <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-4">
                <div className="flex items-center gap-2 font-semibold text-red-400">
                  <AlertTriangle className="h-4 w-4" />
                  Conflict Warning ({selectedDevConflicts.length}{' '}
                  {selectedDevConflicts.length === 1 ? 'file' : 'files'})
                </div>
                <ul className="mt-2 space-y-1.5 text-zinc-300">
                  {selectedDevConflicts.map((c) => (
                    <li key={c.file}>
                      <code className="rounded border border-red-500/20 bg-[#09090B] px-1.5 py-0.5 font-mono text-red-300">
                        {c.file}
                      </code>{' '}
                      — {c.owners.join(', ')}
                    </li>
                  ))}
                </ul>
              </div>
            )}

            <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div className="font-semibold text-zinc-100">Claimed Task (`msm_claim_task`)</div>
              <p className="mt-1.5 leading-relaxed text-zinc-400">
                {selectedDev.claimedTaskSummary || 'No task claimed via MCP msm_claim_task yet.'}
              </p>
            </div>

            <div>
              <div className="mb-2 font-semibold text-zinc-300">
                Modified Files ({selectedDev.modifiedFiles.length})
              </div>
              {selectedDev.modifiedFiles.length === 0 ? (
                <p className="text-zinc-500">No modified files.</p>
              ) : (
                <div className="space-y-2">
                  {selectedDev.modifiedFiles.map((f) => {
                    const isConflict = conflictFiles.has(f.relativePath.toLowerCase());
                    return (
                      <div
                        key={f.relativePath}
                        className={`rounded-lg border px-3 py-2.5 ${
                          isConflict
                            ? 'border-red-500/25 bg-red-500/[0.06]'
                            : 'border-white/[0.07] bg-[#09090B]'
                        }`}
                      >
                        <div className="flex items-center justify-between gap-2">
                          <code className="truncate font-mono text-zinc-200">{f.relativePath}</code>
                          <div className="flex shrink-0 items-center gap-1.5">
                            {(f.linesAdded !== undefined && f.linesAdded !== null) ||
                            (f.linesDeleted !== undefined && f.linesDeleted !== null) ? (
                              <span className="tabular-nums rounded border border-white/[0.06] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px]">
                                <span className="text-emerald-400">+{f.linesAdded ?? 0}</span>{' '}
                                <span className="text-red-400">-{f.linesDeleted ?? 0}</span>
                              </span>
                            ) : null}
                            <span
                              className={`rounded px-1.5 py-0.5 text-[10px] ${
                                f.isStaged
                                  ? 'bg-emerald-500/10 text-emerald-400'
                                  : 'bg-amber-500/10 text-amber-400'
                              }`}
                            >
                              {f.isStaged ? 'staged' : 'working'}
                            </span>
                            <span className="rounded bg-white/[0.06] px-1.5 py-0.5 text-[10px] text-zinc-400">
                              {f.changeType}
                            </span>
                          </div>
                        </div>

                        {f.changedSymbols && f.changedSymbols.length > 0 && (
                          <div className="mt-2 flex flex-wrap gap-1">
                            {f.changedSymbols.map((sym) => (
                              <code
                                key={sym}
                                className="rounded border border-white/[0.08] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px] text-zinc-300"
                              >
                                {sym}()
                              </code>
                            ))}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            {selectedDev.plannedFiles.length > 0 && (
              <div>
                <div className="mb-2 font-semibold text-zinc-300">
                  Planned Files ({selectedDev.plannedFiles.length})
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {selectedDev.plannedFiles.map((f) => (
                    <code
                      key={f}
                      className="rounded border border-dashed border-white/[0.12] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                    >
                      {f}
                    </code>
                  ))}
                </div>
              </div>
            )}

            <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
              <div className="mb-2 flex items-center justify-between text-zinc-500">
                <span>Sync with This Branch</span>
                <button
                  type="button"
                  onClick={() => void handleCopyBranchSync(selectedDev.activeBranch)}
                  className="inline-flex items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.04] px-2 py-1 text-zinc-300 hover:bg-white/[0.08] hover:text-white"
                >
                  {copiedBranch ? <Check className="h-3.5 w-3.5 text-emerald-400" /> : <Copy className="h-3.5 w-3.5" />}
                  {copiedBranch ? 'Copied' : 'Copy'}
                </button>
              </div>
              <code className="block overflow-x-auto font-mono text-[11px] text-zinc-300">
                git fetch origin &amp;&amp; git checkout {selectedDev.activeBranch}
              </code>
            </div>
          </div>
        )}
      </SlideOverDrawer>
    </div>
  );
}
