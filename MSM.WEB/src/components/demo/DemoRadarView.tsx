import { Activity, AlertTriangle, FileCode2, ListTodo, Play, UserPlus } from 'lucide-react';
import { DEMO_DEVELOPERS, type DemoDeveloper, type DemoTeamEvent } from './demoData';

interface DemoRadarViewProps {
  selectedDev: DemoDeveloper;
  selectedEvent: DemoTeamEvent;
  soundOn: boolean;
  onSelectDeveloper: (id: string) => void;
  onNextEvent: () => void;
  onPlaySound: (kind: DemoTeamEvent['kind']) => void;
}

export function DemoRadarView({
  selectedDev,
  selectedEvent,
  soundOn,
  onSelectDeveloper,
  onNextEvent,
  onPlaySound,
}: DemoRadarViewProps) {
  return (
    <div className="space-y-4">
      {/* Live Event Banner + Event Switcher */}
      <div className="flex flex-col gap-2 rounded-xl border border-white/[0.08] bg-[#111113] p-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex min-w-0 items-center gap-2 text-xs">
            {selectedEvent.kind === 'conflict' && (
              <AlertTriangle className="h-3.5 w-3.5 shrink-0 text-red-400" />
            )}
            {selectedEvent.kind === 'member' && (
              <UserPlus className="h-3.5 w-3.5 shrink-0 text-emerald-400" />
            )}
            {selectedEvent.kind === 'activity' && (
              <Activity className="h-3.5 w-3.5 shrink-0 text-amber-400" />
            )}
            {selectedEvent.kind === 'plan' && (
              <ListTodo className="h-3.5 w-3.5 shrink-0 text-zinc-200" />
            )}
            <span className="truncate font-medium text-zinc-100">
              {selectedEvent.title}
            </span>
          </div>
          <div className="flex flex-wrap items-center gap-1.5">
            <button
              type="button"
              onClick={() => onPlaySound(selectedEvent.kind)}
              disabled={!soundOn}
              title={
                soundOn
                  ? 'Preview this alert sound'
                  : 'Demo audio is muted · unmute first'
              }
              className="inline-flex items-center gap-1 rounded-full border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] text-zinc-400 transition hover:border-emerald-500/30 hover:text-emerald-300 disabled:cursor-not-allowed disabled:opacity-45"
            >
              <Play className="h-2.5 w-2.5" />
              {selectedEvent.soundLabel}
            </button>
            <button
              type="button"
              onClick={onNextEvent}
              className="rounded-md border border-white/[0.10] bg-white/[0.04] px-2 py-1 text-[10px] font-medium text-zinc-200 transition hover:bg-white/[0.08]"
            >
              Next Event →
            </button>
          </div>
        </div>
        <p className="text-[11px] text-zinc-400">{selectedEvent.detail}</p>
      </div>

      <div className="grid gap-4 lg:grid-cols-12">
        <div className="min-w-0 space-y-2 lg:col-span-6">
          {DEMO_DEVELOPERS.map((dev) => {
            const isSelected = dev.id === selectedDev.id;
            const hasConflict = dev.files.some((f) => f.conflict);
            return (
              <button
                key={dev.id}
                type="button"
                onClick={() => onSelectDeveloper(dev.id)}
                className={`w-full rounded-xl border p-3 text-left transition ${
                  isSelected
                    ? 'border-white/25 bg-[#141417]'
                    : 'border-white/[0.07] bg-[#111113] hover:border-white/[0.15]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="flex min-w-0 items-center gap-2.5">
                    <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[10px] font-semibold text-zinc-200">
                      {dev.initials}
                    </div>
                    <div className="min-w-0">
                      <div className="text-xs font-medium text-zinc-100">{dev.name}</div>
                      <div className="truncate font-mono text-[10px] text-zinc-500">
                        {dev.branch}
                      </div>
                    </div>
                  </div>
                  <div className="flex shrink-0 items-center gap-1.5">
                    {hasConflict && (
                      <span className="rounded border border-red-500/25 bg-red-500/[0.08] px-1.5 py-0.5 text-[10px] text-red-400">
                        Conflict
                      </span>
                    )}
                    <span className="inline-flex items-center gap-1 rounded-full border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] text-zinc-300">
                      <span
                        className={`h-1.5 w-1.5 rounded-full ${
                          dev.status === 'Active' ? 'bg-emerald-400' : 'bg-amber-400'
                        }`}
                      />
                      {dev.statusLabel}
                    </span>
                  </div>
                </div>
                <p className="mt-1.5 truncate text-[11px] text-zinc-400">{dev.task}</p>
              </button>
            );
          })}
        </div>

        {/* Inline Inspector */}
        <div className="min-w-0 rounded-xl border border-white/[0.08] bg-[#111113] p-4 lg:col-span-6">
          <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] pb-3">
            <div className="min-w-0">
              <div className="truncate text-xs font-semibold text-zinc-100">
                {selectedDev.name} · Code Metadata
              </div>
              <div className="truncate font-mono text-[10px] text-zinc-500">
                {selectedDev.email} · {selectedDev.lastPulse}
              </div>
            </div>
            <span className="shrink-0 rounded border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-[10px] text-zinc-300">
              {selectedDev.branch}
            </span>
          </div>

          <div className="mt-3 rounded-lg border border-white/[0.06] bg-[#09090B] p-2.5 text-[11px] text-zinc-300">
            <span className="text-zinc-500">Active Work:</span> {selectedDev.task}
          </div>

          <div className="mt-3 space-y-2">
            <div className="text-[11px] font-medium text-zinc-400">
              Touched Files &amp; Symbols (No raw code uploaded)
            </div>
            {selectedDev.files.map((f) => (
              <div
                key={f.path}
                className={`rounded-lg border p-2.5 text-xs ${
                  f.conflict
                    ? 'border-red-500/25 bg-red-500/[0.06]'
                    : 'border-white/[0.07] bg-[#09090B]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <code className="inline-flex min-w-0 items-center gap-1.5 truncate font-mono text-[11px] text-zinc-200">
                    <FileCode2 className="h-3 w-3 shrink-0 text-zinc-500" />
                    <span className="truncate">{f.path}</span>
                  </code>
                  <span className="shrink-0 tabular-nums font-mono text-[10px]">
                    <span className="text-emerald-400">+{f.added}</span>{' '}
                    <span className="text-red-400">-{f.deleted}</span>
                  </span>
                </div>
                <div className="mt-1.5 flex flex-wrap gap-1">
                  {f.symbols.map((sym) => (
                    <code
                      key={sym}
                      className="rounded border border-white/[0.08] bg-[#111113] px-1.5 py-0.5 font-mono text-[10px] text-zinc-400"
                    >
                      {sym}()
                    </code>
                  ))}
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
