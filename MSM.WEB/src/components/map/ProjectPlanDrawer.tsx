import type { MapMilestone } from '../../lib/projectMap';
import { normalizePlanStatus, type PlanItemDto } from '../../lib/types';
import { PLAN_COLUMNS } from '../plan/planShared';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { Progress } from './TaskDetailsDrawer';

interface ProjectPlanDrawerProps {
  open: boolean;
  projectName: string;
  milestones: MapMilestone[];
  onSelectTask: (task: PlanItemDto) => void;
  onClose: () => void;
}

/** The whole plan as readable text, opened from the project in the middle of the mind map. */
export function ProjectPlanDrawer({ open, projectName, milestones, onSelectTask, onClose }: ProjectPlanDrawerProps) {
  return (
    <SlideOverDrawer open={open} size="lg" title={projectName} subtitle="The whole plan" onClose={onClose}>
      <div className="space-y-6 text-xs">
        {milestones.map((milestone) => (
          <section key={milestone.name}>
            <h3 className="text-sm font-semibold break-words text-zinc-100">{milestone.name}</h3>
            <Progress done={milestone.done} total={milestone.total} label={`${milestone.name} progress`} />
            {milestone.sections.map((section) => (
              <div key={section.name} className="mt-4">
                <h4 className="font-medium break-words text-zinc-400">{section.name}</h4>
                <ul className="mt-1.5 divide-y divide-white/[0.06]">
                  {section.items.map((task) => {
                    const column = PLAN_COLUMNS.find((c) => c.key === normalizePlanStatus(task.status));
                    return (
                      <li key={task.id}>
                        <button
                          type="button"
                          onClick={() => onSelectTask(task)}
                          className="flex w-full items-start gap-2.5 rounded-lg px-2 py-2.5 text-left transition hover:bg-white/[0.04]"
                        >
                          <span className={`mt-1 h-2 w-2 shrink-0 rounded-full ${column?.dotClass ?? 'bg-zinc-500'}`} />
                          <span className="min-w-0 flex-1">
                            <span className="block font-medium break-words text-zinc-200">{task.title}</span>
                            {task.description && (
                              <span className="mt-0.5 line-clamp-2 break-words text-zinc-400">{task.description}</span>
                            )}
                            <span className="mt-0.5 block break-words text-[11px] text-zinc-500">
                              {column?.label} · {task.assigneeName || task.assigneeEmail || 'Unassigned'}
                            </span>
                          </span>
                        </button>
                      </li>
                    );
                  })}
                </ul>
              </div>
            ))}
          </section>
        ))}
      </div>
    </SlideOverDrawer>
  );
}
