interface ConfirmButtonsProps {
  label: string;
  busy: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

export function ConfirmButtons({ label, busy, onConfirm, onCancel }: ConfirmButtonsProps) {
  return (
    <div className="inline-flex shrink-0 items-center gap-1.5">
      <button
        type="button"
        disabled={busy}
        onClick={onConfirm}
        className="rounded-md border border-red-500/30 bg-red-500/15 px-2.5 py-1.5 text-[11px] font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
      >
        {busy ? 'Working...' : label}
      </button>
      <button
        type="button"
        autoFocus
        disabled={busy}
        onClick={onCancel}
        className="rounded-md border border-white/[0.08] bg-white/[0.03] px-2.5 py-1.5 text-[11px] text-zinc-400 transition hover:text-zinc-100"
      >
        Cancel
      </button>
    </div>
  );
}
