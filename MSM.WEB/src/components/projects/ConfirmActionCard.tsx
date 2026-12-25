import { useState } from 'react';
import type { LucideIcon } from 'lucide-react';

interface ConfirmActionCardProps {
  icon: LucideIcon;
  label: string;
  text: string;
  confirmText: string;
  confirmLabel: string;
  busyLabel: string;
  disabled?: boolean;
  /** Reports its own errors; resolves when the request is finished. */
  onConfirm: () => Promise<void>;
}

/** An action that needs a second click: leave or delete a project. */
export function ConfirmActionCard({
  icon: Icon,
  label,
  text,
  confirmText,
  confirmLabel,
  busyLabel,
  disabled = false,
  onConfirm,
}: ConfirmActionCardProps) {
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);

  async function handleConfirm() {
    setBusy(true);
    await onConfirm();
    setBusy(false);
  }

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/[0.08] bg-[#111113] px-5 py-3.5">
      <div className="min-w-0 text-xs text-zinc-400">
        {confirming ? confirmText : text}
      </div>
      {confirming ? (
        <div className="inline-flex items-center gap-1.5">
          <button
            type="button"
            disabled={busy}
            onClick={() => void handleConfirm()}
            className="rounded-md border border-red-500/30 bg-red-500/15 px-3 py-1.5 text-xs font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
          >
            {busy ? busyLabel : confirmLabel}
          </button>
          <button
            type="button"
            disabled={busy}
            onClick={() => setConfirming(false)}
            className="rounded-md border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs text-zinc-400 transition hover:text-zinc-100"
          >
            Cancel
          </button>
        </div>
      ) : (
        <button
          type="button"
          disabled={disabled}
          onClick={() => setConfirming(true)}
          className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:bg-red-500/10 hover:text-red-400 disabled:pointer-events-none disabled:opacity-50"
        >
          <Icon className="h-3.5 w-3.5" />
          {label}
        </button>
      )}
    </div>
  );
}
