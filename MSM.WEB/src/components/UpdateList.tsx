import { formatDate } from '../lib/format';
import type { ChangeKind, ProductUpdate } from '../lib/updates';
import { SpotlightCard } from './reactbits/SpotlightCard';

const KINDS: { kind: ChangeKind; dot: string }[] = [
  { kind: 'New', dot: 'bg-emerald-400' },
  { kind: 'Improved', dot: 'bg-zinc-400' },
  { kind: 'Fixed', dot: 'bg-amber-400' },
];

/** Product updates, each with one column for what is new, improved, and fixed. */
export function UpdateList({ updates }: { updates: ProductUpdate[] }) {
  return (
    <ol className="space-y-4">
      {updates.map((update) => {
        const groups = KINDS.map(({ kind, dot }) => ({
          kind,
          dot,
          changes: update.changes.filter((change) => change.kind === kind),
        })).filter((group) => group.changes.length > 0);

        return (
          <li key={update.title}>
            <SpotlightCard className="p-5 sm:p-6">
              <article>
                <div className="flex flex-col gap-1 border-b border-white/[0.08] pb-4 sm:flex-row sm:items-baseline sm:justify-between sm:gap-6">
                  <h2 className="text-base font-semibold text-zinc-100">{update.title}</h2>
                  {/* Without a time, browsers read the date as UTC and can show the day before. */}
                  <time dateTime={update.date} className="order-first shrink-0 font-mono text-xs text-zinc-400 sm:order-none">
                    {formatDate(`${update.date}T00:00:00`)}
                  </time>
                </div>
                <div className="mt-5 flex flex-col gap-6 md:flex-row md:gap-8">
                  {groups.map(({ kind, dot, changes }) => (
                    <section key={kind} className="min-w-0 flex-1">
                      <h3 className="flex items-center gap-2 text-xs font-medium text-zinc-400">
                        <span aria-hidden="true" className={`h-1.5 w-1.5 rounded-full ${dot}`} />
                        {kind}
                      </h3>
                      {/* A single group would leave the right half empty. */}
                      <ul className={`mt-3 -mb-3 text-sm leading-relaxed text-zinc-300 ${groups.length === 1 ? 'gap-8 md:columns-2' : ''}`}>
                        {changes.map(({ text }) => (
                          <li key={text} className="mb-3 break-inside-avoid">
                            {text}
                          </li>
                        ))}
                      </ul>
                    </section>
                  ))}
                </div>
              </article>
            </SpotlightCard>
          </li>
        );
      })}
    </ol>
  );
}
