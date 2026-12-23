import { Bot } from 'lucide-react';
import { MCP_SCENARIOS } from './demoData';

interface DemoMcpViewProps {
  selectedScenario: (typeof MCP_SCENARIOS)[number];
  onSelectScenario: (id: string) => void;
}

export function DemoMcpView({ selectedScenario, onSelectScenario }: DemoMcpViewProps) {
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
        <span className="text-zinc-400">
          Pick a sample overlap check from Antigravity, Cursor, or Claude Code:
        </span>
      </div>

      <div className="flex flex-wrap gap-2">
        {MCP_SCENARIOS.map((sc) => {
          const active = sc.id === selectedScenario.id;
          return (
            <button
              key={sc.id}
              type="button"
              onClick={() => onSelectScenario(sc.id)}
              className={`rounded-lg border px-3 py-1.5 text-left text-xs transition ${
                active
                  ? 'border-white/25 bg-white/[0.08] text-white'
                  : 'border-white/[0.07] bg-[#111113] text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200'
              }`}
            >
              {sc.prompt}
            </button>
          );
        })}
      </div>

      <div className="rounded-xl border border-white/[0.08] bg-[#111113] p-4">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-white/[0.06] pb-3">
          <div className="flex items-center gap-2 text-xs font-medium text-zinc-200">
            <Bot className="h-4 w-4 text-emerald-400" />
            MCP Tool Call:{' '}
            <code className="font-mono text-zinc-100">{selectedScenario.toolName}()</code>
          </div>
          <span className="rounded-full border border-emerald-500/25 bg-emerald-500/[0.08] px-2.5 py-0.5 font-mono text-[11px] text-emerald-400">
            Match: {selectedScenario.score}
          </span>
        </div>

        <div className="mt-3 space-y-2.5 text-xs">
          <div className="flex flex-wrap items-center gap-2 text-zinc-400">
            <span>Affected Teammate:</span>
            <span className="rounded border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-medium text-zinc-200">
              {selectedScenario.matchedOwner}
            </span>
            <span className="font-mono text-[11px] text-zinc-500">
              ({selectedScenario.matchedBranch})
            </span>
          </div>
          <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 leading-relaxed text-zinc-300">
            {selectedScenario.agentReply}
          </div>
        </div>
      </div>
    </div>
  );
}
