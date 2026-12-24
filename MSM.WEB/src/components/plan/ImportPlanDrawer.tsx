import { useEffect, useMemo, useRef, useState, type ChangeEvent, type DragEvent, type FormEvent } from 'react';
import { Bot, Columns2, Eye, FileCode2, Pencil, Sparkles, Upload, WandSparkles } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { copyText } from '../../lib/clipboard';
import { parseMarkdownPlan, planPrompt, SAMPLE_MARKDOWN_PLAN } from '../../lib/markdownPlan';
import { tidyPlan } from '../../lib/tidyPlan';
import type { NotifyFn } from '../../lib/types';
import { MarkdownPreview } from '../MarkdownPreview';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { priorityStyle } from './planShared';

interface ImportPlanDrawerProps {
  token: string;
  projectId: string;
  open: boolean;
  onClose: () => void;
  /** Shows or clears the message above the board. */
  onFeedback: (message: string | null) => void;
  /** Called with a success message after the plan changed on the server. */
  onSaved: (message: string) => void;
  onNotify?: NotifyFn;
}

export function ImportPlanDrawer({
  token,
  projectId,
  open,
  onClose,
  onFeedback,
  onSaved,
  onNotify,
}: ImportPlanDrawerProps) {
  const [markdown, setMarkdown] = useState<string>(SAMPLE_MARKDOWN_PLAN);
  const [importMode, setImportMode] = useState<'split' | 'edit' | 'preview'>('split');
  const [fileDragActive, setFileDragActive] = useState(false);
  const mdFileInputRef = useRef<HTMLInputElement>(null);

  /** The text before tidying, for Undo, and the lines tidying left out. */
  const [tidied, setTidied] = useState<{ original: string; leftOut: string[] } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) setError(null);
  }, [open]);

  const parsedMarkdown = useMemo(() => parseMarkdownPlan(open ? markdown : ''), [open, markdown]);

  function tidy(source: string) {
    setError(null);
    const { markdown: result, tasks, leftOut } = tidyPlan(source);
    if (tasks === 0) {
      setMarkdown(source);
      setTidied(null);
      setError('No list items were found in this text. Use Copy AI Prompt to let an AI turn it into tasks.');
      return;
    }
    setMarkdown(result);
    setTidied({ original: source, leftOut });
  }

  async function readMarkdownFile(file: File) {
    setError(null);
    if (file.size > 512 * 1024) {
      setError('File size must not exceed 512 KB.');
      return;
    }

    try {
      tidy(await file.text());
    } catch {
      setError('Failed to read the Markdown file.');
    }
  }

  async function handleCopyPrompt() {
    setError(null);
    try {
      await copyText(planPrompt(markdown === SAMPLE_MARKDOWN_PLAN ? '' : markdown));
      onNotify?.('AI prompt copied. Paste it into any AI chat, then paste its answer here.', 'success');
    } catch {
      setError('Failed to copy to clipboard.');
    }
  }

  function handleMarkdownFileChange(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (file) {
      void readMarkdownFile(file);
    }
  }

  function handleMarkdownFileDrop(e: DragEvent<HTMLDivElement>) {
    e.preventDefault();
    setFileDragActive(false);
    const file = e.dataTransfer.files?.[0];
    if (file) {
      void readMarkdownFile(file);
    }
  }

  async function handleImportMarkdown(e: FormEvent) {
    e.preventDefault();
    setError(null);
    onFeedback(null);
    setBusy(true);
    try {
      const created = await api.importMarkdownPlan(token, projectId, markdown);
      setTidied(null);
      onSaved(`Synced ${created.length} ${created.length === 1 ? 'task' : 'tasks'} from Markdown plan.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to import Markdown.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={open}
      size="lg"
      title="Import from Markdown Plan"
      subtitle="Upload any plan: its lists become milestones, sections and tasks. Check them below before you import. Importing again updates tasks instead of duplicating them."
      onClose={onClose}
    >
      <form onSubmit={handleImportMarkdown} className="space-y-4">
        <input
          ref={mdFileInputRef}
          type="file"
          accept=".md,.markdown,.txt"
          onChange={handleMarkdownFileChange}
          className="hidden"
        />

        {/* Editor Mode & File Toolbar */}
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="inline-flex rounded-lg border border-white/[0.08] bg-[#09090B] p-0.5 text-[11px]">
            {(
              [
                { key: 'split', label: 'Split', icon: Columns2 },
                { key: 'edit', label: 'Edit', icon: Pencil },
                { key: 'preview', label: 'Preview', icon: Eye },
              ] as const
            ).map((tab) => {
              const Icon = tab.icon;
              const active = importMode === tab.key;
              return (
                <button
                  key={tab.key}
                  type="button"
                  onClick={() => setImportMode(tab.key)}
                  className={`inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 font-medium transition ${
                    active ? 'bg-white/[0.10] text-white' : 'text-zinc-400 hover:text-zinc-200'
                  }`}
                >
                  <Icon className="h-3 w-3" />
                  <span>{tab.label}</span>
                </button>
              );
            })}
          </div>

          <div className="flex flex-wrap items-center gap-1.5">
            <button
              type="button"
              onClick={() => mdFileInputRef.current?.click()}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
            >
              <Upload className="h-3 w-3 text-zinc-400" />
              <span>Upload .md</span>
            </button>
            <button
              type="button"
              title="Turns any list in your text into milestones, sections and tasks"
              onClick={() => tidy(markdown)}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
            >
              <WandSparkles className="h-3 w-3 text-zinc-400" />
              <span>Tidy Up</span>
            </button>
            <button
              type="button"
              title="Copies your text with instructions that make any AI keep only the real tasks"
              onClick={() => void handleCopyPrompt()}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
            >
              <Bot className="h-3 w-3 text-zinc-400" />
              <span>Copy AI Prompt</span>
            </button>
            <button
              type="button"
              onClick={() => {
                setMarkdown(SAMPLE_MARKDOWN_PLAN);
                setTidied(null);
                setError(null);
              }}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-2.5 py-1.5 text-[11px] font-medium text-zinc-400 transition hover:border-white/[0.16] hover:text-zinc-200"
            >
              <Sparkles className="h-3 w-3" />
              <span>Sample Template</span>
            </button>
          </div>
        </div>

        {tidied && (
          <div className="rounded-lg border border-white/[0.08] bg-white/[0.03] px-3 py-2.5 text-xs text-zinc-300">
            <div role="status" className="flex flex-wrap items-center justify-between gap-2">
              <span>
                Your plan is now in the MSM format
                {tidied.leftOut.length > 0 &&
                  `. ${tidied.leftOut.length} ${tidied.leftOut.length === 1 ? 'line is' : 'lines are'} not a task and will not be imported`}
                .
              </span>
              <button
                type="button"
                onClick={() => {
                  setMarkdown(tidied.original);
                  setTidied(null);
                }}
                className="rounded-md px-2 py-1 font-medium text-zinc-200 underline decoration-white/20 hover:text-white"
              >
                Undo
              </button>
            </div>
            {tidied.leftOut.length > 0 && (
              <details className="mt-1.5">
                <summary className="cursor-pointer text-zinc-400 hover:text-zinc-200">Show what was left out</summary>
                <ul dir="auto" className="msm-scrollbar mt-1.5 max-h-32 space-y-1 overflow-y-auto text-zinc-400">
                  {tidied.leftOut.map((line, index) => (
                    <li key={index} className="break-words">
                      {line}
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </div>
        )}

        {/* Editor & Live Rendered Preview */}
        <div
          onDragOver={(e) => {
            if (e.dataTransfer.types.includes('Files')) {
              e.preventDefault();
              setFileDragActive(true);
            }
          }}
          onDragLeave={() => setFileDragActive(false)}
          onDrop={handleMarkdownFileDrop}
          className={`grid gap-3 rounded-xl transition ${
            importMode === 'split' ? 'md:grid-cols-2' : 'grid-cols-1'
          } ${fileDragActive ? 'ring-1 ring-white/30' : ''}`}
        >
          {importMode !== 'preview' && (
            <div className="min-w-0">
              <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                <span>Markdown Source</span>
                <span>Drag &amp; drop .md files supported</span>
              </div>
              <textarea
                required
                rows={11}
                value={markdown}
                onChange={(e) => setMarkdown(e.target.value)}
                placeholder="## Milestone: Login&#10;### Backend&#10;- [ ] [High] Task title `Services/AuthService.cs`"
                className="msm-scrollbar h-[250px] w-full resize-none rounded-xl border border-white/[0.08] bg-[#09090B] p-3 font-mono text-xs leading-relaxed text-zinc-200 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
            </div>
          )}

          {importMode !== 'edit' && (
            <div className="min-w-0">
              <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
                <span>Live Markdown Preview</span>
                <span>
                  {parsedMarkdown.counts.total}{' '}
                  {parsedMarkdown.counts.total === 1 ? 'task' : 'tasks'} detected
                </span>
              </div>
              <div className="msm-scrollbar h-[250px] overflow-y-auto rounded-xl border border-white/[0.08] bg-[#09090B] p-3.5">
                <MarkdownPreview markdown={markdown} />
              </div>
            </div>
          )}
        </div>

        {/* Parsed Kanban Task Preview */}
        <div className="rounded-xl border border-white/[0.08] bg-[#09090B] p-3.5">
          <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/[0.06] pb-2.5">
            <div className="text-xs font-medium text-zinc-200">
              Tasks to Sync ({parsedMarkdown.counts.total})
            </div>
            <div className="flex flex-wrap items-center gap-1.5 text-[10px]">
              <span className="rounded border border-white/[0.08] bg-[#111113] px-2 py-0.5 text-zinc-400">
                To Do: {parsedMarkdown.counts.todo}
              </span>
              <span className="rounded border border-amber-500/20 bg-amber-500/10 px-2 py-0.5 text-amber-300">
                In Progress: {parsedMarkdown.counts.inProgress}
              </span>
              <span className="rounded border border-emerald-500/20 bg-emerald-500/10 px-2 py-0.5 text-emerald-300">
                Done: {parsedMarkdown.counts.done}
              </span>
            </div>
          </div>

          {parsedMarkdown.tasks.length === 0 ? (
            <div className="py-4 text-center text-[11px] text-zinc-500">
              No task lines detected yet. Choose <span className="text-zinc-300">Tidy Up</span>, or add lines like{' '}
              <code className="font-mono text-zinc-300">- [ ] Task title</code>,{' '}
              <code className="font-mono text-zinc-300">- [/] In progress</code>, or{' '}
              <code className="font-mono text-zinc-300">- [x] Completed</code>.
            </div>
          ) : (
            <div className="msm-scrollbar mt-2.5 max-h-44 space-y-1.5 overflow-y-auto pr-1">
              {parsedMarkdown.tasks.map((task, idx) => (
                <div
                  key={`${task.title}-${idx}`}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-white/[0.06] bg-[#111113] px-3 py-2 text-[11px]"
                >
                  <div className="flex min-w-0 flex-1 items-center gap-2">
                    <span
                      className={`h-2 w-2 shrink-0 rounded-full ${
                        task.status === 'Done'
                          ? 'bg-emerald-400'
                          : task.status === 'InProgress'
                            ? 'bg-amber-400'
                            : 'bg-zinc-500'
                      }`}
                    />
                    <span className="truncate font-medium text-zinc-200">{task.title}</span>
                  </div>

                  <div className="flex flex-wrap items-center gap-1.5">
                    {(task.milestone || task.section) && (
                      <span className="rounded border border-white/[0.06] bg-[#09090B] px-1.5 py-0.5 text-[10px] text-zinc-500">
                        {[task.milestone, task.section].filter(Boolean).join(' / ')}
                      </span>
                    )}
                    {task.targetFiles.length > 0 && (
                      <span className="inline-flex items-center gap-1 rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400">
                        <FileCode2 className="h-2.5 w-2.5" />
                        {task.targetFiles.length}
                      </span>
                    )}
                    <span
                      className={`rounded border px-1.5 py-0.5 text-[10px] font-medium ${priorityStyle(
                        task.priority
                      )}`}
                    >
                      {task.priority}
                    </span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>

        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy || parsedMarkdown.counts.total === 0}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:cursor-not-allowed disabled:opacity-45"
        >
          {busy
            ? 'Importing...'
            : parsedMarkdown.counts.total > 0
              ? `Sync ${parsedMarkdown.counts.total} ${parsedMarkdown.counts.total === 1 ? 'Task' : 'Tasks'} to Plan`
              : 'Import Checklist Items'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}
