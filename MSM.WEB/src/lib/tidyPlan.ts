export interface TidyPlanResult {
  /** The plan in the format of markdownPlan.ts; empty when no task was found. */
  markdown: string;
  tasks: number;
  /** Lines that are not tasks or headings, so the reader can check that nothing important was lost. */
  leftOut: string[];
}

interface Heading {
  level: number;
  text: string;
}

interface TidyTask {
  headings: Heading[];
  line: string;
  key: string;
}

const HEADING_RE = /^(#{1,6})\s+(.+?)\s*#*$/;
const LIST_RE = /^(\s*)(?:[-*+•]|\d+[.)])\s+(.*)$/;
const CHECKBOX_RE = /^\[([ xX/~-]?)\]\s*(.*)$/;
const BOLD_LINE_RE = /^(?:\*\*|__)(.+?)(?:\*\*|__):?$/;
const MILESTONE_RE = /^(?:milestone|phase|sprint|stage|epic|iteration|release|week|part)\b/i;
/** Headings whose plain bullets are background, not work. */
const NOTES_RE =
  /^(?:overview|introduction|intro|summary|goals?|objectives?|background|context|notes?|ideas?|tech(?:nology)? stack|stack|architecture|requirements|assumptions?|risks?|out of scope|non-goals?|references?|links|resources|open questions?|questions?|decisions?|glossary)\b/i;
const PRIORITY_RE =
  /[[(](critical|high|medium|low)(?: priority)?[\])]|\bpriority:\s*(critical|high|medium|low)\b|(?:^|[[(])(P[0-3])(?:[\])]|:|\s)/i;
const DONE_RE = /^(?:✅|✔️?|☑️?)\s*|\s*[[(](?:done|completed?|finished)[\])]\s*$|\s*✅\s*$/i;
const PROGRESS_RE = /^(?:🚧|🔄|⏳)\s*|\s*[[(](?:in progress|wip|doing|ongoing)[\])]\s*$/i;
/** Below every Markdown heading (1-6) and a bold line (7). */
const LIST_GROUP_LEVEL = 8;
const P_LEVELS = ['Critical', 'High', 'Medium', 'Low'];

const indentOf = (item: RegExpExecArray) => item[1].replace(/\t/g, '    ').length;

const clean = (text: string) =>
  text
    .replace(/!?\[([^\]]+)\]\([^)]*\)/g, '$1')
    .replace(/\*\*|__/g, '')
    .replace(/\s{2,}/g, ' ')
    .trim();

/** "1. Backend:" and "**Backend**" both become "Backend". */
const cleanHeading = (text: string) =>
  clean(text)
    .replace(/^\d+(?:\.\d+)*[.)]\s*/, '')
    .replace(/:$/, '')
    .trim();

/** Rebuilds a task as "- [ ] [High] Title". The box is null for a plain list item. */
function formatTask(box: string | null, text: string): string | null {
  let title = clean(text);
  let status = box === 'x' || box === 'X' ? 'x' : box === '/' || box === '~' || box === '-' ? '/' : ' ';

  const struck = /^~~(.+)~~$/.exec(title);
  if (struck) {
    title = struck[1];
    status = 'x';
  }
  if (DONE_RE.test(title)) {
    title = title.replace(DONE_RE, '');
    status = 'x';
  } else if (PROGRESS_RE.test(title)) {
    title = title.replace(PROGRESS_RE, '');
    if (status === ' ') status = '/';
  }

  let priority = '';
  const found = PRIORITY_RE.exec(title);
  if (found) {
    const word = found[1] ?? found[2];
    const level = word ? word[0].toUpperCase() + word.slice(1).toLowerCase() : P_LEVELS[Number(found[3][1])];
    priority = `[${level}] `;
    title = title.replace(found[0], ' ');
  }

  title = title
    .replace(/\s{2,}/g, ' ')
    .replace(/^[\s:–—-]+|[\s:;,–—-]+$/g, '')
    .trim();
  return title.length < 2 ? null : `- [${status}] ${priority}${title}`;
}

