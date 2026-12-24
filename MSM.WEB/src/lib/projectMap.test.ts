import { describe, expect, it } from 'vitest';
import { developer, planItem } from '../test/helpers';
import { buildProjectMap, findWorkers, NO_MILESTONE, NO_SECTION } from './projectMap';

describe('buildProjectMap', () => {
  it('groups tasks, counts finished work and keeps loose tasks last', () => {
    const map = buildProjectMap([
      planItem({ title: 'Loose' }),
      planItem({ title: 'B', milestone: 'Milestone 10', section: 'Web' }),
      planItem({ title: 'A', milestone: 'Milestone 2', section: 'Api', status: 3 }),
      planItem({ title: 'C', milestone: 'Milestone 2' }),
    ]);

    expect(map.map((m) => [m.name, m.done, m.total])).toEqual([
      ['Milestone 2', 1, 2],
      ['Milestone 10', 0, 1],
      [NO_MILESTONE, 0, 1],
    ]);
    expect(map[0].sections.map((s) => s.name)).toEqual(['Api', NO_SECTION]);
  });

  it('puts the milestone that was created first at the top', () => {
    const map = buildProjectMap([
      planItem({ title: 'A', milestone: 'Alpha', createdAtUtc: '2026-02-01T00:00:00Z' }),
      planItem({ title: 'Z', milestone: 'Zeta' }),
    ]);
    expect(map.map((m) => m.name)).toEqual(['Zeta', 'Alpha']);
  });
});

describe('findWorkers', () => {
  const task = planItem({ title: 'Login', targetFiles: ['Services/Auth.cs'] });
  const names = (item = task, ...devs: ReturnType<typeof developer>[]) =>
    findWorkers(item, devs).map((d) => d.developerName);

  it('finds who claimed the task or edits its files', () => {
    expect(
      names(
        task,
        developer('Ann', [], { claimedTaskSummary: 'Login' }),
        developer('Bob', ['src\\services\\auth.cs']),
        developer('Cat', ['src/OldServices/Auth.cs']),
        developer('Dan', [], { claimedTaskSummary: 'Other', agents: [{ id: '1', name: 'Kiro', tasks: ['Login'], files: [] }] })
      )
    ).toEqual(['Ann', 'Bob', 'Dan']);
  });

  it('skips finished tasks and people who went offline', () => {
    expect(names({ ...task, status: 3 }, developer('Ann', ['Services/Auth.cs']))).toEqual([]);
    expect(names(task, developer('Ann', ['Services/Auth.cs'], { status: 2 }))).toEqual([]);
  });
});
