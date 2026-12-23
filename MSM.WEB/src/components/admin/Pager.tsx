import type { Page } from './paginate';

interface PagerProps {
  label: string;
  /** Singular name of the listed items; the plural adds "s". */
  noun: string;
  page: Page<unknown>;
  onPageChange: (page: number) => void;
}

const BUTTON_CLASS =
  'rounded-md border border-white/[0.08] px-2.5 py-1.5 text-zinc-300 transition hover:border-white/[0.16] disabled:opacity-40';

export function Pager({ label, noun, page, onPageChange }: PagerProps) {
  const { visible, current, count, start, total } = page;
  if (total === 0) return null;

  return (
    <nav
      aria-label={label}
      className="flex flex-wrap items-center justify-between gap-2 border-t border-white/[0.06] px-5 py-2.5 text-[11px] text-zinc-500"
    >
      <span className="tabular-nums">
        Showing {start + 1}–{start + visible.length} of {total} {total === 1 ? noun : `${noun}s`}
      </span>
      {count > 1 && (
        <div className="flex items-center gap-2">
          <button
            type="button"
            disabled={current === 1}
            onClick={() => onPageChange(current - 1)}
            className={BUTTON_CLASS}
          >
            Previous
          </button>
          <span className="tabular-nums">
            Page {current} of {count}
          </span>
          <button
            type="button"
            disabled={current === count}
            onClick={() => onPageChange(current + 1)}
            className={BUTTON_CLASS}
          >
            Next
          </button>
        </div>
      )}
    </nav>
  );
}
