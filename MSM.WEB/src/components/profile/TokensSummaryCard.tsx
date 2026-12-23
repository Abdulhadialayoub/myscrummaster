import { KeyRound } from 'lucide-react';
import { SpotlightCard } from '../reactbits/SpotlightCard';

interface TokensSummaryCardProps {
  activePatCount: number;
  onOpenTokens: () => void;
}

export function TokensSummaryCard({ activePatCount, onOpenTokens }: TokensSummaryCardProps) {
  return (
    <SpotlightCard className="p-6 xl:col-span-5">
      <div className="flex items-start gap-3">
        <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
          <KeyRound className="h-4 w-4 text-zinc-300" />
        </div>
        <div>
          <h3 className="text-sm font-semibold text-zinc-100">
            Personal Access Tokens (PAT)
          </h3>
          <p className="mt-0.5 text-xs text-zinc-400">
            Long-lived tokens for the terminal watcher and AI agent MCP integrations.
          </p>
        </div>
      </div>

      <div className="mt-5 rounded-xl border border-white/[0.07] bg-[#09090B] p-4 text-xs">
        <div className="text-[11px] text-zinc-500">Active PAT Count</div>
        <div className="mt-1 tabular-nums text-2xl font-semibold text-zinc-100">
          {activePatCount}
        </div>
        <p className="mt-2 leading-relaxed text-zinc-400">
          For security, only SHA-256 hashes are stored; you can revoke tokens for unused
          devices at any time.
        </p>
        <button
          type="button"
          onClick={onOpenTokens}
          className="mt-4 inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
        >
          <KeyRound className="h-3.5 w-3.5" />
          <span>Manage Tokens</span>
        </button>
      </div>
    </SpotlightCard>
  );
}
