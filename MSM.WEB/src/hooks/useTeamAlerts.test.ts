import { renderHook } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { DeveloperActivitySummaryDto } from '../lib/types';
import { developer, user } from '../test/helpers';
import { useTeamAlerts } from './useTeamAlerts';

function setup(first: DeveloperActivitySummaryDto[]) {
  const notify = vi.fn();
  const { rerender } = renderHook(
    ({ developers }) =>
      useTeamAlerts({ token: 'session', user, repositoryName: 'shop', developers, ready: true, notify }),
    { initialProps: { developers: first } }
  );
  return { notify, update: (...developers: DeveloperActivitySummaryDto[]) => rerender({ developers }) };
}

describe('useTeamAlerts', () => {
  it('alerts once for a new conflict, not for one that was already there', () => {
    const { notify, update } = setup([developer('Ann', ['old.cs']), developer('Bob', ['old.cs'])]);
    expect(notify).not.toHaveBeenCalled();

    update(developer('Ann', ['old.cs', 'New.cs']), developer('Bob', ['old.cs', 'New.cs']));
    update(developer('Ann', ['old.cs', 'New.cs']), developer('Bob', ['old.cs', 'New.cs']));
    expect(notify.mock.calls).toEqual([['Live conflict detected: New.cs', 'error']]);
  });

  it('announces a teammate who starts coding, but not yourself', () => {
    const { notify, update } = setup([]);
    update(developer('Owner'));
    expect(notify).not.toHaveBeenCalled();
    update(developer('Owner'), developer('Ann'));
    expect(notify.mock.calls).toEqual([['Ann started actively coding.', 'info']]);
  });
});
