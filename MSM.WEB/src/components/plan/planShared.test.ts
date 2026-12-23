import { describe, expect, it } from 'vitest';
import { planItem } from '../../test/helpers';
import { EMPTY_PLAN_FILTERS, matchesPlanFilters } from './planShared';

describe('matchesPlanFilters', () => {
  const task = planItem({
    title: 'Login page',
    assigneeEmail: 'Ann@example.test',
    milestone: 'One',
    section: 'Web',
    targetFiles: ['src/Login.tsx'],
  });

  it.each([
    [{}, true],
    [{ search: ' LOGIN.TSX ' }, true],
    [{ search: 'invoice' }, false],
    [{ assignee: 'ann@example.test' }, true],
    [{ assignee: 'unassigned' }, false],
    [{ milestone: 'One', section: 'Web' }, true],
    [{ milestone: 'One', section: 'Api' }, false],
  ])('with %o returns %s', (filters, expected) => {
    expect(matchesPlanFilters(task, { ...EMPTY_PLAN_FILTERS, ...filters })).toBe(expected);
  });
});
