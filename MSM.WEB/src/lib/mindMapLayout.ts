import type { MapMilestone, MapSection } from './projectMap';
import type { PlanItemDto } from './types';

export type MindMapNode = { id: string; x: number; y: number; width: number; height: number } & (
  | { kind: 'project' }
  | { kind: 'milestone'; milestone: MapMilestone; open: boolean }
  | { kind: 'section'; section: MapSection; open: boolean }
  | { kind: 'task'; task: PlanItemDto }
);

export interface MindMapEdge {
  id: string;
  path: string;
}

export interface MindMapLayout {
  nodes: MindMapNode[];
  edges: MindMapEdge[];
  bounds: { left: number; top: number; width: number; height: number };
}

const SIZES = {
  project: { width: 240, height: 92 },
  milestone: { width: 230, height: 76 },
  section: { width: 190, height: 52 },
  task: { width: 250, height: 58 },
};
const COLUMN_GAP = 70;
const ROW_GAP = 12;
const GROUP_GAP = 28;

export const milestoneId = (milestone: MapMilestone) => `m:${milestone.name}`;
export const sectionId = (milestone: MapMilestone, section: MapSection) => `s:${milestone.name}/${section.name}`;

type Branch = Omit<MindMapNode, 'x' | 'y'> & { children: Branch[] };

function toBranch(milestone: MapMilestone, closed: ReadonlySet<string>): Branch {
  const id = milestoneId(milestone);
  const open = !closed.has(id);
  return {
    kind: 'milestone',
    id,
    ...SIZES.milestone,
    milestone,
    open,
    children: !open
      ? []
      : milestone.sections.map((section) => {
          const sid = sectionId(milestone, section);
          const sectionOpen = !closed.has(sid);
          return {
            kind: 'section',
            id: sid,
            ...SIZES.section,
            section,
            open: sectionOpen,
            children: sectionOpen
              ? section.items.map((task) => ({ kind: 'task', id: task.id, ...SIZES.task, task, children: [] }) as Branch)
              : [],
          } as Branch;
        }),
  } as Branch;
}

const gapBelow = (branch: Branch) => (branch.kind === 'task' ? ROW_GAP : GROUP_GAP);

function stackHeight(branches: Branch[]): number {
  return branches.reduce(
    (sum, branch, i) => sum + treeHeight(branch) + (i < branches.length - 1 ? gapBelow(branch) : 0),
    0
  );
}

function treeHeight(branch: Branch): number {
  return Math.max(branch.height, stackHeight(branch.children));
}

/** Places the project in the middle and its milestones on both sides, each parent centred on its children. */
export function layoutMindMap(milestones: MapMilestone[], closed: ReadonlySet<string>): MindMapLayout {
  const root: MindMapNode = {
    kind: 'project',
    id: 'project',
    ...SIZES.project,
    x: -SIZES.project.width / 2,
    y: -SIZES.project.height / 2,
  };
  const nodes: MindMapNode[] = [root];
  const edges: MindMapEdge[] = [];

  function place(branches: Branch[], parent: MindMapNode, side: 1 | -1) {
    const parentMiddle = parent.y + parent.height / 2;
    const parentEdge = side === 1 ? parent.x + parent.width : parent.x;
    let top = parentMiddle - stackHeight(branches) / 2;
    for (const branch of branches) {
      const { children, ...rest } = branch;
      const height = treeHeight(branch);
      const node = {
        ...rest,
        x: side === 1 ? parentEdge + COLUMN_GAP : parentEdge - COLUMN_GAP - branch.width,
        y: top + (height - branch.height) / 2,
      } as MindMapNode;
      nodes.push(node);

      const startX = side === 1 ? node.x : node.x + node.width;
      const middle = node.y + node.height / 2;
      const bend = (parentEdge + startX) / 2;
      edges.push({
        id: node.id,
        path: `M ${parentEdge} ${parentMiddle} C ${bend} ${parentMiddle}, ${bend} ${middle}, ${startX} ${middle}`,
      });

      place(children, node, side);
      top += height + gapBelow(branch);
    }
  }

  // Reading order stays: the first milestones fill the right side until it holds half of the height.
  const branches = milestones.map((m) => toBranch(m, closed));
  const half = stackHeight(branches) / 2;
  let split = 0;
  while (split < branches.length && (split === 0 || stackHeight(branches.slice(0, split + 1)) <= half * 1.1)) split++;
  place(branches.slice(0, split), root, 1);
  place(branches.slice(split), root, -1);

  const left = Math.min(...nodes.map((n) => n.x));
  const top = Math.min(...nodes.map((n) => n.y));
  return {
    nodes,
    edges,
    bounds: {
      left,
      top,
      width: Math.max(...nodes.map((n) => n.x + n.width)) - left,
      height: Math.max(...nodes.map((n) => n.y + n.height)) - top,
    },
  };
}
