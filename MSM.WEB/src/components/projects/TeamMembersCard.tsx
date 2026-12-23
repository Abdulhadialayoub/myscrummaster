import { useState } from 'react';
import { Search, Trash2, UserPlus, Users, X } from 'lucide-react';
import { getInitials } from '../../lib/format';
import type { ProjectDetailDto } from '../../lib/types';

interface TeamMembersCardProps {
  detail: ProjectDetailDto;
  canManage: boolean;
  onAddMember: () => void;
  /** Reports its own errors; resolves when the request is finished. */
  onRemoveMember: (memberId: string) => Promise<void>;
}

export function TeamMembersCard({ detail, canManage, onAddMember, onRemoveMember }: TeamMembersCardProps) {
  const [search, setSearch] = useState('');
  const [confirmRemoveId, setConfirmRemoveId] = useState<string | null>(null);
  const [removingId, setRemovingId] = useState<string | null>(null);

  const query = search.trim().toLowerCase();
  const filteredMembers = detail.members.filter(
    (m) =>
      !query ||
      m.email.toLowerCase().includes(query) ||
      (m.displayName ?? '').toLowerCase().includes(query) ||
      m.role.toLowerCase().includes(query)
  );

  async function handleRemove(memberId: string) {
    setRemovingId(memberId);
    await onRemoveMember(memberId);
    setRemovingId(null);
  }

  return (
    <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.06] px-5 py-3.5">
        <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
          <Users className="h-4 w-4 text-zinc-400" />
          Project Team ({detail.members.length})
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {detail.members.length > 3 && (
            <div className="relative">
              <Search className="pointer-events-none absolute top-2 left-2.5 h-3.5 w-3.5 text-zinc-500" />
              <input
                type="text"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Search members..."
                className="w-40 rounded-lg border border-white/[0.08] bg-[#09090B] py-1.5 pr-7 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              {search && (
                <button
                  type="button"
                  onClick={() => setSearch('')}
                  aria-label="Clear member search"
                  className="absolute top-1.5 right-2 rounded p-0.5 text-zinc-500 hover:text-zinc-200"
                >
                  <X className="h-3 w-3" />
                </button>
              )}
            </div>
          )}

          {canManage && (
            <button
              type="button"
              onClick={onAddMember}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1.5 text-xs font-medium text-zinc-100 transition hover:border-white/[0.18] hover:bg-white/[0.08]"
            >
              <UserPlus className="h-3.5 w-3.5" />
              Add Member
            </button>
          )}
        </div>
      </div>

      <div className="divide-y divide-white/[0.06]">
        {filteredMembers.length === 0 ? (
          <div className="p-6 text-center text-xs text-zinc-500">
            No members match your search.
          </div>
        ) : (
          filteredMembers.map((m) => {
            const label = m.displayName || m.email;
            const isActive = m.status === 'Active';
            return (
              <div
                key={m.id}
                className="flex flex-wrap items-center justify-between gap-3 px-5 py-3.5 text-xs"
              >
                <div className="flex min-w-0 items-center gap-3">
                  <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[11px] font-semibold text-zinc-200">
                    {getInitials(label)}
                  </div>
                  <div className="min-w-0">
                    <div className="truncate font-medium text-zinc-100">{label}</div>
                    <div className="truncate font-mono text-[11px] text-zinc-500">{m.email}</div>
                  </div>
                </div>

                <div className="flex items-center gap-2">
                  <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[11px] font-medium text-zinc-300">
                    {m.role}
                  </span>
                  <span
                    className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] font-medium ${
                      isActive
                        ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-400'
                        : 'border-amber-500/20 bg-amber-500/10 text-amber-400'
                    }`}
                  >
                    <span
                      className={`h-1.5 w-1.5 rounded-full ${
                        isActive ? 'bg-emerald-400' : 'bg-amber-400'
                      }`}
                    />
                    {isActive ? 'Active' : 'Pending Invite'}
                  </span>
                  {canManage &&
                    m.role !== 'Owner' &&
                    (confirmRemoveId === m.id ? (
                      <div className="inline-flex items-center gap-1.5">
                        <button
                          type="button"
                          disabled={removingId === m.id}
                          onClick={() => void handleRemove(m.id)}
                          className="rounded-md border border-red-500/30 bg-red-500/15 px-2.5 py-1 text-[11px] font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
                        >
                          {removingId === m.id ? 'Removing...' : 'Remove'}
                        </button>
                        <button
                          type="button"
                          disabled={removingId === m.id}
                          onClick={() => setConfirmRemoveId(null)}
                          className="rounded-md border border-white/[0.08] bg-white/[0.03] px-2 py-1 text-[11px] text-zinc-400 transition hover:text-zinc-100"
                        >
                          Cancel
                        </button>
                      </div>
                    ) : (
                      <button
                        type="button"
                        onClick={() => setConfirmRemoveId(m.id)}
                        className="rounded-md p-1.5 text-zinc-500 transition hover:bg-red-500/10 hover:text-red-400"
                        title="Remove Member"
                        aria-label={`Remove ${label}`}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    ))}
                </div>
              </div>
            );
          })
        )}
      </div>

      <div className="border-t border-white/[0.06] bg-[#0C0C0E] px-5 py-2.5 text-[11px] text-zinc-500">
        Tip: Teammates can join directly with invite code{' '}
        <code className="font-mono text-zinc-300">{detail.inviteCode}</code>. Pre-adding
        an email only sets that person&apos;s role; they still need the code.
      </div>
    </div>
  );
}
