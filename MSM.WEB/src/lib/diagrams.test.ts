import { expect, it } from 'vitest';
import { planItem } from '../test/helpers';
import { DIAGRAM_KINDS, markPlanTasks } from './diagrams';

it('marks the labels that are plan tasks, also when the label is split over lines', () => {
  const svg = document.createElement('div');
  svg.innerHTML =
    '<svg><g class="node"><text><tspan>Place an</tspan><tspan>order</tspan></text></g><text>Ship it</text><text>Other</text></svg>';
  const order = planItem({ title: 'Place an Order', status: 3 });
  const ship = planItem({ title: 'Ship it `src/Ship.cs` `src/Box.cs`', status: 1 });

  expect(markPlanTasks(svg, [order, ship, planItem({ title: 'Not drawn' })])).toEqual([order, ship]);
  expect(svg.querySelector('.node')?.getAttribute('data-task-status')).toBe('Done');
  expect([...svg.querySelectorAll('text')].map((t) => t.getAttribute('data-task-status'))).toEqual([null, 'InProgress', null]);
});

it('has templates that the server accepts', () => {
  const firstWords = DIAGRAM_KINDS.map((kind) => kind.template.split(/\s/)[0]);
  expect(firstWords).toEqual(['usecase-beta', 'sequenceDiagram', 'flowchart', 'erDiagram', 'stateDiagram-v2']);
  for (const { template } of DIAGRAM_KINDS) expect(template).not.toMatch(/\/\/|%%\{/);
});
