import { useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import { AlertTriangle } from 'lucide-react';
import type {
  ContextItemDto,
  DeveloperActivitySummaryDto,
  HubState,
  NotifyFn,
  PlanItemDto,
} from '../lib/types';
import { DeveloperCard } from './radar/DeveloperCard';
import { DeveloperDrawer } from './radar/DeveloperDrawer';
import { PlanSummaryCard } from './radar/PlanSummaryCard';
import { RadarMetrics } from './radar/RadarMetrics';
import { NoActivityCard, NoProjectCard, RadarSkeleton } from './radar/RadarPlaceholders';
import { detectDirectConflicts, type RadarNavigate } from './radar/radarShared';
import { RecentActivityCard } from './radar/RecentActivityCard';
import { WorkspaceSummaryCard } from './radar/WorkspaceSummaryCard';

interface LiveRadarPanelProps {
  projectName?: string;
  memberCount?: number;
  repositoryName: string;
  hubState: HubState;
  developers: DeveloperActivitySummaryDto[];
  planItems: PlanItemDto[];
  events: ContextItemDto[];
  loading: boolean;
  onNavigateTab: RadarNavigate;
  onNotify?: NotifyFn;
}

export function LiveRadarPanel({
  projectName,
  memberCount,
  repositoryName,
  hubState,
  developers,
  planItems,
  events,
  loading,
  onNavigateTab,
  onNotify,
}: LiveRadarPanelProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const [selectedDev, setSelectedDev] = useState<DeveloperActivitySummaryDto | null>(null);

  const conflicts = detectDirectConflicts(developers);
  const conflictFiles = new Set(conflicts.map((c) => c.file));

  useEffect(() => {
    const container = containerRef.current;
    if (!container || loading || developers.length === 0) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        '[data-gsap="radar-card"]',
        { opacity: 0, y: 12 },
        {
          opacity: 1,
          y: 0,
          duration: 0.35,
          stagger: 0.05,
          ease: 'power2.out',
          clearProps: 'transform',
        }
      );
    }, container);

    return () => ctx.revert();
  }, [developers.length, loading]);

  const hasProject = Boolean(projectName || repositoryName.trim());

  return (
    <div ref={containerRef} className="space-y-5">
      <RadarMetrics developers={developers} planItems={planItems} conflictCount={conflicts.length} />

      {/* Conflict Alert Banner */}
      {conflicts.length > 0 && (
        <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-4">
          <div className="flex items-center gap-2 text-xs font-semibold text-red-400">
            <AlertTriangle className="h-4 w-4" />
            Live Conflict Radar: Parallel edits detected on the same files
          </div>
          <ul className="mt-2 space-y-1 text-xs text-zinc-300">
            {conflicts.map((c) => (
              <li key={c.file}>
                <code className="rounded border border-red-500/20 bg-[#09090B] px-1.5 py-0.5 font-mono text-red-300">
                  {c.file}
                </code>{' '}
                — <span className="text-zinc-400">{c.owners.join(', ')}</span>
              </li>
            ))}
          </ul>
        </div>
      )}

      {/* Main 12-Column Living Overview Grid */}
      <div className="grid gap-5 xl:grid-cols-12">
        {/* Left 8 Cols: Live Developer Radar + Project Plan Summary */}
        <div className="min-w-0 space-y-5 xl:col-span-8">
          {loading ? (
            <RadarSkeleton />
          ) : !hasProject ? (
            <NoProjectCard onNavigateTab={onNavigateTab} />
          ) : developers.length === 0 ? (
            <NoActivityCard onNavigateTab={onNavigateTab} />
          ) : (
            <div className="grid gap-4 md:grid-cols-2">
              {developers.map((dev) => (
                <DeveloperCard
                  key={`${dev.repositoryName}:${dev.developerEmail}`}
                  dev={dev}
                  conflictFiles={conflictFiles}
                  onOpen={() => setSelectedDev(dev)}
                />
              ))}
            </div>
          )}

          <PlanSummaryCard projectName={projectName} planItems={planItems} onNavigateTab={onNavigateTab} />
        </div>

        {/* Right 4 Cols: Recent Repo Events + Workspace Summary */}
        <div className="min-w-0 space-y-5 xl:col-span-4">
          <RecentActivityCard events={events} onNavigateTab={onNavigateTab} />
          <WorkspaceSummaryCard
            projectName={projectName}
            memberCount={memberCount ?? developers.length}
            repositoryName={repositoryName}
            hubState={hubState}
            onNavigateTab={onNavigateTab}
          />
        </div>
      </div>

      <DeveloperDrawer
        dev={selectedDev}
        conflicts={conflicts}
        conflictFiles={conflictFiles}
        onClose={() => setSelectedDev(null)}
        onNotify={onNotify}
      />
    </div>
  );
}
