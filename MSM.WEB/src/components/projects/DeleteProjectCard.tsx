import { useState } from 'react';
import { Trash2 } from 'lucide-react';

interface DeleteProjectCardProps {
  projectName: string;
  /** Reports its own errors; resolves when the request is finished. */
  onDelete: () => Promise<void>;
}

export function DeleteProjectCard({ projectName, onDelete }: DeleteProjectCardProps) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [busy, setBusy] = useState(false);

  async function handleDelete() {
    setBusy(true);
    await onDelete();
    setBusy(false);
  }

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/[0.08] bg-[#111113] px-5 py-3.5">
      <div className="min-w-0 text-xs text-zinc-400">
        {confirmDelete
          ? `Delete '${projectName}' with its plan, team and activity for everyone? This cannot be undone.`
          : 'Delete this project. Your Git repository is not affected.'}
      </div>
      {confirmDelete ? (
        <div className="inline-flex items-center gap-1.5">
          <button
            type="button"
            disabled={busy}
            onClick={() => void handleDelete()}
            className="rounded-md border border-red-500/30 bg-red-500/15 px-3 py-1.5 text-xs font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
          >
            {busy ? 'Deleting...' : 'Delete Permanently'}
          </button>
          <button
            type="button"
            disabled={busy}
            onClick={() => setConfirmDelete(false)}
            className="rounded-md border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs text-zinc-400 transition hover:text-zinc-100"
          >
            Cancel
          </button>
        </div>
      ) : (
        <button
          type="button"
          onClick={() => setConfirmDelete(true)}
          className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:bg-red-500/10 hover:text-red-400"
        >
          <Trash2 className="h-3.5 w-3.5" />
          Delete Project
        </button>
      )}
    </div>
  );
}
