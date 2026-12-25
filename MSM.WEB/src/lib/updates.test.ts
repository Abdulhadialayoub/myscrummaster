import { expect, it } from 'vitest';
import { UPDATES } from './updates';

it('lists updates with valid dates, newest first, and unique titles', () => {
  const dates = UPDATES.map((update) => update.date);
  expect(dates).toEqual([...dates].sort().reverse());
  for (const date of dates) expect(new Date(date).toISOString().slice(0, 10)).toBe(date);
  expect(new Set(UPDATES.map((update) => update.title)).size).toBe(UPDATES.length);
});
