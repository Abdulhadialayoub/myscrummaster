import { describe, expect, it } from 'vitest';
import { parseMarkdownPlan } from './markdownPlan';

describe('parseMarkdownPlan', () => {
  it('reads milestone, section, status, priority and files', () => {
    const { tasks, counts } = parseMarkdownPlan(
      [
        '## Milestone: Sign-in',
        '### Backend',
        '- [x] [High] Login endpoint `Api/Auth.cs` `Api/User.cs`',
        '* [/] Reset email',
        '### Frontend',
        '- [ ] [low] Login page',
      ].join('\r\n')
    );

    expect(tasks).toMatchObject([
      {
        milestone: 'Sign-in',
        section: 'Backend',
        status: 'Done',
        priority: 'High',
        targetFiles: ['Api/Auth.cs', 'Api/User.cs'],
      },
      { milestone: 'Sign-in', section: 'Backend', status: 'InProgress', priority: 'Medium', title: 'Reset email' },
      { milestone: 'Sign-in', section: 'Frontend', status: 'Todo', priority: 'Low', title: 'Login page' },
    ]);
    expect(counts).toEqual({ total: 3, todo: 1, inProgress: 1, done: 1 });
  });

  it('ends a milestone at the next heading of the same level', () => {
    const { tasks } = parseMarkdownPlan('## Milestone: One\n- [ ] First\n## Notes\n- [ ] Second');
    expect(tasks.map((t) => [t.milestone, t.section])).toEqual([
      ['One', undefined],
      [undefined, 'Notes'],
    ]);
  });

  it('ignores normal text and lists without checkboxes', () => {
    expect(parseMarkdownPlan('Hello\n- plain item\n1. [ ] numbered').counts.total).toBe(0);
  });
});
