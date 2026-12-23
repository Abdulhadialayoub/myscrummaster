import { useState, type FormEvent } from 'react';
import {
  ArrowRight,
  Bot,
  CheckCircle2,
  FileCode2,
  Flag,
  GitBranch,
  Search,
  ShieldAlert,
  Sparkles,
} from 'lucide-react';
import { api, ApiError } from '../lib/api';
import { playConflictSound, playNotificationSound, playSuccessSound } from '../lib/sound';
import {
  normalizeActivityStatus,
  normalizeOverlapStatus,
  type DeveloperActivitySummaryDto,
  type OverlapCheckResponseDto,
  type UserProfileDto,
} from '../lib/types';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface OverlapTesterPanelProps {
  token: string;
  user: UserProfileDto;
  repositoryName: string;
  developers: DeveloperActivitySummaryDto[];
  onClaimed: () => void;
}

type ActiveDrawer = 'check' | 'claim' | 'detail' | null;

export function OverlapTesterPanel({
  token,
  user,
  repositoryName,
  developers,
  onClaimed,
}: OverlapTesterPanelProps) {
  const [drawer, setDrawer] = useState<ActiveDrawer>(null);
  const [selectedDev, setSelectedDev] = useState<DeveloperActivitySummaryDto | null>(null);

  const [taskDescription, setTaskDescription] = useState('');
  const [plannedFilesText, setPlannedFilesText] = useState('');
  const [branch, setBranch] = useState('feature/new-task');
  const [result, setResult] = useState<OverlapCheckResponseDto | null>(null);
  const [claimMessage, setClaimMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const claimedDevs = developers.filter((d) => Boolean(d.claimedTaskSummary));
  const activeWorkItems = claimedDevs.length > 0 ? claimedDevs : developers;

  function parseFiles(): string[] {
    return plannedFilesText
      .split(/[,\n]/)
      .map((s) => s.trim())
      .filter(Boolean);
  }

  async function handleCheck(e: FormEvent) {
    e.preventDefault();
    if (!repositoryName.trim()) {
      setError('Please create or join a project in the "Projects & Team" tab first.');
      return;
    }
    setError(null);
    setResult(null);
    setLoading(true);
    try {
      const res = await api.checkOverlap(token, {
        requesterEmail: user.email,
        repositoryName: repositoryName.trim(),
        activeBranch: branch,
        taskDescription,
        plannedFiles: parseFiles(),
      });
      setResult(res);
      const normalizedStatus = normalizeOverlapStatus(res.status);
      if (normalizedStatus === 'DirectConflict') {
        playConflictSound();
      } else if (normalizedStatus === 'Related' || normalizedStatus === 'InProgress') {
        playNotificationSound();
      } else {
        playSuccessSound();
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Overlap check failed.');
    } finally {
      setLoading(false);
    }
  }

  async function handleClaim(e: FormEvent) {
    e.preventDefault();
    if (!repositoryName.trim()) {
      setError('Please create or join a project in the "Projects & Team" tab first.');
      return;
    }
    if (!taskDescription.trim()) return;
    setError(null);
    setClaimMessage(null);
    setLoading(true);
    try {
      const claim = await api.claimTask(token, {
        developerEmail: user.email,
        developerName: user.displayName,
        repositoryName: repositoryName.trim(),
        activeBranch: branch,
        summary: taskDescription,
        plannedFiles: parseFiles(),
      });
      setClaimMessage(`Task claimed (${claim.activeBranch}) — ID: ${claim.claimId.slice(0, 8)}`);
      playSuccessSound();
      setTaskDescription('');
      setPlannedFilesText('');
      setDrawer(null);
      onClaimed();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to claim task.');
    } finally {
      setLoading(false);
    }
  }

  async function testAgainstTask(dev: DeveloperActivitySummaryDto) {
    if (!repositoryName.trim()) {
      setError('Please create or join a project in the "Projects & Team" tab first.');
      return;
    }
    const query = dev.claimedTaskSummary || `Working on ${dev.activeBranch}`;
    const files = [...dev.modifiedFiles.map((f) => f.relativePath), ...dev.plannedFiles];
    setTaskDescription(query);
    setPlannedFilesText(files.join(', '));
    setBranch(dev.activeBranch);
    setError(null);
    setDrawer('check');
    setLoading(true);
    try {
      const res = await api.checkOverlap(token, {
        requesterEmail: user.email,
        repositoryName: repositoryName.trim(),
        activeBranch: 'feature/check-test',
        taskDescription: query,
        plannedFiles: files,
      });
      setResult(res);
      const normalizedStatus = normalizeOverlapStatus(res.status);
      if (normalizedStatus === 'DirectConflict') {
        playConflictSound();
      } else if (normalizedStatus === 'Related' || normalizedStatus === 'InProgress') {
        playNotificationSound();
      } else {
        playSuccessSound();
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Overlap check failed.');
    } finally {
      setLoading(false);
    }
  }

  const statusLabel = result ? normalizeOverlapStatus(result.status) : null;

  return (
    <div className="space-y-6">
      {/* Agent-First Banner */}
      <SpotlightCard className="p-5">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-start gap-3">
            <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-300">
              <Bot className="h-4 w-4" />
            </div>
            <div>
              <div className="text-sm font-medium text-zinc-100">
                Automated AI Agent Task &amp; Overlap Flow
              </div>
              <p className="mt-1 max-w-2xl text-xs leading-relaxed text-zinc-400">
                You rarely need to fill this in manually: when a developer assigns a task in Antigravity,
                Cursor, or Claude, the agent automatically calls{' '}
                <code className="font-mono text-zinc-200">brain_check_overlap</code> and{' '}
                <code className="font-mono text-zinc-200">brain_claim_task</code> to report tasks here.
              </p>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => {
                setError(null);
                setResult(null);
                setDrawer('check');
              }}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
            >
              <Search className="h-3.5 w-3.5 text-zinc-400" />
              Manual Overlap Check
            </button>
            <button
              type="button"
              onClick={() => {
                setError(null);
                setDrawer('claim');
              }}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <Flag className="h-3.5 w-3.5" />
              Claim Task Manually
            </button>
          </div>
        </div>
      </SpotlightCard>

      {claimMessage && (
        <div className="rounded-lg border border-emerald-500/25 bg-emerald-500/[0.08] px-4 py-2.5 text-xs text-emerald-400">
          {claimMessage}
        </div>
      )}

      {/* Live Claimed Tasks */}
      {activeWorkItems.length === 0 ? (
        <SpotlightCard className="p-6">
          <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
            <Sparkles className="h-4 w-4 text-zinc-400" />
            How the AI Agent MCP Flow Works
          </div>
          <div className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {[
              { step: '01 · Prompt', text: 'A developer assigns a task to the AI agent inside the IDE.' },
              { step: '02 · Overlap Check', text: 'The agent calls brain_check_overlap first.' },
              { step: '03 · Task Claim', text: 'If clear, it announces the work via brain_claim_task.' },
              { step: '04 · Live Visibility', text: 'All claimed tasks appear here as live cards.' },
            ].map((item) => (
              <div
                key={item.step}
                className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3.5 text-xs"
              >
                <div className="font-mono font-medium text-zinc-200">{item.step}</div>
                <p className="mt-1 text-zinc-500">{item.text}</p>
              </div>
            ))}
          </div>
        </SpotlightCard>
      ) : (
        <div className="space-y-3">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span className="font-medium text-zinc-300">
              {claimedDevs.length > 0
                ? `Claimed Active Tasks (${claimedDevs.length})`
                : `Active Team Work (${activeWorkItems.length})`}
            </span>
            <span>Click a card for details</span>
          </div>

          <div className="grid gap-4 md:grid-cols-2">
            {activeWorkItems.map((dev) => {
              const displayName = dev.developerName || dev.developerEmail;
              const status = normalizeActivityStatus(dev.status);
              const fileCount = dev.modifiedFiles.length + dev.plannedFiles.length;
              const dotClass =
                status === 'Active'
                  ? 'bg-emerald-400'
                  : status === 'Idle'
                    ? 'bg-amber-400'
                    : 'bg-zinc-600';

              return (
                <SpotlightCard
                  key={`${dev.repositoryName}:${dev.developerEmail}`}
                  onClick={() => {
                    setSelectedDev(dev);
                    setDrawer('detail');
                  }}
                  className="cursor-pointer p-5"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <div className="text-sm font-medium text-zinc-100">
                        {dev.claimedTaskSummary || `Active development on ${dev.activeBranch}`}
                      </div>
                      <div className="mt-1 text-xs text-zinc-500">
                        {displayName} · <span className="font-mono text-zinc-300">{dev.activeBranch}</span>
                      </div>
                    </div>
                    <span className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 text-[11px] font-medium text-zinc-300">
                      <span className={`h-1.5 w-1.5 rounded-full ${dotClass}`} />
                      {status}
                    </span>
                  </div>

                  <div className="mt-4 flex items-center justify-between text-xs text-zinc-500">
                    <span className="inline-flex items-center gap-1.5">
                      <FileCode2 className="h-3.5 w-3.5" />
                      {fileCount} related {fileCount === 1 ? 'file' : 'files'}
                    </span>
                    <span className="inline-flex items-center gap-1 text-zinc-300">
                      Details &amp; Test <ArrowRight className="h-3 w-3" />
                    </span>
                  </div>
                </SpotlightCard>
              );
            })}
          </div>
        </div>
      )}

      {/* Drawer: Task Detail */}
      <SlideOverDrawer
        open={drawer === 'detail' && selectedDev !== null}
        title={selectedDev?.claimedTaskSummary || 'Active Developer Task'}
        subtitle={
          selectedDev
            ? `${selectedDev.developerName || selectedDev.developerEmail} · ${selectedDev.activeBranch}`
            : undefined
        }
        onClose={() => setDrawer(null)}
      >
        {selectedDev && (
          <div className="space-y-4 text-xs">
            <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3.5">
              <div className="flex items-center gap-2 font-mono text-zinc-200">
                <GitBranch className="h-3.5 w-3.5 text-zinc-500" />
                {selectedDev.activeBranch}
              </div>
              <div className="mt-1.5 text-zinc-500">
                Last Heartbeat: {new Date(selectedDev.lastHeartbeatUtc).toLocaleString('en-US')}
              </div>
            </div>

            {selectedDev.plannedFiles.length > 0 && (
              <div>
                <div className="mb-1.5 font-medium text-zinc-300">Planned Files</div>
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

            {selectedDev.modifiedFiles.length > 0 && (
              <div>
                <div className="mb-1.5 font-medium text-zinc-300">Modified Files</div>
                <div className="flex flex-wrap gap-1.5">
                  {selectedDev.modifiedFiles.map((f) => (
                    <code
                      key={f.relativePath}
                      className="rounded border border-white/[0.07] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                    >
                      {f.relativePath}
                    </code>
                  ))}
                </div>
              </div>
            )}

            <button
              type="button"
              onClick={() => void testAgainstTask(selectedDev)}
              className="inline-flex w-full items-center justify-center gap-2 rounded-lg bg-zinc-100 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <ShieldAlert className="h-4 w-4" />
              Test Overlap Against This Task
            </button>
          </div>
        )}
      </SlideOverDrawer>

      {/* Drawer: Manual Overlap Check */}
      <SlideOverDrawer
        open={drawer === 'check'}
        title="Manual Overlap Check"
        subtitle="Simulate the brain_check_overlap tool called by AI agents."
        onClose={() => setDrawer(null)}
      >
        <div className="space-y-5">
          <form onSubmit={handleCheck} className="space-y-4">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-zinc-300">Task Description</label>
              <textarea
                required
                rows={3}
                value={taskDescription}
                onChange={(e) => setTaskDescription(e.target.value)}
                placeholder="e.g., Implement user login and JWT authentication service"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-medium text-zinc-300">
                Planned Files (comma or newline separated)
              </label>
              <input
                type="text"
                value={plannedFilesText}
                onChange={(e) => setPlannedFilesText(e.target.value)}
                placeholder="Services/AuthService.cs"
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
              disabled={loading}
              className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
            >
              {loading ? 'Analyzing...' : 'Check Overlap'}
            </button>
          </form>

          {result && (
            <div className="space-y-3 border-t border-white/[0.06] pt-4">
              <div className="flex items-center justify-between">
                <span
                  className={`inline-flex items-center gap-1.5 rounded-full border px-3 py-1 text-xs font-medium ${
                    statusLabel === 'Clear'
                      ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-400'
                      : statusLabel === 'DirectConflict'
                        ? 'border-red-500/25 bg-red-500/[0.08] text-red-400'
                        : 'border-amber-500/20 bg-amber-500/10 text-amber-400'
                  }`}
                >
                  {statusLabel === 'Clear' && <CheckCircle2 className="h-3.5 w-3.5" />}
                  {statusLabel}
                </span>
                <span className="tabular-nums text-xs text-zinc-500">
                  {result.matches.length} {result.matches.length === 1 ? 'match' : 'matches'}
                </span>
              </div>

              <p className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 text-xs leading-relaxed text-zinc-300">
                {result.recommendation}
              </p>

              {result.matches.map((m) => (
                <div
                  key={`${m.developerEmail}:${m.branch}`}
                  className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 text-xs"
                >
                  <div className="flex items-center justify-between font-medium text-zinc-100">
                    <span>{m.developerName || m.developerEmail}</span>
                    <span className="tabular-nums text-zinc-300">
                      Score: {(m.confidenceScore * 100).toFixed(0)}%
                    </span>
                  </div>
                  <div className="mt-1 font-mono text-zinc-500">Branch: {m.branch}</div>
                  {m.matchedFiles.length > 0 && (
                    <div className="mt-2 flex flex-wrap gap-1">
                      {m.matchedFiles.map((f) => (
                        <code
                          key={f}
                          className="rounded border border-amber-500/20 bg-amber-500/[0.06] px-1.5 py-0.5 font-mono text-[11px] text-amber-300"
                        >
                          {f}
                        </code>
                      ))}
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}
        </div>
      </SlideOverDrawer>

      {/* Drawer: Manual Claim Task */}
      <SlideOverDrawer
        open={drawer === 'claim'}
        title="Claim Task Manually"
        subtitle="Announce your task directly to the team instead of via an AI agent."
        onClose={() => setDrawer(null)}
      >
        <form onSubmit={handleClaim} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Task Summary</label>
            <textarea
              required
              rows={3}
              value={taskDescription}
              onChange={(e) => setTaskDescription(e.target.value)}
              placeholder="e.g., Building the order cancellation service and unit tests"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Target Branch</label>
            <input
              type="text"
              value={branch}
              onChange={(e) => setBranch(e.target.value)}
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 focus:border-zinc-500 focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Planned Files (comma or newline separated)
            </label>
            <input
              type="text"
              value={plannedFilesText}
              onChange={(e) => setPlannedFilesText(e.target.value)}
              placeholder="Services/OrderService.cs"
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
            disabled={loading}
            className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
          >
            {loading ? 'Saving...' : 'Claim Task'}
          </button>
        </form>
      </SlideOverDrawer>
    </div>
  );
}
