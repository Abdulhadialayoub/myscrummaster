import type { ReactNode } from 'react';
import { Check, Clock } from 'lucide-react';

interface MarkdownPreviewProps {
  markdown: string;
}

const TOKEN_RE = /(\*\*[^*]+\*\*|`[^`]+`|\[(?:Critical|High|Medium|Low)\])/gi;

function priorityBadgeClass(tag: string): string {
  switch (tag.toLowerCase()) {
    case 'critical':
      return 'border-red-500/30 bg-red-500/10 text-red-400';
    case 'high':
      return 'border-amber-500/30 bg-amber-500/10 text-amber-300';
    case 'low':
      return 'border-white/[0.08] bg-white/[0.03] text-zinc-400';
    default:
      return 'border-white/[0.10] bg-white/[0.04] text-zinc-300';
  }
}

function renderInlineTokens(text: string): ReactNode[] {
  const parts: ReactNode[] = [];
  let lastIndex = 0;
  TOKEN_RE.lastIndex = 0;

  let match: RegExpExecArray | null;
  let keyIdx = 0;
  while ((match = TOKEN_RE.exec(text)) !== null) {
    if (match.index > lastIndex) {
      parts.push(text.slice(lastIndex, match.index));
    }

    const token = match[0];
    if (token.startsWith('**') && token.endsWith('**')) {
      parts.push(
        <strong key={keyIdx++} className="font-semibold text-zinc-100">
          {token.slice(2, -2)}
        </strong>
      );
    } else if (token.startsWith('`') && token.endsWith('`')) {
      parts.push(
        <code
          key={keyIdx++}
          className="rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 font-mono text-[11px] text-zinc-200"
        >
          {token.slice(1, -1)}
        </code>
      );
    } else if (token.startsWith('[') && token.endsWith(']')) {
      const label = token.slice(1, -1);
      parts.push(
        <span
          key={keyIdx++}
          className={`inline-block rounded border px-1.5 py-0.5 text-[10px] font-medium ${priorityBadgeClass(label)}`}
        >
          {label}
        </span>
      );
    }

    lastIndex = match.index + token.length;
  }

  if (lastIndex < text.length) {
    parts.push(text.slice(lastIndex));
  }

  return parts;
}

export function MarkdownPreview({ markdown }: MarkdownPreviewProps) {
  const lines = markdown.split(/\r?\n/);

  if (!markdown.trim()) {
    return (
      <div className="flex h-full min-h-[160px] items-center justify-center text-xs text-zinc-500">
        Write Markdown or upload a <code className="mx-1 font-mono">.md</code> file to see a preview.
      </div>
    );
  }

  return (
    <div className="space-y-2 text-xs leading-relaxed text-zinc-300">
      {lines.map((rawLine, idx) => {
        const line = rawLine.trim();
        if (!line) {
          return <div key={idx} className="h-1.5" />;
        }

        if (/^---+$/.test(line) || /^\*\*\*+$/.test(line)) {
          return <hr key={idx} className="my-2 border-white/[0.08]" />;
        }

        const headingMatch = /^(#{1,6})\s+(.+)$/.exec(line);
        if (headingMatch) {
          const level = headingMatch[1].length;
          const text = headingMatch[2].trim();
          const cls =
            level === 1
              ? 'border-b border-white/[0.08] pb-1.5 text-sm font-semibold text-zinc-100'
              : level === 2
                ? 'pt-1 text-[13px] font-semibold text-zinc-100'
                : 'pt-0.5 text-xs font-semibold text-zinc-200';
          return (
            <div key={idx} className={cls}>
              {renderInlineTokens(text)}
            </div>
          );
        }

        const checklistMatch = /^[-*]\s*\[([ xX/~])\]\s+(.+)$/.exec(line);
        if (checklistMatch) {
          const marker = checklistMatch[1];
          const isDone = marker === 'x' || marker === 'X';
          const isInProgress = marker === '/' || marker === '~';
          const body = checklistMatch[2].trim();

          return (
            <div
              key={idx}
              className="flex items-start gap-2 rounded-lg border border-white/[0.07] bg-[#111113] px-2.5 py-1.5"
            >
              <span
                className={`mt-0.5 flex h-4 w-4 shrink-0 items-center justify-center rounded border ${
                  isDone
                    ? 'border-emerald-500/40 bg-emerald-500/15 text-emerald-400'
                    : isInProgress
                      ? 'border-amber-500/40 bg-amber-500/15 text-amber-400'
                      : 'border-white/[0.15] bg-[#09090B] text-transparent'
                }`}
              >
                {isDone ? (
                  <Check className="h-2.5 w-2.5" />
                ) : isInProgress ? (
                  <Clock className="h-2.5 w-2.5" />
                ) : null}
              </span>
              <span
                className={`min-w-0 flex-1 ${
                  isDone ? 'text-zinc-500 line-through' : 'text-zinc-200'
                }`}
              >
                {renderInlineTokens(body)}
              </span>
            </div>
          );
        }

        const bulletMatch = /^[-*]\s+(.+)$/.exec(line);
        if (bulletMatch) {
          return (
            <div key={idx} className="flex items-start gap-2 pl-1">
              <span className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-zinc-500" />
              <span className="min-w-0 flex-1">{renderInlineTokens(bulletMatch[1])}</span>
            </div>
          );
        }

        if (line.startsWith('>')) {
          return (
            <blockquote
              key={idx}
              className="border-l-2 border-white/[0.18] pl-3 text-zinc-400 italic"
            >
              {renderInlineTokens(line.slice(1).trim())}
            </blockquote>
          );
        }

        return (
          <p key={idx} className="text-zinc-300">
            {renderInlineTokens(line)}
          </p>
        );
      })}
    </div>
  );
}
