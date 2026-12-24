import { useCallback, useEffect, useRef, useState, type ComponentProps } from 'react';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import { api, ApiError } from '../lib/api';
import { DIAGRAM_KINDS } from '../lib/diagrams';
import { formatDate } from '../lib/format';
import { findWorkers } from '../lib/projectMap';
import type { NotifyFn, ProjectDiagramDto } from '../lib/types';
import { ConfirmButtons } from './admin/ConfirmButtons';
import { DiagramDrawer } from './map/DiagramDrawer';
import { DiagramView } from './map/DiagramView';
import { TaskDetailsDrawer } from './map/TaskDetailsDrawer';
import { ProjectMapPanel } from './ProjectMapPanel';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectMapTabsProps extends ComponentProps<typeof ProjectMapPanel> {
  token: string;
  /** Any change reloads the diagrams, for example a live update or a reconnect. */
  refreshKey: string;
  onNotify: NotifyFn;
}

/** The project from every side: the plan as a structure, and one tab for each kind of diagram. */
export function ProjectMapTabs({ token, refreshKey, onNotify, ...map }: ProjectMapTabsProps) {
  const { projectId, items, developers, onOpenPlan } = map;
  const [kind, setKind] = useState<number | null>(null);
  const [diagrams, setDiagrams] = useState<ProjectDiagramDto[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<ProjectDiagramDto | 'new' | null>(null);
  const [confirmId, setConfirmId] = useState<string | null>(null);
  const [deleting, setDeleting] = useState(false);
  const [selectedTaskId, setSelectedTaskId] = useState<string | null>(null);
  const requestRef = useRef(0);

  const load = useCallback(async () => {
    if (!projectId) return;
    const request = ++requestRef.current;
    try {
      const loaded = await api.getDiagrams(token, projectId);
      if (request !== requestRef.current) return;
      setDiagrams(loaded);
      setError(null);
    } catch (err) {
      if (request !== requestRef.current) return;
      setError(err instanceof ApiError ? err.message : 'Failed to load the diagrams.');
    }
  }, [token, projectId]);

  useEffect(() => {
    void load();
  }, [load, refreshKey]);

  async function handleDelete(diagram: ProjectDiagramDto) {
    setDeleting(true);
    try {
      await api.deleteDiagram(token, diagram.projectId, diagram.id);
      onNotify(`Deleted "${diagram.title}".`, 'success');
      await load();
    } catch (err) {
      onNotify(err instanceof ApiError ? err.message : 'The diagram was not deleted.', 'error');
    } finally {
      setDeleting(false);
      setConfirmId(null);
    }
  }

  if (!projectId) return <ProjectMapPanel {...map} />;

  const shown = diagrams?.filter((d) => d.kind === kind) ?? [];
  const task = items.find((i) => i.id === selectedTaskId) ?? null;
  const info = kind === null ? null : DIAGRAM_KINDS[kind];

  return (
    <div className="space-y-4">
      <div role="group" aria-label="Map view" className="flex flex-wrap gap-2">
        {[null, ...DIAGRAM_KINDS.keys()].map((value) => {
          const count = diagrams?.filter((d) => d.kind === value).length ?? 0;
          return (
            <button
              key={value ?? 'structure'}
              type="button"
              aria-pressed={kind === value}
              onClick={() => setKind(value)}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium transition ${
                kind === value ? 'bg-white/[0.09] text-white' : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-200'
              }`}
            >
              {value === null ? 'Structure' : DIAGRAM_KINDS[value].label}
              {count > 0 && <span className="ml-1.5 tabular-nums text-zinc-500">{count}</span>}
            </button>
          );
        })}
      </div>

      {kind === null || !info ? (
        <ProjectMapPanel {...map} />
      ) : (
        <>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p className="text-xs text-zinc-400">{info.purpose}</p>
            <button
              type="button"
              onClick={() => setEditing('new')}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <Plus className="h-3.5 w-3.5" />
              New Diagram
            </button>
          </div>

          {error && (
            <div
              role="alert"
              className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-red-500/20 bg-red-500/[0.08] px-3 py-2 text-xs text-red-300"
            >
              {error}
              <button type="button" onClick={() => void load()} className="rounded-md px-2 py-1 font-medium underline">
                Retry
              </button>
            </div>
          )}

          {!diagrams && !error && (
            <div
              aria-busy="true"
              aria-label="Loading diagrams"
              className="h-64 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113]"
            />
          )}

          {diagrams && shown.length === 0 && (
            <SpotlightCard className="p-8 text-center">
              <div className="text-sm font-medium text-zinc-200">No {info.label} diagrams yet</div>
              <p className="mt-1 text-xs text-zinc-400">
                Choose New Diagram, or ask your AI agent: <span className="text-zinc-200">“{info.ask}”</span>
              </p>
            </SpotlightCard>
          )}

          {shown.map((diagram) => (
            <SpotlightCard key={diagram.id} className="p-4 sm:p-5">
              <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0">
                  <h2 className="text-sm font-semibold break-words text-zinc-100">{diagram.title}</h2>
                  <p className="mt-0.5 text-[11px] break-words text-zinc-500">
                    {formatDate(diagram.updatedAtUtc)}
                    {diagram.updatedByEmail && ` · ${diagram.updatedByEmail}`}
                  </p>
                </div>
                {confirmId === diagram.id ? (
                  <ConfirmButtons
                    label="Delete diagram"
                    busy={deleting}
                    onConfirm={() => void handleDelete(diagram)}
                    onCancel={() => setConfirmId(null)}
                  />
                ) : (
                  <div className="flex gap-1">
                    <button
                      type="button"
                      title="Edit"
                      aria-label={`Edit ${diagram.title}`}
                      onClick={() => setEditing(diagram)}
                      className="rounded-md p-2 text-zinc-400 transition hover:bg-white/[0.06] hover:text-zinc-100"
                    >
                      <Pencil className="h-3.5 w-3.5" />
                    </button>
                    <button
                      type="button"
                      title="Delete"
                      aria-label={`Delete ${diagram.title}`}
                      onClick={() => setConfirmId(diagram.id)}
                      className="rounded-md p-2 text-zinc-400 transition hover:bg-white/[0.06] hover:text-red-300"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                )}
              </div>
              <DiagramView
                title={diagram.title}
                source={diagram.source}
                items={items}
                onSelectTask={(item) => setSelectedTaskId(item.id)}
              />
            </SpotlightCard>
          ))}

          {editing && (
            <DiagramDrawer
              token={token}
              projectId={projectId}
              kind={kind}
              diagram={editing === 'new' ? null : editing}
              usedTitles={diagrams?.map((d) => d.title) ?? []}
              items={items}
              onClose={() => setEditing(null)}
              onNotify={onNotify}
              onSaved={() => {
                setEditing(null);
                onNotify('Diagram saved for the whole team.', 'success');
                void load();
              }}
            />
          )}
          <TaskDetailsDrawer
            item={task}
            workers={task ? findWorkers(task, developers) : []}
            onClose={() => setSelectedTaskId(null)}
            onOpenPlan={onOpenPlan}
          />
        </>
      )}
    </div>
  );
}