/** Turns a plan written by hand or by any AI into the one format the import reads. Never invents or rewords a task. */
export function tidyPlan(source: string): TidyPlanResult {
  const lines = source.replace(/^\uFEFF?---\r?\n[\s\S]*?\r?\n---\r?\n/, '').split(/\r?\n/);
  const boxOf = (line: string) => CHECKBOX_RE.exec(LIST_RE.exec(line)?.[2] ?? '');
  // With checkboxes in the plan, plain bullets are its notes. Without any, the bullets are the tasks.
  const usesCheckboxes = lines.some((line) => boxOf(line));

  const tasks: TidyTask[] = [];
  const leftOut: string[] = [];
  const open: Heading[] = [];
  let inCode = false;
  let listIndent: number | null = null;

  function openHeading(level: number, text: string) {
    while (open.length > 0 && open[open.length - 1].level >= level) open.pop();
    if (text) open.push({ level, text });
    listIndent = null;
  }

  for (const [index, line] of lines.entries()) {
    const trimmed = line.trim();
    if (/^(?:```|~~~)/.test(trimmed)) {
      inCode = !inCode;
      continue;
    }
    if (inCode || !trimmed || /^[-*_]{3,}$/.test(trimmed)) continue;

    const heading = HEADING_RE.exec(trimmed);
    if (heading) {
      openHeading(heading[1].length, cleanHeading(heading[2]));
      continue;
    }
    const boldLine = BOLD_LINE_RE.exec(trimmed);
    if (boldLine) {
      openHeading(7, cleanHeading(boldLine[1]));
      continue;
    }

    const item = LIST_RE.exec(line);
    if (!item) {
      leftOut.push(trimmed);
      continue;
    }

    const box = CHECKBOX_RE.exec(item[2]);
    const indent = indentOf(item);
    if (open.length > 0 && open[open.length - 1].level >= LIST_GROUP_LEVEL + indent) {
      openHeading(LIST_GROUP_LEVEL + indent, '');
      listIndent = indent;
    }
    if (!box) {
      // "- Backend:" and "- **Backend**" name a group when other items are nested under them.
      const next = LIST_RE.exec(lines.slice(index + 1).find((l) => l.trim()) ?? '');
      const name = item[2].trim();
      if (next && indentOf(next) > indent && (name.endsWith(':') || BOLD_LINE_RE.test(name))) {
        openHeading(LIST_GROUP_LEVEL + indent, cleanHeading(name));
        continue;
      }
      listIndent ??= indent;
      if (usesCheckboxes || indent > listIndent || open.some((h) => NOTES_RE.test(h.text))) {
        leftOut.push(trimmed);
        continue;
      }
    }

    const formatted = formatTask(box ? box[1] : null, box ? box[2] : item[2]);
    if (!formatted) {
      leftOut.push(trimmed);
      continue;
    }
    const headings = [...open];
    const key = `${headings.map((h) => h.text).join('\n')}\n${formatted.replace(/^- \[.\] (?:\[\w+\] )?/, '').toLowerCase()}`;
    if (tasks.some((t) => t.key === key)) leftOut.push(trimmed);
    else tasks.push({ headings, line: formatted, key });
  }

  // A "# Heading" above every task is the title of the document, not a milestone.
  const first = tasks[0]?.headings[0];
  if (first?.level === 1 && !MILESTONE_RE.test(first.text) && tasks.every((t) => t.headings[0] === first)) {
    for (const task of tasks) task.headings.shift();
  }

  const output: string[] = [];
  let last: { milestone?: string; section?: string } = {};
  // Tasks without a milestone go first: after one, only another milestone can follow in this format.
  const placed = tasks.map((task) => ({ task, ...findPlace(task.headings.map((h) => h.text)) }));
  for (const { task, milestone, section } of [
    ...placed.filter((p) => !p.milestone),
    ...placed.filter((p) => p.milestone),
  ]) {
    if (milestone !== last.milestone) {
      output.push('', `## ${/^milestone\s*(?::|\d)/i.test(milestone!) ? milestone : `Milestone: ${milestone}`}`);
      last = { milestone };
    }
    if (section !== last.section) {
      output.push('', `### ${section ?? 'General'}`);
      last = { milestone, section };
    }
    output.push(task.line);
  }
  return { markdown: output.join('\n').trim(), tasks: tasks.length, leftOut };
}

/** The milestone is the outer heading; a single heading is one only when it is named like one. */
function findPlace(headings: string[]): { milestone?: string; section?: string } {
  const marked = headings.findIndex((h) => MILESTONE_RE.test(h));
  const start = marked >= 0 ? marked : headings.length > 1 ? 0 : -1;
  return {
    milestone: start >= 0 ? headings[start] : undefined,
    section: headings.length > start + 1 ? headings[headings.length - 1] : undefined,
  };
}
