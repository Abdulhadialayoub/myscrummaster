import { normalizePlanStatus, type PlanItemDto } from './types';

export interface DiagramKindInfo {
  label: string;
  /** Says what the diagram answers, for people who never drew one. */
  purpose: string;
  /** What to ask an AI agent for. */
  ask: string;
  template: string;
}

/** In the order of MSM.COMMON/Enums/DiagramKind.cs. */
export const DIAGRAM_KINDS: DiagramKindInfo[] = [
  {
    label: 'Use Case',
    purpose: 'Who uses the product, and what each of them can do.',
    ask: 'Draw the use cases of this project and save them to MSM.',
    template: `usecase-beta
direction LR
actor Customer
actor Admin
systemBoundary Shop
  Order("Place an order")
  Pay("Pay the order")
  Stock("Update stock")
end
Customer --> Order
Customer --> Pay
Admin --> Stock`,
  },
  {
    label: 'Sequence',
    purpose: 'What happens step by step, and which part talks to which.',
    ask: 'Draw a sequence diagram of our checkout and save it to MSM.',
    template: `sequenceDiagram
  actor Customer
  participant Web
  participant API
  Customer->>Web: Open the cart
  Web->>API: Place an order
  API-->>Web: Order number
  Web-->>Customer: Show the confirmation`,
  },
  {
    label: 'Flow',
    purpose: 'The decisions and steps of one process.',
    ask: 'Draw the flow of our sign-in and save it to MSM.',
    template: `flowchart LR
  Start([Order received]) --> Check{In stock?}
  Check -- Yes --> Pack[Pack the order]
  Check -- No --> Tell[Tell the customer]
  Pack --> Ship([Ship it])`,
  },
  {
    label: 'Data',
    purpose: 'What the product stores, and how it is connected.',
    ask: 'Draw the data model of this project and save it to MSM.',
    template: `erDiagram
  CUSTOMER ||--o{ ORDER : places
  ORDER ||--|{ ORDER_LINE : contains
  ORDER {
    string number
    date createdAt
  }`,
  },
  {
    label: 'State',
    purpose: 'The states one thing goes through, such as an order.',
    ask: 'Draw the states of an order and save them to MSM.',
    template: `stateDiagram-v2
  [*] --> New
  New --> Paid
  New --> Cancelled
  Paid --> Shipped
  Shipped --> [*]`,
  },
];

/** Imported titles end with their file paths in backticks, which nobody writes in a diagram. */
export const withoutPaths = (title: string) => title.replace(/(?:\s*`[^`]*`)+\s*$/, '');

/** For any AI chat. Agents with the MSM tools save the diagram themselves. */
export function diagramPrompt(kind: number, taskTitles: string[]): string {
  const { label, purpose, template } = DIAGRAM_KINDS[kind];
  return `Draw a ${label} diagram as Mermaid text. It should show: ${purpose}

1. Start with the same first line as the example. Do not use links, "//" or %%{init} settings.
2. When a step is one of my tasks below, use the exact task title as its label.
3. Do not invent features. Answer with the Mermaid text only, without a code fence.

Example:
${template}

My tasks:
${taskTitles.map((title) => `- ${withoutPaths(title)}`).join('\n') || '(none yet)'}

What to draw:
(describe it here)`;
}

// Long labels are drawn on several lines without the spaces between them.
const labelKey = (text: string) => text.replace(/\s+/g, '').toLowerCase();

/** Colors every label that is the title of a plan task by the task's status, and returns those tasks. */
export function markPlanTasks(svg: Element, items: PlanItemDto[]): PlanItemDto[] {
  const byTitle = new Map(items.map((item) => [labelKey(withoutPaths(item.title)), item]));
  byTitle.delete('');
  const found = new Set<PlanItemDto>();
  for (const label of svg.querySelectorAll('text, foreignObject')) {
    const item = byTitle.get(labelKey(label.textContent ?? ''));
    if (!item) continue;
    found.add(item);
    (label.closest('.node') ?? label).setAttribute('data-task-status', normalizePlanStatus(item.status));
  }
  return [...found];
}
