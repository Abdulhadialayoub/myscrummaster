import { useState } from 'react';
import { AlertTriangle, Check, Copy } from 'lucide-react';
import { copyText } from '../../lib/clipboard';
import { normalizeActivityStatus, type DeveloperActivitySummaryDto, type NotifyFn } from '../../lib/types';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import type { FileConflict } from './radarShared';

interface DeveloperDrawerProps {
  /** The open developer; null closes the drawer. */
  dev: DeveloperActivitySummaryDto | null;
  conflicts: FileConflict[];
  conflictFiles: Set<string>;
  onClose: () => void;
  onNotify?: NotifyFn;
}

export function DeveloperDrawer({ dev, conflicts, conflictFiles, onClose, onNotify }: DeveloperDrawerProps) {
  const [copiedBranch, setCopiedBranch] = useState(false);

  async function handleCopyBranchSync(branch: string) {
    const trimmed = branch.trim();
    if (!/^[A-Za-z0-9._/\-]+$/.test(trimmed)) {
      onNotify?.('Branch name was not copied because it contains unsafe characters.', 'error');
      return;
    }

    try {
      await copyText(`git fetch origin && git checkout -- ${trimmed}`);
      setCopiedBranch(true);
      onNotify?.('Branch command copied.', 'success');
      setTimeout(() => setCopiedBranch(false), 1800);
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  const devConflicts = dev
    ? conflicts.filter((c) => {
        const allFiles = [
          ...dev.modifiedFiles.map((f) => f.relativePath.toLowerCase()),
          ...dev.plannedFiles.map((f) => f.toLowerCase()),
        ];
        return allFiles.includes(c.file);
      })
    : [];

  return (
    <SlideOverDrawer
      open={dev !== null}
      title={dev ? dev.developerName || dev.developerEmail : ''}
      subtitle={dev ? `${dev.repositoryName} · ${dev.activeBranch}` : undefined}
      onClose={onClose}
    >
      {dev && (
        <div className="space-y-5 text-xs">
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
            <div className="flex items-center justify-between">
              <span className="font-mono text-zinc-300">{dev.developerEmail}</span>
              <span className="rounded-full border border-white/[0.08] bg-white/[0.04] px-2.5 py-0.5 font-medium text-zinc-200">
                {normalizeActivityStatus(dev.status)}
              </span>
            </div>
            <div className="mt-2 text-zinc-500">
              Last Heartbeat: {new Date(dev.lastHeartbeatUtc).toLocaleString('en-US')}
            </div>
          </div>

          {devConflicts.length > 0 && (
            <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-4">
              <div className="flex items-center gap-2 font-semibold text-red-400">
                <AlertTriangle className="h-4 w-4" />
                Conflict Warning ({devConflicts.length}{' '}
                {devConflicts.length === 1 ? 'file' : 'files'})
              </div>
              <ul className="mt-2 space-y-1.5 text-zinc-300">
                {devConflicts.map((c) => (
                  <li key={c.file}>
                    <code className="rounded border border-red-500/20 bg-[#09090B] px-1.5 py-0.5 font-mono text-red-300">
                      {c.file}
                    </code>{' '}
                    — {c.owners.join(', ')}
                  </li>
                ))}
              </ul>
            </div>
          )}

          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
            <div className="font-semibold text-zinc-100">Claimed Task (`msm_claim_task`)</div>
            <p className="mt-1.5 leading-relaxed text-zinc-400">
              {dev.claimedTaskSummary || 'No task claimed via MCP msm_claim_task yet.'}
            </p>
          </div>

          <div>
            <div className="mb-2 font-semibold text-zinc-300">
              Modified Files ({dev.modifiedFiles.length})
            </div>
            {dev.modifiedFiles.length === 0 ? (
              <p className="text-zinc-500">No modified files.</p>
            ) : (
              <div className="space-y-2">
                {dev.modifiedFiles.map((f) => {
                  const isConflict = conflictFiles.has(f.relativePath.toLowerCase());
                  return (
                    <div
                      key={f.relativePath}
                      className={`rounded-lg border px-3 py-2.5 ${
                        isConflict
                          ? 'border-red-500/25 bg-red-500/[0.06]'
                          : 'border-white/[0.07] bg-[#09090B]'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <code className="truncate font-mono text-zinc-200">{f.relativePath}</code>
                        <div className="flex shrink-0 items-center gap-1.5">
                          {(f.linesAdded !== undefined && f.linesAdded !== null) ||
                          (f.linesDeleted !== undefined && f.linesDeleted !== null) ? (
                            <span className="tabular-nums rounded border border-white/[0.06] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px]">
                              <span className="text-emerald-400">+{f.linesAdded ?? 0}</span>{' '}
                              <span className="text-red-400">-{f.linesDeleted ?? 0}</span>
                            </span>
                          ) : null}
                          <span
                            className={`rounded px-1.5 py-0.5 text-[10px] ${
                              f.isStaged
                                ? 'bg-emerald-500/10 text-emerald-400'
                                : 'bg-amber-500/10 text-amber-400'
                            }`}
                          >
                            {f.isStaged ? 'staged' : 'working'}
                          </span>
                          <span className="rounded bg-white/[0.06] px-1.5 py-0.5 text-[10px] text-zinc-400">
                            {f.changeType}
                          </span>
                        </div>
                      </div>

                      {f.changedSymbols && f.changedSymbols.length > 0 && (
                        <div className="mt-2 flex flex-wrap gap-1">
                          {f.changedSymbols.map((sym) => (
                            <code
                              key={sym}
                              className="rounded border border-white/[0.08] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px] text-zinc-300"
                            >
                              {sym}()
                            </code>
                          ))}
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            )}
          </div>

          {dev.plannedFiles.length > 0 && (
            <div>
              <div className="mb-2 font-semibold text-zinc-300">
                Planned Files ({dev.plannedFiles.length})
              </div>
              <div className="flex flex-wrap gap-1.5">
                {dev.plannedFiles.map((f) => (
                  <code
                    key={f}
                    className="rounded border border-dashed border-white/[0.12] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                  >
                    {f}
                  </code>
                ))}
              </div>
            </div>
          )}

          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="mb-2 flex items-center justify-between text-zinc-500">
              <span>Sync with This Branch</span>
              <button
                type="button"
                onClick={() => void handleCopyBranchSync(dev.activeBranch)}
                className="inline-flex items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.04] px-2 py-1 text-zinc-300 hover:bg-white/[0.08] hover:text-white"
              >
                {copiedBranch ? <Check className="h-3.5 w-3.5 text-emerald-400" /> : <Copy className="h-3.5 w-3.5" />}
                {copiedBranch ? 'Copied' : 'Copy'}
              </button>
            </div>
            <code className="block overflow-x-auto font-mono text-[11px] text-zinc-300">
              git fetch origin &amp;&amp; git checkout {dev.activeBranch}
            </code>
          </div>
        </div>
      )}
    </SlideOverDrawer>
  );
}
