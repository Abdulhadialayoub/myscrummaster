import { useDeferredValue, useState, type FormEvent } from 'react';
import { Bot } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { copyText } from '../../lib/clipboard';
import { DIAGRAM_KINDS, diagramPrompt } from '../../lib/diagrams';
import type { NotifyFn, PlanItemDto, ProjectDiagramDto } from '../../lib/types';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { DiagramView } from './DiagramView';

interface DiagramDrawerProps {
  token: string;
  projectId: string;
  kind: number;
  /** The diagram to change; without it, the drawer makes a new one. */
  diagram: ProjectDiagramDto | null;
  /** Titles already used: saving one of them again would replace that diagram. */
  usedTitles: string[];
  items: PlanItemDto[];
  onClose: () => void;
  onSaved: () => void;
  onNotify: NotifyFn;
}

const FIELD_CLASS =
  'w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none disabled:text-zinc-500';

export function DiagramDrawer({
  token,
  projectId,
  kind,
  diagram,
  usedTitles,
  items,
  onClose,
  onSaved,
  onNotify,
}: DiagramDrawerProps) {
  const { label, purpose, template } = DIAGRAM_KINDS[kind];
  const [title, setTitle] = useState(diagram?.title ?? '');
  const [source, setSource] = useState(diagram?.source ?? template);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const preview = useDeferredValue(source);

  async function handleCopyPrompt() {
    try {
      await copyText(diagramPrompt(kind, items.map((item) => item.title)));
      onNotify('Prompt copied. Paste it into any AI chat, then paste the answer here.', 'success');
    } catch {
      setError('Copy was blocked by the browser.');
    }
  }

  async function handleSave(event: FormEvent) {
    event.preventDefault();
    if (!diagram && usedTitles.some((used) => used.toLowerCase() === title.trim().toLowerCase())) {
      setError('A diagram with this name already exists. Choose another name.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.saveDiagram(token, projectId, { title: title.trim(), kind, source });
      onSaved();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'The diagram was not saved.');
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer open size="lg" title={diagram ? 'Edit Diagram' : `New ${label} Diagram`} subtitle={purpose} onClose={onClose}>
      <form onSubmit={(event) => void handleSave(event)} className="space-y-4">
        <div>
          <label htmlFor="diagram-title" className="mb-1.5 block text-xs font-medium text-zinc-300">
            Name
          </label>
          <input
            id="diagram-title"
            required
            maxLength={120}
            disabled={diagram !== null}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            placeholder="e.g. Checkout"
            className={`${FIELD_CLASS} text-sm`}
          />
        </div>
        <div>
          <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
            <label htmlFor="diagram-source" className="text-xs font-medium text-zinc-300">
              Diagram text (Mermaid)
            </label>
            <button
              type="button"
              onClick={() => void handleCopyPrompt()}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
            >
              <Bot className="h-3 w-3 text-zinc-400" />
              Copy AI Prompt
            </button>
          </div>
          <textarea
            id="diagram-source"
            required
            rows={12}
            maxLength={10000}
            spellCheck={false}
            value={source}
            onChange={(event) => setSource(event.target.value)}
            className={`${FIELD_CLASS} msm-scrollbar font-mono text-xs leading-relaxed`}
          />
          <p className="mt-1.5 text-[11px] text-zinc-400">
            Use the exact title of a plan task as a label, and it shows the status of that task.
          </p>
        </div>
        <div className="rounded-xl border border-white/[0.08] bg-[#111113] p-4">
          <DiagramView title="Preview" source={preview} items={items} />
        </div>
        {error && (
          <div role="alert" className="rounded-lg border border-red-500/20 bg-red-500/[0.08] px-3 py-2 text-xs text-red-300">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Saving...' : 'Save Diagram'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}
