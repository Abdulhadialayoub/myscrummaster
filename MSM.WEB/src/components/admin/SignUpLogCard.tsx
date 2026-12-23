import { useState } from 'react';
import { UserPlus } from 'lucide-react';
import { formatDate } from '../../lib/format';
import type { AdminUserSummaryDto } from '../../lib/types';

const STEP = 10;

/** Accounts by creation date, newest first, with the running total for each day. Deleted accounts are not included. */
export function SignUpLogCard({ users }: { users: AdminUserSummaryDto[] }) {
  const [limit, setLimit] = useState(STEP);

  const newestFirst = [...users].sort((a, b) => Date.parse(b.createdAtUtc) - Date.parse(a.createdAtUtc));
  const days = new Map<string, { added: number; total: number }>();
  newestFirst.forEach((u, newer) => {
    const date = formatDate(u.createdAtUtc);
    const day = days.get(date) ?? { added: 0, total: users.length - newer };
    day.added += 1;
    days.set(date, day);
  });
  const visible = newestFirst.slice(0, limit);

  return (
    <section
      aria-label="Sign-up Log"
      className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113] text-xs"
    >
      <h2 className="flex items-center gap-2 border-b border-white/[0.06] px-5 py-3.5 text-sm font-medium text-zinc-100">
        <UserPlus className="h-4 w-4 text-zinc-400" />
        Sign-up Log
      </h2>

      {[...days].map(([date, { added, total }]) => {
        const entries = visible.filter((u) => formatDate(u.createdAtUtc) === date);
        if (entries.length === 0) return null;
        return (
          <div key={date} className="border-b border-white/[0.06] px-5 py-3 last:border-b-0">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="font-medium text-zinc-200">{date}</h3>
              <span className="tabular-nums text-[11px] text-zinc-400">
                {added} new · {total} total
              </span>
            </div>
            <ul className="mt-2 space-y-1.5">
              {entries.map((u) => (
                <li key={u.id} className="flex items-center justify-between gap-3 text-zinc-500">
                  <span className="min-w-0 truncate" title={u.email}>
                    <span className="text-zinc-300">{u.displayName || u.email}</span> account created
                  </span>
                  <time dateTime={u.createdAtUtc} className="shrink-0 tabular-nums text-[11px]">
                    {new Date(u.createdAtUtc).toLocaleTimeString('en-US', {
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                  </time>
                </li>
              ))}
            </ul>
          </div>
        );
      })}

      {limit < users.length && (
        <button
          type="button"
          onClick={() => setLimit(limit + STEP)}
          className="w-full border-t border-white/[0.06] px-5 py-2.5 text-zinc-400 transition hover:bg-white/[0.03] hover:text-zinc-100"
        >
          Show Older
        </button>
      )}
    </section>
  );
}
