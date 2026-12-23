import { useState } from 'react';
import { Check, Copy, GitPullRequest, ListTodo, Radio, RefreshCw } from 'lucide-react';
import { copyText } from '../../lib/clipboard';
import type { NotifyFn, ProjectDetailDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';

interface ProjectOverviewCardProps {
  detail: ProjectDetailDto;
  /** Owner of this project, or a system admin. */
  canOwn: boolean;
  onRegenerateCode: () => void;
  onNavigateTab?: (tab: 'radar' | 'plan' | 'devops') => void;
  onNotify?: NotifyFn;
}

export function ProjectOverviewCard({
  detail,
  canOwn,
  onRegenerateCode,
  onNavigateTab,
  onNotify,
}: ProjectOverviewCardProps) {
  const [copiedCode, setCopiedCode] = useState(false);
  const activeMemberCount = detail.members.filter((m) => m.status === 'Active').length;
  const invitedMemberCount = detail.members.length - activeMemberCount;

  async function handleCopyCode(code: string) {
    try {
      await copyText(code);
      setCopiedCode(true);
      onNotify?.('Invite code copied.', 'success');
      setTimeout(() => setCopiedCode(false), 1800);
    } catch {
      onNotify?.('Failed to copy invite code.', 'error');
    }
  }

  return (
    <SpotlightCard className="p-5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-base font-semibold text-zinc-100">{detail.name}</h2>
            <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] font-medium text-zinc-300">
              {detail.currentUserRole}
            </span>
          </div>
          <div className="mt-1.5 flex flex-wrap items-center gap-2 text-xs text-zinc-400">
            <code className="rounded border border-white/[0.07] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-300">
              {detail.repositoryName}
            </code>
            {detail.description && <span className="text-zinc-500">· {detail.description}</span>}
          </div>
        </div>

        {onNavigateTab && (
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => onNavigateTab('radar')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
            >
              <Radio className="h-3.5 w-3.5 text-emerald-400" />
              Live Radar
            </button>
            <button
              type="button"
              onClick={() => onNavigateTab('plan')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
            >
              <ListTodo className="h-3.5 w-3.5 text-zinc-400" />
              Project Plan
            </button>
          </div>
        )}
      </div>

      {/* 3 Metadata Tiles */}
      <div className="mt-5 grid gap-3 sm:grid-cols-3">
        <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
          <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Team Status</div>
          <div className="mt-1.5 flex items-baseline gap-2">
            <span className="tabular-nums text-sm font-semibold text-zinc-100">
              {detail.members.length} {detail.members.length === 1 ? 'member' : 'members'}
            </span>
            <span className="text-[11px] text-zinc-500">
              {activeMemberCount} active
              {invitedMemberCount > 0 ? ` · ${invitedMemberCount} pending` : ''}
            </span>
          </div>
        </div>

        <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
          <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Azure DevOps</div>
          <div className="mt-1.5 flex items-center justify-between gap-2 text-xs">
            {detail.azureDevOpsConfig?.isConfigured ? (
              <span className="inline-flex items-center gap-1.5 truncate text-emerald-400">
                <GitPullRequest className="h-3.5 w-3.5 shrink-0" />
                <span className="truncate font-mono">{detail.azureDevOpsConfig.repositoryName}</span>
              </span>
            ) : (
              <span className="text-zinc-500">Not connected</span>
            )}
            {onNavigateTab && (
              <button
                type="button"
                onClick={() => onNavigateTab('devops')}
                className="shrink-0 text-[11px] font-medium text-zinc-300 transition hover:text-white"
              >
                {detail.azureDevOpsConfig?.isConfigured ? 'Open' : 'Configure'}
              </button>
            )}
          </div>
        </div>

        <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
          <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Team Invite Code</div>
          <div className="mt-1 flex items-center justify-between gap-2">
            <code className="truncate font-mono text-sm font-semibold text-zinc-100">
              {detail.inviteCode}
            </code>
            <div className="flex shrink-0 items-center gap-1">
              <button
                type="button"
                onClick={() => void handleCopyCode(detail.inviteCode)}
                className="rounded-md border border-white/[0.08] bg-white/[0.04] p-1 text-zinc-300 transition hover:bg-white/[0.08]"
                title="Copy Code"
              >
                {copiedCode ? (
                  <Check className="h-3.5 w-3.5 text-emerald-400" />
                ) : (
                  <Copy className="h-3.5 w-3.5" />
                )}
              </button>
              {canOwn && (
                <button
                  type="button"
                  onClick={onRegenerateCode}
                  className="rounded-md border border-white/[0.08] bg-white/[0.04] p-1 text-zinc-300 transition hover:bg-white/[0.08]"
                  title="Regenerate Invite Code"
                >
                  <RefreshCw className="h-3.5 w-3.5" />
                </button>
              )}
            </div>
          </div>
        </div>
      </div>
    </SpotlightCard>
  );
}
