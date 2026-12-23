import {
  normalizeActivityStatus,
  normalizePlanStatus,
  type DeveloperActivitySummaryDto,
  type PlanItemDto,
} from '../../lib/types';

export type RadarNavigate = (
  tab: 'plan' | 'overlap' | 'devops' | 'projects' | 'tokens' | 'downloads'
) => void;

export interface FileConflict {
  file: string;
  owners: string[];
}

export function detectDirectConflicts(developers: DeveloperActivitySummaryDto[]): FileConflict[] {
  const fileMap = new Map<string, Map<string, string>>();

  for (const dev of developers) {
    if (normalizeActivityStatus(dev.status) === 'Stale') continue;
    const ownerKey = dev.developerEmail.trim().toLowerCase();
    const label = dev.developerName || dev.developerEmail;
    const files = [
      ...dev.modifiedFiles.map((f) => f.relativePath),
      ...dev.plannedFiles,
    ];
    for (const file of files) {
      const normalized = file.trim().toLowerCase();
      if (!normalized) continue;
      let owners = fileMap.get(normalized);
      if (!owners) {
        owners = new Map();
        fileMap.set(normalized, owners);
      }
      if (!owners.has(ownerKey)) {
        owners.set(ownerKey, label);
      }
    }
  }

  const conflicts: FileConflict[] = [];
  for (const [file, owners] of fileMap.entries()) {
    if (owners.size > 1) {
      conflicts.push({ file, owners: Array.from(owners.values()) });
    }
  }
  return conflicts;
}

export function formatRelativeTime(iso: string): string {
  const diffSec = Math.max(0, Math.floor((Date.now() - new Date(iso).getTime()) / 1000));
  if (diffSec < 60) return `${diffSec}s ago`;
  const diffMin = Math.floor(diffSec / 60);
  if (diffMin < 60) return `${diffMin}m ago`;
  const diffHour = Math.floor(diffMin / 60);
  if (diffHour < 24) return `${diffHour}h ago`;
  return `${Math.floor(diffHour / 24)}d ago`;
}

export function countByPlanStatus(items: PlanItemDto[]) {
  const counts = { Todo: 0, InProgress: 0, InReview: 0, Done: 0 };
  for (const item of items) counts[normalizePlanStatus(item.status)] += 1;
  return counts;
}
