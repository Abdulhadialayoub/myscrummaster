import type { PlanItemDto, ProjectMemberDto } from '../../lib/types';
import type { SelectOption } from '../reactbits/CustomSelect';

export type ColumnKey = 'Todo' | 'InProgress' | 'InReview' | 'Done';

export interface PlanColumn {
  key: ColumnKey;
  statusValue: 0 | 1 | 2 | 3;
  label: string;
  dotClass: string;
}

export const PLAN_COLUMNS: PlanColumn[] = [
  { key: 'Todo', statusValue: 0, label: 'To Do', dotClass: 'bg-zinc-500' },
  { key: 'InProgress', statusValue: 1, label: 'In Progress', dotClass: 'bg-amber-400' },
  { key: 'InReview', statusValue: 2, label: 'In Review', dotClass: 'bg-zinc-200' },
  { key: 'Done', statusValue: 3, label: 'Done', dotClass: 'bg-emerald-400' },
];

export function priorityStyle(priority: string): string {
  switch (priority.toLowerCase()) {
    case 'critical':
      return 'border-red-500/25 bg-red-500/[0.08] text-red-400';
    case 'high':
      return 'border-amber-500/25 bg-amber-500/[0.08] text-amber-400';
    default:
      return 'border-white/[0.08] bg-[#09090B] text-zinc-400';
  }
}

export function buildMemberSelectOptions(
  members: ProjectMemberDto[],
  leadingOptions: SelectOption[],
  includeRoleBadge: boolean,
  fallbackEmail?: string | null,
  fallbackName?: string | null
): SelectOption[] {
  const options: SelectOption[] = [...leadingOptions];
  if (
    fallbackEmail &&
    !members.some((m) => m.email.toLowerCase() === fallbackEmail.toLowerCase())
  ) {
    options.push({
      value: fallbackEmail,
      label: fallbackName || fallbackEmail,
      description: fallbackName ? fallbackEmail : undefined,
    });
  }

  for (const m of members) {
    options.push({
      value: m.email,
      label: m.displayName || m.email,
      description: m.displayName ? m.email : undefined,
      badge: includeRoleBadge ? m.role : undefined,
    });
  }

  return options;
}

export interface PlanFilters {
  search: string;
  /** 'all', 'unassigned', or an email. */
  assignee: string;
  milestone: string;
  section: string;
}

export const EMPTY_PLAN_FILTERS: PlanFilters = { search: '', assignee: 'all', milestone: '', section: '' };

export function matchesPlanFilters(item: PlanItemDto, filters: PlanFilters): boolean {
  const query = filters.search.trim().toLowerCase();
  const matchesSearch =
    !query ||
    [
      item.title,
      item.description ?? '',
      item.assigneeName ?? '',
      item.assigneeEmail ?? '',
      item.linkedBranch ?? '',
      ...item.targetFiles,
    ].some((field) => field.toLowerCase().includes(query));

  const matchesAssignee =
    filters.assignee === 'all'
      ? true
      : filters.assignee === 'unassigned'
        ? !item.assigneeEmail
        : (item.assigneeEmail ?? '').toLowerCase() === filters.assignee.toLowerCase();

  return (
    matchesSearch &&
    matchesAssignee &&
    (!filters.milestone || item.milestone === filters.milestone) &&
    (!filters.section || item.section === filters.section)
  );
}
