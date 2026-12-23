import { X } from 'lucide-react';

export interface ToastItem {
  id: string;
  message: string;
  tone?: 'success' | 'error' | 'info';
}

interface ToastStackProps {
  toasts: ToastItem[];
  onDismiss: (id: string) => void;
}

export function ToastStack({ toasts, onDismiss }: ToastStackProps) {
  if (toasts.length === 0) return null;

  return (
    <div
      role="status"
      aria-live="polite"
      className="pointer-events-none fixed right-4 bottom-5 left-4 z-50 flex flex-col gap-2 sm:left-auto sm:w-88"
    >
      {toasts.map((toast) => {
        const tone = toast.tone ?? 'info';
        const borderClass =
          tone === 'success'
            ? 'border-emerald-500/25'
            : tone === 'error'
              ? 'border-red-500/30'
              : 'border-white/[0.12]';
        const dotClass =
          tone === 'success'
            ? 'bg-emerald-400'
            : tone === 'error'
              ? 'bg-red-400'
              : 'bg-zinc-300';

        return (
          <div
            key={toast.id}
            className={`pointer-events-auto flex items-center justify-between gap-3 rounded-xl border bg-[#111113]/95 px-4 py-3 text-xs text-zinc-100 shadow-2xl backdrop-blur-md ${borderClass}`}
          >
            <div className="flex min-w-0 items-center gap-2.5">
              <span className={`h-2 w-2 shrink-0 rounded-full ${dotClass}`} />
              <span className="min-w-0 break-words leading-relaxed">{toast.message}</span>
            </div>
            <button
              type="button"
              onClick={() => onDismiss(toast.id)}
              aria-label="Dismiss notification"
              className="shrink-0 rounded-md p-1 text-zinc-400 transition hover:bg-white/[0.06] hover:text-zinc-100"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          </div>
        );
      })}
    </div>
  );
}
