import {
  normalizeActivityStatus,
  normalizePlanStatus,
  type DeveloperActivitySummaryDto,
  type PlanItemDto,
} from './types';

export interface MapSection {
  name: string;
  items: PlanItemDto[];
  done: number;
}

export interface MapMilestone {
  name: string;
  sections: MapSection[];
  total: number;
  done: number;
}

export const NO_MILESTONE = 'No milestone';
export const NO_SECTION = 'General';

export function countDone(items: PlanItemDto[]): number {
  return items.filter((i) => normalizePlanStatus(i.status) === 'Done').length;
}

function groupBy(items: PlanItemDto[], keyOf: (item: PlanItemDto) => string): [string, PlanItemDto[]][] {
  const groups = new Map<string, PlanItemDto[]>();
  for (const item of items) {
    const key = keyOf(item);
    groups.set(key, [...(groups.get(key) ?? []), item]);
  }
  return [...groups];
}

/** Turns the flat plan into milestone → section → tasks. Tasks without a milestone come last. */
export function buildProjectMap(items: PlanItemDto[]): MapMilestone[] {
  // One sync creates all its tasks at the same moment, so equal times fall back to natural name order ("2" before "10").
  const firstCreated = (group: PlanItemDto[]) => Math.min(...group.map((i) => Date.parse(i.createdAtUtc)));
  const byName = (a: string, b: string) => a.localeCompare(b, undefined, { numeric: true });

  return groupBy(items, (i) => i.milestone || NO_MILESTONE)
    .sort(
      ([nameA, a], [nameB, b]) =>
        Number(nameA === NO_MILESTONE) - Number(nameB === NO_MILESTONE) ||
        firstCreated(a) - firstCreated(b) ||
        byName(nameA, nameB)
    )
    .map(([name, group]) => ({
      name,
      total: group.length,
      done: countDone(group),
      sections: groupBy(group, (i) => i.section || NO_SECTION)
        .sort(([a], [b]) => byName(a, b))
        .map(([sectionName, sectionItems]) => ({
          name: sectionName,
          items: [...sectionItems].sort((a, b) => byName(a.title, b.title)),
          done: countDone(sectionItems),
        })),
    }));
}

/** Developers working on an open task now: they started it through MSM, or are editing one of its target files. */
export function findWorkers(
  item: PlanItemDto,
  developers: DeveloperActivitySummaryDto[]
): DeveloperActivitySummaryDto[] {
  if (normalizePlanStatus(item.status) === 'Done') return [];
  const normalize = (path: string) => path.replace(/\\/g, '/').toLowerCase();
  const targets = item.targetFiles.map(normalize);

  return developers.filter(
    (dev) =>
      normalizeActivityStatus(dev.status) !== 'Stale' &&
      (dev.claimedTaskSummary?.trim() === item.title ||
        dev.agents?.some((agent) => agent.tasks.includes(item.title)) ||
        dev.modifiedFiles.some((file) => {
          const path = normalize(file.relativePath);
          return targets.some((target) => path === target || path.endsWith(`/${target}`));
        }))
  );
}
