import { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  AlertTriangle,
  Check,
  Copy,
  FolderKanban,
  GitPullRequest,
  ShieldCheck,
  Trash2,
  Users,
} from 'lucide-react';
import { copyText } from '../lib/clipboard';
import { api, ApiError } from '../lib/api';
import type { AdminOverviewDto, NotifyFn } from '../lib/types';
import { ActivityRetentionCard } from './admin/ActivityRetentionCard';
import { AdminUsersCard } from './admin/AdminUsersCard';
import { ConfirmButtons } from './admin/ConfirmButtons';
import { SignUpLogCard } from './admin/SignUpLogCard';
import { CountUp } from './reactbits/CountUp';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface AdminPanelProps {
  token: string;
  currentUserId: string;
  onNotify?: NotifyFn;
}

export function AdminPanel({ token, currentUserId, onNotify }: AdminPanelProps) {
  const [overview, setOverview] = useState<AdminOverviewDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [confirmProjectId, setConfirmProjectId] = useState<string | null>(null);
  const [deleting, setDeleting] = useState(false);
  const [copiedCode, setCopiedCode] = useState<string | null>(null);

  const loadOverview = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await api.getAdminOverview(token);
      setOverview(data);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to load system data.');
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    void loadOverview();
  }, [loadOverview]);

  async function runChange(action: () => Promise<unknown>, successMessage: string) {
    try {
      await action();
      onNotify?.(successMessage, 'success');
      await loadOverview();
    } catch (err) {
      onNotify?.(err instanceof ApiError ? err.message : 'The change could not be saved.', 'error');
    }
  }

  async function handleDeleteProject(projectId: string, name: string) {
    setDeleting(true);
    await runChange(() => api.deleteProject(token, projectId), `Project '${name}' was deleted.`);
    setDeleting(false);
    setConfirmProjectId(null);
  }

  async function handleCopyInvite(code: string) {
    try {
      await copyText(code);
      setCopiedCode(code);
      onNotify?.('Invite code copied.', 'success');
      setTimeout(() => setCopiedCode(null), 1800);
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  if (loading && !overview) {
    return (
      <div className="space-y-5" aria-busy="true" aria-label="Loading system administration">
        <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
          {[0, 1, 2, 3].map((i) => (
            <div key={i} className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-4">
              <div className="h-3 w-24 rounded bg-white/[0.07]" />
              <div className="mt-3 h-7 w-12 rounded bg-white/[0.09]" />
            </div>
          ))}
        </div>

        <div className="grid gap-5 xl:grid-cols-12">
          <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5 xl:col-span-8">
            <div className="h-4 w-40 rounded bg-white/[0.08]" />
            <div className="mt-4 space-y-3">
              {[0, 1, 2, 3].map((i) => (
                <div key={i} className="h-14 rounded-lg bg-white/[0.04]" />
              ))}
            </div>
          </div>
          <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5 xl:col-span-4">
            <div className="h-4 w-32 rounded bg-white/[0.08]" />
            <div className="mt-4 space-y-3">
              {[0, 1, 2].map((i) => (
                <div key={i} className="h-16 rounded-lg bg-white/[0.04]" />
              ))}
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (!overview && error) {
    return (
      <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-6 text-xs text-red-300">
        <div className="flex items-center gap-2 font-medium">
          <AlertTriangle className="h-4 w-4 text-red-400" />
          {error}
        </div>
        <button
          type="button"
          onClick={() => void loadOverview()}
          className="mt-3 rounded-lg border border-red-500/30 bg-red-500/10 px-3 py-1.5 font-medium text-red-200 transition hover:bg-red-500/20"
        >
          Try Again
        </button>
      </div>
    );
  }

  if (!overview) return null;

  const weekAgo = Date.now() - 7 * 24 * 60 * 60 * 1000;
  const seenThisWeek = overview.users.filter((u) => Date.parse(u.lastSeenAtUtc) >= weekAgo).length;
  const disabledCount = overview.users.filter((u) => u.disabledAtUtc).length;

  return (
    <div className="space-y-5">
      {/* KPI Row */}
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        <SpotlightCard className="p-4">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>Total Users</span>
            <Users className="h-3.5 w-3.5 text-zinc-400" />
          </div>
          <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
            <CountUp value={overview.totalUsers} />
          </div>
          <div className="mt-1 text-[11px] text-zinc-500">
            {seenThisWeek} seen in the last 7 days · {disabledCount} disabled
          </div>
        </SpotlightCard>

        <SpotlightCard className="p-4">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>Super Admins</span>
            <ShieldCheck className="h-3.5 w-3.5 text-emerald-400" />
          </div>
          <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
            <CountUp value={overview.adminCount} />
          </div>
        </SpotlightCard>

        <SpotlightCard className="p-4">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>Total Projects</span>
            <FolderKanban className="h-3.5 w-3.5 text-zinc-400" />
          </div>
          <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
            <CountUp value={overview.totalProjects} />
          </div>
        </SpotlightCard>

        <SpotlightCard className="p-4">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>Live Signals</span>
            <Activity className="h-3.5 w-3.5 text-emerald-400" />
          </div>
          <div className="mt-1.5 tabular-nums text-2xl font-semibold tracking-tight text-zinc-100">
            <CountUp value={overview.activeLiveDevelopers} />
          </div>
        </SpotlightCard>
      </div>

      {error && (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-red-500/25 bg-red-500/[0.07] px-4 py-3 text-xs text-red-300">
          <span>{error}</span>
          <button
            type="button"
            onClick={() => void loadOverview()}
            className="rounded-md border border-red-500/30 bg-red-500/10 px-2.5 py-1 font-medium text-red-200 hover:bg-red-500/20"
          >
            Refresh
          </button>
        </div>
      )}

      <div className="grid gap-5 xl:grid-cols-12">
        <div className="min-w-0 space-y-3 xl:col-span-8">
          <AdminUsersCard
            token={token}
            currentUserId={currentUserId}
            users={overview.users}
            loading={loading}
            onReload={() => void loadOverview()}
            onRun={runChange}
            onNotify={onNotify}
          />
          <p className="px-1 text-[11px] leading-relaxed text-zinc-500">
            Super Admins manage accounts and the platform; they do not work in projects. Inside a
            project, its Owner and Maintainers add and remove members.
          </p>
        </div>

        <div className="min-w-0 space-y-5 xl:col-span-4">
          <SignUpLogCard users={overview.users} />
          <ActivityRetentionCard token={token} onNotify={onNotify} />

          {/* All Platform Projects */}
          <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
            <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] px-5 py-3.5">
              <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
                <FolderKanban className="h-4 w-4 text-zinc-400" />
                Platform Projects ({overview.projects.length})
              </div>
            </div>

            {overview.projects.length === 0 ? (
              <div className="p-8 text-center text-xs text-zinc-500">
                No projects registered yet.
              </div>
            ) : (
              <div className="divide-y divide-white/[0.06]">
                {overview.projects.map((p) => (
                  <div key={p.id} className="space-y-2 px-5 py-3.5 text-xs">
                    <div className="flex items-center justify-between gap-2">
                      <span className="truncate text-sm font-medium text-zinc-100">{p.name}</span>
                      <span className="flex shrink-0 items-center gap-1.5">
                        <span className="tabular-nums rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[11px] text-zinc-300">
                          {p.memberCount} {p.memberCount === 1 ? 'member' : 'members'}
                        </span>
                        <button
                          type="button"
                          title="Delete Project"
                          aria-label={`Delete project ${p.name}`}
                          onClick={() => setConfirmProjectId(p.id)}
                          className="rounded-md p-1.5 text-zinc-500 transition hover:bg-red-500/10 hover:text-red-400"
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                        </button>
                      </span>
                    </div>

                    <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-zinc-500">
                      <div className="flex min-w-0 items-center gap-2">
                        <code className="truncate rounded border border-white/[0.07] bg-[#09090B] px-1.5 py-0.5 font-mono text-zinc-300">
                          {p.repositoryName}
                        </code>
                        <span
                          className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] ${
                            p.devOpsConfigured
                              ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-400'
                              : 'border-white/[0.07] bg-[#09090B] text-zinc-500'
                          }`}
                        >
                          <GitPullRequest className="h-2.5 w-2.5" />
                          {p.devOpsConfigured ? 'DevOps Connected' : 'No DevOps'}
                        </span>
                      </div>

                      <button
                        type="button"
                        onClick={() => void handleCopyInvite(p.inviteCode)}
                        className="inline-flex shrink-0 items-center gap-1 rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-[10px] text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
                        title="Copy invite code"
                      >
                        {copiedCode === p.inviteCode ? (
                          <Check className="h-3 w-3 text-emerald-400" />
                        ) : (
                          <Copy className="h-3 w-3 text-zinc-400" />
                        )}
                        {p.inviteCode}
                      </button>
                    </div>
                    {confirmProjectId === p.id && (
                      <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-red-500/20 bg-red-500/[0.05] px-3 py-2.5">
                        <p className="min-w-0 flex-1 basis-48 text-zinc-300">
                          Delete &apos;{p.name}&apos; with its plan, team and activity for everyone?
                          This cannot be undone.
                        </p>
                        <ConfirmButtons
                          label="Delete Project"
                          busy={deleting}
                          onConfirm={() => void handleDeleteProject(p.id, p.name)}
                          onCancel={() => setConfirmProjectId(null)}
                        />
                      </div>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
