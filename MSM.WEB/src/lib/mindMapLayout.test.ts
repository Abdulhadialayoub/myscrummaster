import { expect, test } from 'vitest';
import { planItem } from '../test/helpers';
import { layoutMindMap, milestoneId } from './mindMapLayout';
import { buildProjectMap } from './projectMap';

const items = ['A', 'B', 'C'].flatMap((milestone) =>
  ['Backend', 'Frontend'].flatMap((section) =>
    [1, 2, 3].map((n) => planItem({ title: `${milestone} ${section} ${n}`, milestone, section }))
  )
);
const milestones = buildProjectMap(items);

test('shows every task once, on both sides, without overlaps', () => {
  const { nodes, edges } = layoutMindMap(milestones, new Set());
  expect(nodes.filter((n) => n.kind === 'task')).toHaveLength(items.length);
  expect(edges).toHaveLength(nodes.length - 1);
  expect(new Set(nodes.filter((n) => n.kind === 'milestone').map((n) => Math.sign(n.x)))).toEqual(new Set([1, -1]));

  for (const a of nodes) {
    for (const b of nodes) {
      const apart =
        a === b || a.x + a.width <= b.x || b.x + b.width <= a.x || a.y + a.height <= b.y || b.y + b.height <= a.y;
      expect(apart, `${a.id} overlaps ${b.id}`).toBe(true);
    }
  }
});

test('a closed milestone hides its sections and tasks', () => {
  const { nodes } = layoutMindMap(milestones, new Set([milestoneId(milestones[0])]));
  expect(nodes.filter((n) => n.kind === 'task')).toHaveLength(items.length - 6);
  expect(nodes.filter((n) => n.kind === 'milestone')).toHaveLength(3);
});
