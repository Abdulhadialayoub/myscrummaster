import { useEffect, useId, useRef, useState } from 'react';
import { useTheme } from '../../hooks/useTheme';
import { markPlanTasks, withoutPaths } from '../../lib/diagrams';
import { normalizePlanStatus, type PlanItemDto } from '../../lib/types';
import { PLAN_COLUMNS } from '../plan/planShared';

interface DiagramViewProps {
  title: string;
  source: string;
  items: PlanItemDto[];
  onSelectTask?: (item: PlanItemDto) => void;
}

/** Draws Mermaid text and colors the steps that are plan tasks. The library loads only when a diagram is shown. */
export function DiagramView({ title, source, items, onSelectTask }: DiagramViewProps) {
  const { isLight } = useTheme();
  const id = `diagram-${useId().replace(/\W/g, '')}`;
  const hostRef = useRef<HTMLDivElement>(null);
  const [svg, setSvg] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [tasks, setTasks] = useState<PlanItemDto[]>([]);

  useEffect(() => {
    let current = true;
    void (async () => {
      try {
        const { default: mermaid } = await import('mermaid');
        mermaid.initialize({
          startOnLoad: false,
          // Teammates and agents write this text, so labels stay text and links do nothing.
          securityLevel: 'strict',
          htmlLabels: false,
          suppressErrorRendering: true,
          theme: isLight ? 'neutral' : 'dark',
          themeVariables: isLight
            ? {}
            : { clusterBkg: '#18181B', clusterBorder: '#3F3F46', edgeLabelBackground: '#111113' },
          look: 'classic',
          layout: 'dagre',
          fontFamily: 'Inter, sans-serif',
        });
        const result = await mermaid.render(id, source);
        if (!current) return;
        setSvg(result.svg);
        setError(null);
      } catch (err) {
        if (current) setError(err instanceof Error ? err.message : 'This diagram could not be drawn.');
      }
    })();
    return () => {
      current = false;
    };
  }, [id, source, isLight]);

  // React only touches the host through this effect, so new task statuses recolor the same drawing.
  useEffect(() => {
    const host = hostRef.current;
    if (!host) return;
    host.innerHTML = svg;
    setTasks(markPlanTasks(host, items));
  }, [svg, items]);

  return (
    <div>
      {error && (
        <div role="alert" className="mb-3 rounded-lg border border-red-500/20 bg-red-500/[0.08] px-3 py-2 text-xs text-red-300">
          The diagram has a mistake, so it cannot be drawn.
          <pre className="msm-scrollbar mt-1 overflow-x-auto font-mono text-[11px] text-red-300/80">{error}</pre>
        </div>
      )}
      {!svg && !error && <div aria-busy="true" aria-label="Drawing" className="h-48 animate-pulse rounded-lg bg-white/[0.04]" />}
      <div
        ref={hostRef}
        role="img"
        aria-label={title}
        className={`msm-diagram msm-scrollbar overflow-x-auto ${error ? 'hidden' : ''}`}
      />
      {tasks.length > 0 && !error && (
        <ul aria-label="Plan tasks in this diagram" className="mt-4 flex flex-wrap gap-2">
          {tasks.map((item) => {
            const column = PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(item.status));
            return (
              <li key={item.id} className="max-w-full">
                <button
                  type="button"
                  disabled={!onSelectTask}
                  onClick={() => onSelectTask?.(item)}
                  className="flex max-w-full items-center gap-2 rounded-lg border border-white/[0.08] bg-[#09090B] px-2.5 py-1.5 text-left text-[11px] text-zinc-200 transition enabled:hover:border-white/[0.15]"
                >
                  <span className={`h-1.5 w-1.5 shrink-0 rounded-full ${column?.dotClass}`} />
                  <span className="truncate">{withoutPaths(item.title)}</span>
                  <span className="shrink-0 text-zinc-500">{column?.label}</span>
                </button>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
