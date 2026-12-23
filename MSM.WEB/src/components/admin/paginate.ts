const PAGE_SIZE = 10;

export interface Page<T> {
  visible: T[];
  current: number;
  count: number;
  start: number;
  total: number;
}

/** A page past the end, for example after a delete, falls back to the last one. */
export function paginate<T>(items: T[], page: number): Page<T> {
  const count = Math.max(1, Math.ceil(items.length / PAGE_SIZE));
  const current = Math.min(page, count);
  const start = (current - 1) * PAGE_SIZE;
  return { visible: items.slice(start, start + PAGE_SIZE), current, count, start, total: items.length };
}
