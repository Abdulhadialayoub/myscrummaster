export type ParsedTaskStatus = 'Todo' | 'InProgress' | 'Done';
export type ParsedTaskPriority = 'Critical' | 'High' | 'Medium' | 'Low';

export interface ParsedMarkdownTask {
  title: string;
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

const HEADING_RE = /^#{1,6}\s+(.+)$/;
const CHECKLIST_RE = /^[-*]\s*\[([ xX/~])\]\s+(.+)$/;
const PRIORITY_RE = /\[(Critical|High|Medium|Low)\]/i;
const FILE_RE = /`([^`\s]+\.[a-zA-Z0-9]{1,10})`/g;

export const SAMPLE_MARKDOWN_PLAN = `## Backend & Security
- [x] [High] 2FA TOTP & recovery codes \`Controllers/AuthController.cs\` \`Services/AuthService.cs\`
- [/] [Critical] Password reset SMTP verification \`Concrete/SmtpEmailSender.cs\`
- [ ] [Medium] Redis cache TTL unit tests \`Tests/ActiveWorkStoreTests.cs\`

## Frontend UI
- [ ] [High] Live Markdown plan preview \`components/ProjectPlanPanel.tsx\``;

export function parseMarkdownPlan(markdown: string): ParsedMarkdownPlanResult {
  const tasks: ParsedMarkdownTask[] = [];
  let currentSection: string | undefined;

  const lines = markdown.split(/\r?\n/);
  for (const line of lines) {
    const trimmed = line.trim();
    if (!trimmed) continue;

    const headingMatch = HEADING_RE.exec(trimmed);
    if (headingMatch) {
      currentSection = headingMatch[1].trim();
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
