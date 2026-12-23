import { describe, expect, it } from 'vitest';
import { developer } from '../../test/helpers';
import { detectDirectConflicts } from './radarShared';

describe('detectDirectConflicts', () => {
  it('reports a file that two people edit or plan to edit', () => {
    expect(
      detectDirectConflicts([
        developer('Ann', ['src/Auth.cs', 'src/Own.cs']),
        developer('Bob', [], { plannedFiles: ['SRC/auth.cs'] }),
      ])
    ).toEqual([{ file: 'src/auth.cs', owners: ['Ann', 'Bob'] }]);
  });

  it('ignores one person on two branches and people who went offline', () => {
    expect(
      detectDirectConflicts([
        developer('Ann', ['a.cs']),
        developer('Ann', ['a.cs'], { activeBranch: 'other' }),
        developer('Bob', ['a.cs'], { status: 2 }),
      ])
    ).toEqual([]);
  });
});
