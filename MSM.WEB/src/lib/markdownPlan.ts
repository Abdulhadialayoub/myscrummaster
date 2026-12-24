export type ParsedTaskStatus = 'Todo' | 'InProgress' | 'Done';
export type ParsedTaskPriority = 'Critical' | 'High' | 'Medium' | 'Low';

export interface ParsedMarkdownTask {
  title: string;
  milestone?: string;
  section?: string;
  status: ParsedTaskStatus;
  priority: ParsedTaskPriority;
  targetFiles: string[];
}

export interface ParsedMarkdownPlanResult {
  tasks: ParsedMarkdownTask[];
  counts: {
    total: number;
    todo: number;
    inProgress: number;
    done: number;
  };
}

const HEADING_RE = /^(#{1,6})\s+(.+)$/;
const MILESTONE_RE = /^Milestone(?:\s*:\s*(.+)|\s+\d.*)$/i;
const CHECKLIST_RE = /^[-*]\s*\[([ xX/~])\]\s+(.+)$/;
const PRIORITY_RE = /\[(Critical|High|Medium|Low)\]/i;
const FILE_RE = /`([^`\s]+\.[a-zA-Z0-9]{1,10})`/g;

/** For people who import by hand: any AI chat turns their notes into the format below. The agent version is MSM.CLI/Mcp/PlanPrompt.cs. */
export function planPrompt(notes: string): string {
  return `Turn my plan or notes into a clean Markdown task list for MyScrumMaster.

1. Keep only work that someone can do and finish. Leave out notes, explanations, ideas without a decision, and duplicates.
2. Group the tasks: "## Milestone: Name", then "### Section", then one line per task: "- [ ] [High] Short task title".
3. Use [ ] for to do, [/] for in progress and [x] for done. Priority is Critical, High, Medium or Low. Add file paths in backticks only when the text names them.
4. Do not invent tasks. Answer with the Markdown only.

My notes:
${notes.trim() || '(paste your plan or notes here)'}`;
}

export const SAMPLE_MARKDOWN_PLAN = `## Milestone: Secure sign-in
### Backend
- [x] [High] 2FA TOTP & recovery codes \`Controllers/AuthController.cs\` \`Services/AuthService.cs\`
- [/] [Critical] Password reset SMTP verification \`Concrete/SmtpEmailSender.cs\`
- [ ] [Medium] Redis cache TTL unit tests \`Tests/ActiveWorkStoreTests.cs\`

### Frontend
- [ ] [High] Live Markdown plan preview \`components/ProjectPlanPanel.tsx\``;

export function parseMarkdownPlan(markdown: string): ParsedMarkdownPlanResult {
  const tasks: ParsedMarkdownTask[] = [];
  let currentMilestone: string | undefined;
  let currentSection: string | undefined;
  let milestoneLevel = 0;

  const lines = markdown.split(/\r?\n/);
  for (const line of lines) {
    const trimmed = line.trim();
    if (!trimmed) continue;

    const headingMatch = HEADING_RE.exec(trimmed);
    if (headingMatch) {
      const level = headingMatch[1].length;
      const heading = headingMatch[2].trim().slice(0, 200);
      const milestoneMatch = MILESTONE_RE.exec(heading);
      if (milestoneMatch) {
        currentMilestone = milestoneMatch[1] ?? heading;
        currentSection = undefined;
        milestoneLevel = level;
      } else {
        if (level <= milestoneLevel) currentMilestone = undefined;
        currentSection = heading;
      }
      continue;
    }

    const checklistMatch = CHECKLIST_RE.exec(trimmed);
    if (!checklistMatch) continue;

    const marker = checklistMatch[1];
    const status: ParsedTaskStatus =
      marker === 'x' || marker === 'X'
        ? 'Done'
        : marker === '/' || marker === '~'
          ? 'InProgress'
          : 'Todo';

    let rawTitle = checklistMatch[2].trim();
    let priority: ParsedTaskPriority = 'Medium';
    const priorityMatch = PRIORITY_RE.exec(rawTitle);
    if (priorityMatch) {
      const cap = priorityMatch[1].toLowerCase();
      priority =
        cap === 'critical'
          ? 'Critical'
          : cap === 'high'
            ? 'High'
            : cap === 'low'
              ? 'Low'
              : 'Medium';
      rawTitle = rawTitle.replace(PRIORITY_RE, ' ').trim();
    }

    const fileSet = new Set<string>();
    let fileMatch: RegExpExecArray | null;
    FILE_RE.lastIndex = 0;
    while ((fileMatch = FILE_RE.exec(rawTitle)) !== null) {
      const filePath = fileMatch[1].trim();
      if (filePath) fileSet.add(filePath);
    }

    const cleanTitle = rawTitle.replace(/\s{2,}/g, ' ').trim();
    if (cleanTitle.length < 2) continue;

    tasks.push({
      title: cleanTitle.slice(0, 200),
      milestone: currentMilestone,
      section: currentSection,
      status,
      priority,
      targetFiles: Array.from(fileSet),
    });
  }

  let todo = 0;
  let inProgress = 0;
  let done = 0;
  for (const t of tasks) {
    if (t.status === 'Done') done += 1;
    else if (t.status === 'InProgress') inProgress += 1;
    else todo += 1;
  }

  return {
    tasks,
    counts: {
      total: tasks.length,
      todo,
      inProgress,
      done,
    },
  };
}
