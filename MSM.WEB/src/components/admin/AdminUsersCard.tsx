import { useState } from 'react';
import { RefreshCw, Search, ShieldCheck, Trash2, UserPlus, X } from 'lucide-react';
import { api } from '../../lib/api';
import { formatDate, getInitials } from '../../lib/format';
import { roleLabel } from '../../lib/roles';
import type { AdminUserSummaryDto, NotifyFn } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { AddUserForm } from './AddUserForm';
import { ConfirmButtons } from './ConfirmButtons';
import { ROLE_OPTIONS } from './roleOptions';

const PAGE_SIZE = 10;

interface AdminUsersCardProps {
  token: string;
  currentUserId: string;
  users: AdminUserSummaryDto[];
  loading: boolean;
  onReload: () => void;
  /** Runs a change, reloads the lists, and reports the result. */
  onRun: (action: () => Promise<unknown>, successMessage: string) => Promise<void>;
  onNotify?: NotifyFn;
}

export function AdminUsersCard({
  token,
  currentUserId,
  users,
  loading,
  onReload,
  onRun,
  onNotify,
}: AdminUsersCardProps) {
  const [search, setSearch] = useState('');
  const [role, setRole] = useState('all');
  const [status, setStatus] = useState('all');
  const [page, setPage] = useState(1);
  const [adding, setAdding] = useState(false);
  const [confirming, setConfirming] = useState<{ id: string; action: 'disable' | 'delete' } | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  // shortcut: every user is loaded and paged here, move paging to the server past a few thousand users.
  const query = search.trim().toLowerCase();
  const matches = users.filter(
    (u) =>
      (!query ||
        u.email.toLowerCase().includes(query) ||
        (u.displayName ?? '').toLowerCase().includes(query)) &&
      (role === 'all' || u.role === role) &&
      (status === 'all' || Boolean(u.disabledAtUtc) === (status === 'disabled'))
  );
  const pageCount = Math.max(1, Math.ceil(matches.length / PAGE_SIZE));
  const currentPage = Math.min(page, pageCount);
  const start = (currentPage - 1) * PAGE_SIZE;
  const visible = matches.slice(start, start + PAGE_SIZE);

  async function run(userId: string, action: () => Promise<unknown>, message: string) {
    setBusyId(userId);
    await onRun(action, message);
    setBusyId(null);
    setConfirming(null);
  }

  return (
    <div className="rounded-xl border border-white/[0.08] bg-[#111113]">
      <div className="space-y-3 border-b border-white/[0.06] px-5 py-3.5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="flex items-center gap-2 text-sm font-medium text-zinc-100">
            <ShieldCheck className="h-4 w-4 text-zinc-400" />
            Users ({users.length})
          </h2>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={onReload}
              aria-label="Refresh list"
              className="rounded-lg border border-white/[0.08] bg-[#09090B] p-1.5 text-zinc-400 transition hover:border-white/[0.16] hover:text-zinc-100"
            >
              <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />
            </button>
            {!adding && (
              <button
                type="button"
                onClick={() => setAdding(true)}
                className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                <UserPlus className="h-3.5 w-3.5" />
                Add User
              </button>
            )}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <div className="relative min-w-40 flex-1">
            <Search className="pointer-events-none absolute top-2 left-2.5 h-3.5 w-3.5 text-zinc-500" />
            <input
              type="text"
              aria-label="Search users"
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              placeholder="Name or email..."
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-1.5 pr-7 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
            {search && (
              <button
                type="button"
                onClick={() => setSearch('')}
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
            value={role}
            onChange={(value) => {
              setRole(value);
              setPage(1);
            }}
            options={[{ value: 'all', label: 'All Roles' }, ...ROLE_OPTIONS.map(({ value, label }) => ({ value, label }))]}
          />
          <CustomSelect
            size="sm"
            surface="base"
            ariaLabel="Status filter"
            className="w-32"
            value={status}
            onChange={(value) => {
              setStatus(value);
              setPage(1);
            }}
            options={[
              { value: 'all', label: 'All Statuses' },
              { value: 'active', label: 'Active' },
              { value: 'disabled', label: 'Disabled' },
            ]}
          />
        </div>
      </div>

      {adding && (
        <AddUserForm
          token={token}
          onCreated={onReload}
          onClose={() => setAdding(false)}
          onNotify={onNotify}
        />
      )}

      <div className="divide-y divide-white/[0.06]">
        {visible.length === 0 && (
          <div className="p-8 text-center text-xs text-zinc-500">No users match these filters.</div>
        )}
        {visible.map((u) => {
          const label = u.displayName || u.email;
          const isSelf = u.id === currentUserId;
          const disabled = Boolean(u.disabledAtUtc);
          const busy = busyId === u.id;
          const confirm = confirming?.id === u.id ? confirming.action : null;

          return (
            <div key={u.id} className="px-5 py-3.5 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className={`flex min-w-0 items-center gap-3 ${disabled ? 'opacity-60' : ''}`}>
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
                      {disabled && (
                        <span className="rounded border border-red-500/25 bg-red-500/10 px-1.5 py-0.5 text-[10px] text-red-300">
                          Disabled
                        </span>
                      )}
                    </div>
                    <div className="mt-0.5 flex flex-wrap items-center gap-x-2 text-[11px] text-zinc-500">
                      <span className="max-w-full truncate font-mono">{u.email}</span>
                      <span>
                        · {u.projectCount} {u.projectCount === 1 ? 'project' : 'projects'}
                      </span>
                      <span>· Last seen: {formatDate(u.lastSeenAtUtc)}</span>
                    </div>
                  </div>
                </div>

                {isSelf ? (
                  <span className="text-[11px] text-zinc-400">{roleLabel(u.role)}</span>
                ) : (
                  !confirm && (
                    <div className="flex shrink-0 items-center gap-2">
                      <CustomSelect
                        size="sm"
                        surface="base"
                        ariaLabel={`Global role for ${label}`}
                        className="w-36"
                        disabled={busy}
                        value={u.role}
                        onChange={(next) =>
                          void run(
                            u.id,
                            () => api.updateUserRole(token, u.id, next),
                            `${label} is now ${roleLabel(next)}.`
                          )
                        }
                        options={ROLE_OPTIONS}
                      />
                      <button
                        type="button"
                        disabled={busy}
                        aria-label={`${disabled ? 'Enable' : 'Disable'} ${label}`}
                        onClick={() =>
                          disabled
                            ? void run(
                                u.id,
                                () => api.setUserDisabled(token, u.id, false),
                                `${label} can sign in again.`
                              )
                            : setConfirming({ id: u.id, action: 'disable' })
                        }
                        className="rounded-md border border-white/[0.08] bg-white/[0.03] px-2.5 py-1.5 text-[11px] text-zinc-300 transition hover:border-white/[0.16] hover:text-white disabled:opacity-50"
                      >
                        {disabled ? 'Enable' : 'Disable'}
                      </button>
                      <button
                        type="button"
                        disabled={busy}
                        title="Delete User"
                        aria-label={`Delete ${label}`}
                        onClick={() => setConfirming({ id: u.id, action: 'delete' })}
                        className="rounded-md p-1.5 text-zinc-500 transition hover:bg-red-500/10 hover:text-red-400 disabled:opacity-50"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  )
                )}
              </div>

              {confirm && (
                <div className="mt-3 flex flex-wrap items-center justify-between gap-3 rounded-lg border border-red-500/20 bg-red-500/[0.05] px-3 py-2.5">
                  <p className="min-w-0 flex-1 basis-60 text-zinc-300">
                    {confirm === 'disable'
                      ? `Disable ${label}? They are signed out at once and cannot sign in or use access tokens until you enable them.`
                      : `Delete ${label}? This cannot be undone. They could sign up again with this email; to block them, disable the account instead.`}
                  </p>
                  <ConfirmButtons
                    label={confirm === 'disable' ? 'Disable User' : 'Delete User'}
                    busy={busy}
                    onCancel={() => setConfirming(null)}
                    onConfirm={() =>
                      void run(
                        u.id,
                        () =>
                          confirm === 'disable'
                            ? api.setUserDisabled(token, u.id, true)
                            : api.deleteUser(token, u.id),
                        confirm === 'disable' ? `${label} is disabled.` : `${label} was deleted.`
                      )
                    }
                  />
                </div>
              )}
            </div>
          );
        })}
      </div>

      {matches.length > 0 && (
        <nav
          aria-label="User pages"
          className="flex flex-wrap items-center justify-between gap-2 border-t border-white/[0.06] px-5 py-2.5 text-[11px] text-zinc-500"
        >
          <span className="tabular-nums">
            Showing {start + 1}–{start + visible.length} of {matches.length}{' '}
            {matches.length === 1 ? 'user' : 'users'}
          </span>
          {pageCount > 1 && (
            <div className="flex items-center gap-2">
              <button
                type="button"
                disabled={currentPage === 1}
                onClick={() => setPage(currentPage - 1)}
                className="rounded-md border border-white/[0.08] px-2.5 py-1.5 text-zinc-300 transition hover:border-white/[0.16] disabled:opacity-40"
              >
                Previous
              </button>
              <span className="tabular-nums">
                Page {currentPage} of {pageCount}
              </span>
              <button
                type="button"
                disabled={currentPage === pageCount}
                onClick={() => setPage(currentPage + 1)}
                className="rounded-md border border-white/[0.08] px-2.5 py-1.5 text-zinc-300 transition hover:border-white/[0.16] disabled:opacity-40"
              >
                Next
              </button>
            </div>
          )}
        </nav>
      )}
    </div>
  );
}
