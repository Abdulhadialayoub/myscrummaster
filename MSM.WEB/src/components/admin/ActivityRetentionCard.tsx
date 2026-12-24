import { useCallback, useEffect, useState } from 'react';
import { History } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import type { NotifyFn } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { ConfirmButtons } from './ConfirmButtons';

const label = (hours: number) =>
  hours === 0 ? 'Keep forever' : hours > 24 && hours % 24 === 0 ? `${hours / 24} days` : `${hours} hours`;

const CHOICES = [24, 72, 168, 720, 0];

/** Chooses how long the server keeps commits, pull requests and task claims. */
export function ActivityRetentionCard({ token, onNotify }: { token: string; onNotify?: NotifyFn }) {
  const [saved, setSaved] = useState<number | null>(null);
  const [pending, setPending] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setSaved((await api.getActivityRetention(token)).hours);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to load the cleanup setting.');
    }
  }, [token]);

  useEffect(() => {
    void load();
  }, [load]);

  async function save(hours: number) {
    setBusy(true);
    try {
      setSaved((await api.updateActivityRetention(token, hours)).hours);
      onNotify?.(`Activity cleanup saved: ${label(hours).toLowerCase()}.`, 'success');
    } catch (err) {
      onNotify?.(err instanceof ApiError ? err.message : 'The change could not be saved.', 'error');
    } finally {
      setBusy(false);
      setPending(null);
    }
  }

  function choose(hours: number) {
    if (hours === saved) {
      setPending(null);
    } else if (hours !== 0 && (saved === 0 || hours < (saved ?? 0))) {
      setPending(hours); // Deletes more than before, so ask first.
    } else {
      void save(hours);
    }
  }

  // The server may use a value that is not in the list.
  const choices = saved === null || CHOICES.includes(saved) ? CHOICES : [saved, ...CHOICES];

  return (
    <section aria-label="Activity Cleanup" className="rounded-xl border border-white/[0.08] bg-[#111113] text-xs">
      <h2 className="flex items-center gap-2 border-b border-white/[0.06] px-5 py-3.5 text-sm font-medium text-zinc-100">
        <History className="h-4 w-4 text-zinc-400" />
        Activity Cleanup
      </h2>
      <div className="space-y-3 px-5 py-3.5">
        <p className="leading-relaxed text-zinc-400">
          Commits, pull requests and finished task claims older than this are deleted every hour. Accounts, projects and
          plans always stay.
        </p>
        {error ? (
          <div role="alert" className="flex flex-wrap items-center justify-between gap-2 text-red-400">
            <span>{error}</span>
            <button
              type="button"
              onClick={() => void load()}
              className="rounded-md border border-red-500/30 bg-red-500/10 px-2.5 py-1 font-medium text-red-200 hover:bg-red-500/20"
            >
              Retry
            </button>
          </div>
        ) : saved === null ? (
          <div aria-busy="true" className="h-9 animate-pulse rounded-lg bg-white/[0.04]" />
        ) : (
          <CustomSelect
            ariaLabel="Keep activity for"
            value={String(pending ?? saved)}
            options={choices.map((hours) => ({ value: String(hours), label: label(hours) }))}
            disabled={busy}
            onChange={(value) => choose(Number(value))}
          />
        )}
        {pending !== null && (
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-red-500/20 bg-red-500/[0.05] px-3 py-2.5">
            <p className="min-w-0 flex-1 basis-48 text-zinc-300">
              Delete activity older than {label(pending)} in every project? This cannot be undone.
            </p>
            <ConfirmButtons
              label="Delete Old Activity"
              busy={busy}
              onConfirm={() => void save(pending)}
              onCancel={() => setPending(null)}
            />
          </div>
        )}
      </div>
    </section>
  );
}
