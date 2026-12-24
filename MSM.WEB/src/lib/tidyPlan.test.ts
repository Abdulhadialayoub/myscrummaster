import { describe, expect, it } from 'vitest';
import { parseMarkdownPlan, SAMPLE_MARKDOWN_PLAN } from './markdownPlan';
import { tidyPlan } from './tidyPlan';

describe('tidyPlan', () => {
  it('turns a free plan into milestones, sections and tasks', () => {
    const { markdown, tasks, leftOut } = tidyPlan(`---
title: Shop
---
# Shop plan
We build a small shop.

## Overview
- Built with React

## Phase 1: Orders
### 1. Backend
1. **Order API** (High)
   - returns 201
2. ✅ Stock service
3. P0: Payment webhook [WIP]

### Frontend
* ~~Cart page~~
* Cart page
* See [checkout](https://example.test) form

\`\`\`sh
- npm install
\`\`\`

## Phase 2: Launch
- **Testing**
  - Load test
- Go live
`);
    expect(markdown).toBe(`## Milestone: Phase 1: Orders

### Backend
- [ ] [High] Order API
- [x] Stock service
- [/] [Critical] Payment webhook

### Frontend
- [x] Cart page
- [ ] See checkout form

## Milestone: Phase 2: Launch

### Testing
- [ ] Load test

### General
- [ ] Go live`);
    expect(tasks).toBe(7);
    expect(leftOut).toEqual(['We build a small shop.', '- Built with React', '- returns 201', '* Cart page']);
    // The import must read exactly the tasks that were promised.
    expect(parseMarkdownPlan(markdown).counts.total).toBe(tasks);
  });

  it('keeps plain bullets as notes when the plan has checkboxes', () => {
    const { markdown, leftOut } = tidyPlan('## Backend\n- [ ] Login API\n  - use JWT\n- [X] Tests\n## Milestone: Later\n- [ ] Docs');
    expect(markdown).toBe('### Backend\n- [ ] Login API\n- [x] Tests\n\n## Milestone: Later\n- [ ] Docs');
    expect(leftOut).toEqual(['- use JWT']);
  });

  it('does not change a plan that is already in the format', () => {
    const { markdown, leftOut } = tidyPlan(SAMPLE_MARKDOWN_PLAN);
    expect(parseMarkdownPlan(markdown)).toEqual(parseMarkdownPlan(SAMPLE_MARKDOWN_PLAN));
    expect(leftOut).toEqual([]);
    expect(tidyPlan(markdown).markdown).toBe(markdown);
  });

  it('finds nothing in plain text', () => {
    expect(tidyPlan('Just some words.')).toEqual({ markdown: '', tasks: 0, leftOut: ['Just some words.'] });
  });
});
