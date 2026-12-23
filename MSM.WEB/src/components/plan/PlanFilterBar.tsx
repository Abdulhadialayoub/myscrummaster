import { Search, X } from 'lucide-react';
import type { ProjectMemberDto } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { buildMemberSelectOptions, type PlanFilters } from './planShared';

interface PlanFilterBarProps {
  filters: PlanFilters;
  members: ProjectMemberDto[];
  milestones: string[];
  sections: string[];
  matchedCount: number;
  totalCount: number;
  onChange: (changes: Partial<PlanFilters>) => void;
}

export function PlanFilterBar({
  filters,
  members,
  milestones,
  sections,
  matchedCount,
  totalCount,
  onChange,
}: PlanFilterBarProps) {
  const isFiltered =
    filters.search.trim() !== '' ||
    filters.assignee !== 'all' ||
    filters.milestone !== '' ||
    filters.section !== '';

  return (
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2.5">
        <div className="relative min-w-48 flex-1 sm:max-w-xs">
          <Search className="pointer-events-none absolute top-2.5 left-3 h-3.5 w-3.5 text-zinc-500" />
          <input
            type="text"
            value={filters.search}
            onChange={(e) => onChange({ search: e.target.value })}
            placeholder="Search tasks, files, branches, or assignees..."
            className="w-full rounded-lg border border-white/[0.08] bg-[#111113] py-2 pr-8 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
          {filters.search && (
            <button
              type="button"
              onClick={() => onChange({ search: '' })}
              aria-label="Clear search"
              className="absolute top-2 right-2 rounded p-0.5 text-zinc-500 transition hover:text-zinc-200"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          )}
        </div>

        <CustomSelect
          size="sm"
          surface="elevated"
          ariaLabel="Filter by assignee"
          className="w-full sm:w-56"
          value={filters.assignee}
          onChange={(assignee) => onChange({ assignee })}
          options={buildMemberSelectOptions(
            members,
            [
              { value: 'all', label: 'All Assignees' },
              { value: 'unassigned', label: 'Unassigned' },
            ],
            false
          )}
        />

        {milestones.length > 0 && (
          <CustomSelect
            size="sm"
            surface="elevated"
            ariaLabel="Filter by milestone"
            className="w-full sm:w-48"
            value={filters.milestone}
            onChange={(milestone) => onChange({ milestone })}
            options={[
              { value: '', label: 'All Milestones' },
              ...milestones.map((name) => ({ value: name, label: name })),
            ]}
          />
        )}

        {sections.length > 0 && (
          <CustomSelect
            size="sm"
            surface="elevated"
            ariaLabel="Filter by section"
            className="w-full sm:w-44"
            value={filters.section}
            onChange={(section) => onChange({ section })}
            options={[
              { value: '', label: 'All Sections' },
              ...sections.map((name) => ({ value: name, label: name })),
            ]}
          />
        )}
      </div>

      <span className="tabular-nums text-[11px] text-zinc-500">
        {isFiltered
          ? `${matchedCount} / ${totalCount} tasks matched`
          : `${totalCount} ${totalCount === 1 ? 'task' : 'tasks'} total`}
      </span>
    </div>
  );
}
