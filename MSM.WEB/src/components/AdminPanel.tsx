import { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  AlertTriangle,
  Check,
  Copy,
  FolderKanban,
  GitPullRequest,
  RefreshCw,
  Search,
  ShieldCheck,
  Users,
  X,
} from 'lucide-react';
import { copyText } from '../lib/clipboard';
import { formatDate, getInitials } from '../lib/format';
import { api, ApiError } from '../lib/api';
import type { AdminOverviewDto } from '../lib/types';
import { CountUp } from './reactbits/CountUp';
import { CustomSelect } from './reactbits/CustomSelect';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface AdminPanelProps {
  token: string;
  currentUserId: string;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

export function AdminPanel({ token, currentUserId, onNotify }: AdminPanelProps) {
  const [overview, setOverview] = useState<AdminOverviewDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [updatingUserId, setUpdatingUserId] = useState<string | null>(null);
  const [searchQuery, setSearchQuery] = useState('');
  const [roleFilter, setRoleFilter] = useState<'all' | 'Admin' | 'Developer'>('all');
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

  async function handleRoleChange(userId: string, nextRole: string) {
    setUpdatingUserId(userId);
    setError(null);
    try {
      const updated = await api.updateUserRole(token, userId, nextRole);
      setOverview((prev) => {
        if (!prev) return prev;
        const users = prev.users.map((u) => (u.id === updated.id ? updated : u));
        return {
          ...prev,
          adminCount: users.filter((u) => u.role === 'Admin').length,
          users,
        };
      });
      onNotify?.(`Updated ${updated.displayName || updated.email} role to '${updated.role}'.`, 'success');
    } catch (err) {
      const msg = err instanceof ApiError ? err.message : 'Failed to update user role.';
      setError(msg);
      onNotify?.(msg, 'error');
    } finally {
      setUpdatingUserId(null);
    }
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
          <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5 xl:col-span-7">
            <div className="h-4 w-40 rounded bg-white/[0.08]" />
            <div className="mt-4 space-y-3">
              {[0, 1, 2, 3].map((i) => (
                <div key={i} className="h-14 rounded-lg bg-white/[0.04]" />
              ))}
            </div>
          </div>
          <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5 xl:col-span-5">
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

  const q = searchQuery.trim().toLowerCase();
  const filteredUsers = overview.users.filter((u) => {
    const matchesSearch =
      !q ||
      u.email.toLowerCase().includes(q) ||
      (u.displayName ?? '').toLowerCase().includes(q);
    const matchesRole = roleFilter === 'all' || u.role === roleFilter;
    return matchesSearch && matchesRole;
  });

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
        </SpotlightCard>

        <SpotlightCard className="p-4">
          <div className="flex items-center justify-between text-xs text-zinc-500">
            <span>System Admins</span>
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
        {/* Users & Global Roles */}
        <div className="min-w-0 xl:col-span-7">
          <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.06] px-5 py-3.5">
              <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
                <ShieldCheck className="h-4 w-4 text-zinc-400" />
                Users &amp; Global Roles ({filteredUsers.length})
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <div className="relative">
                  <Search className="pointer-events-none absolute top-2 left-2.5 h-3.5 w-3.5 text-zinc-500" />
                  <input
                    type="text"
                    value={searchQuery}
                    onChange={(e) => setSearchQuery(e.target.value)}
                    placeholder="Name or email..."
                    className="w-40 rounded-lg border border-white/[0.08] bg-[#09090B] py-1.5 pr-7 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                  />
                  {searchQuery && (
                    <button
                      type="button"
                      onClick={() => setSearchQuery('')}
                      aria-label="Clear search"
                      className="absolute top-1.5 right-2 rounded p-0.5 text-zinc-500 hover:text-zinc-200"
                    >
                      <X className="h-3 w-3" />
                    </button>
                  )}
                </div>

                <CustomSelect
                  size="sm"
                  surface="base"
                  ariaLabel="Role filter"
                  className="w-32"
                  value={roleFilter}
                  onChange={(val) => setRoleFilter(val as 'all' | 'Admin' | 'Developer')}
                  options={[
                    { value: 'all', label: 'All Roles' },
                    { value: 'Admin', label: 'Admin' },
                    { value: 'Developer', label: 'Developer' },
                  ]}
                />

                <button
                  type="button"
                  onClick={() => void loadOverview()}
                  aria-label="Refresh list"
                  className="rounded-lg border border-white/[0.08] bg-[#09090B] p-1.5 text-zinc-400 transition hover:border-white/[0.16] hover:text-zinc-100"
                >
                  <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />
                </button>
              </div>
            </div>

            <div className="divide-y divide-white/[0.06]">
              {filteredUsers.length === 0 ? (
                <div className="p-8 text-center text-xs text-zinc-500">
                  No matching users found.
                </div>
              ) : (
                filteredUsers.map((u) => {
                  const label = u.displayName || u.email;
                  const isSelf = u.id === currentUserId;
                  const isLastAdmin = u.role === 'Admin' && overview.adminCount <= 1;

                  return (
                    <div
                      key={u.id}
                      className="flex flex-wrap items-center justify-between gap-3 px-5 py-3.5 text-xs"
                    >
                      <div className="flex min-w-0 items-center gap-3">
                        <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[11px] font-semibold text-zinc-200">
                          {getInitials(label)}
                        </div>
                        <div className="min-w-0">
                          <div className="flex items-center gap-2">
                            <span className="truncate font-medium text-zinc-100">{label}</span>
                            {isSelf && (
                              <span className="rounded border border-white/[0.10] bg-white/[0.05] px-1.5 py-0.5 text-[10px] text-zinc-300">
                                You
                              </span>
                            )}
                          </div>
                          <div className="mt-0.5 flex flex-wrap items-center gap-x-2 text-[11px] text-zinc-500">
                            <span className="truncate font-mono">{u.email}</span>
                            <span>
                              · {u.projectCount} {u.projectCount === 1 ? 'project' : 'projects'}
                            </span>
                            <span>· Last seen: {formatDate(u.lastSeenAtUtc)}</span>
                          </div>
                        </div>
                      </div>

                      <div className="flex shrink-0 items-center gap-2">
                        <CustomSelect
                          size="sm"
                          surface="base"
                          ariaLabel={`Global role for ${label}`}
                          className="w-36"
                          disabled={updatingUserId === u.id || isLastAdmin}
                          value={u.role}
                          onChange={(val) => void handleRoleChange(u.id, val)}
                          options={[
                            { value: 'Admin', label: 'Admin', description: 'System administrator' },
                            { value: 'Developer', label: 'Developer', description: 'Standard member' },
                          ]}
                        />
                      </div>
                    </div>
                  );
                })
              )}
            </div>
          </div>
        </div>

        {/* All Platform Projects */}
        <div className="min-w-0 xl:col-span-5">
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
                      <span className="shrink-0 tabular-nums rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[11px] text-zinc-300">
                        {p.memberCount} {p.memberCount === 1 ? 'member' : 'members'}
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
