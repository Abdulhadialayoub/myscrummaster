import { AlertTriangle, Check, ShieldCheck, Volume2, VolumeX } from 'lucide-react';
import type { DemoTeamEvent } from './demoData';

interface DemoTrayViewProps {
  conflictMode: boolean;
  soundOn: boolean;
  onToggleSound: () => void;
  onToggleScenario: () => void;
  onPlaySound: (kind: DemoTeamEvent['kind']) => void;
}

export function DemoTrayView({
  conflictMode,
  soundOn,
  onToggleSound,
  onToggleScenario,
  onPlaySound,
}: DemoTrayViewProps) {
  return (
    <div className="flex flex-col justify-between gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
        <span className="text-zinc-400">
          Background <code className="font-mono text-zinc-200">msm-tray.exe</code> desktop
          notifications and sound controls
        </span>
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={onToggleSound}
            aria-pressed={soundOn}
            className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.08]"
          >
            {soundOn ? (
              <Volume2 className="h-3.5 w-3.5 text-emerald-400" />
            ) : (
              <VolumeX className="h-3.5 w-3.5 text-zinc-500" />
            )}
            Sound: {soundOn ? 'On' : 'Muted'}
          </button>
          <button
            type="button"
            onClick={onToggleScenario}
            className="rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.08]"
          >
            Scenario: {conflictMode ? 'Conflict Alert' : 'Muratcan Joined'}
          </button>
        </div>
      </div>

      <div className="flex flex-col items-end justify-end rounded-xl border border-white/[0.07] bg-[#09090B] p-5">
        <div className="w-full max-w-sm space-y-3">
          {/* Native Balloon Notification */}
          {conflictMode ? (
            <div className="w-full rounded-xl border border-red-500/25 bg-[#141417] p-3.5 shadow-xl">
              <div className="flex items-center justify-between gap-2 text-xs font-semibold text-red-400">
                <span className="inline-flex items-center gap-2">
                  <AlertTriangle className="h-3.5 w-3.5" />
                  MyScrumMaster — Conflict Warning
                </span>
                {soundOn && (
                  <button
                    type="button"
                    onClick={() => onPlaySound('conflict')}
                    title="Preview alert tone"
                    className="rounded bg-red-500/15 px-1.5 py-0.5 text-[10px] font-normal transition hover:bg-red-500/25"
                  >
                    Exclamation Tone
                  </button>
                )}
              </div>
              <p className="mt-1 text-xs text-zinc-300">
                Abdulhadi and Furkan Melih are making parallel edits to{' '}
                <code className="font-mono text-zinc-100">Services/AuthService.cs</code>.
              </p>
            </div>
          ) : (
            <div className="w-full rounded-xl border border-emerald-500/25 bg-[#141417] p-3.5 shadow-xl">
              <div className="flex items-center justify-between gap-2 text-xs font-semibold text-emerald-400">
                <span className="inline-flex items-center gap-2">
                  <ShieldCheck className="h-3.5 w-3.5" />
                  MyScrumMaster — Team Synced
                </span>
                {soundOn && (
                  <button
                    type="button"
                    onClick={() => onPlaySound('member')}
                    title="Preview welcome tone"
                    className="rounded bg-emerald-500/15 px-1.5 py-0.5 text-[10px] font-normal transition hover:bg-emerald-500/25"
                  >
                    Asterisk Tone
                  </button>
                )}
              </div>
              <p className="mt-1 text-xs text-zinc-300">
                Muratcan connected to the project · Abdulhadi and Furkan Melih are actively coding.
              </p>
            </div>
          )}

          {/* Context Menu Mockup */}
          <div className="w-full rounded-xl border border-white/[0.10] bg-[#161618] p-1.5 text-xs shadow-2xl">
            <div className="px-2.5 py-1.5 text-[11px] text-zinc-500">
              {conflictMode
                ? 'MSM · 1 file conflict (AuthService.cs)'
                : 'MSM · Connected (3 members · Watcher: myscrummaster)'}
            </div>
            <div className="my-1 h-px bg-white/[0.06]" />
            <div className="rounded-lg bg-white/[0.05] px-2.5 py-1.5 text-zinc-100">
              Open Dashboard
            </div>
            <div className="px-2.5 py-1.5 text-zinc-300">
              Watcher Active (myscrummaster)
            </div>
            <div className="flex items-center justify-between px-2.5 py-1.5 text-zinc-300">
              <span>Sound Alerts</span>
              <span className="inline-flex items-center gap-1 font-mono text-[10px] text-emerald-400">
                {soundOn ? (
                  <>
                    <Check className="h-3 w-3" />
                    On
                  </>
                ) : (
                  <span className="text-zinc-500">Off</span>
                )}
              </span>
            </div>
            <div className="px-2.5 py-1.5 text-zinc-400">Refresh Now</div>
          </div>
        </div>

        {/* Taskbar Strip */}
        <div className="mt-4 flex w-full items-center justify-end gap-3 border-t border-white/[0.07] pt-3">
          <div className="inline-flex items-center gap-2 rounded-md border border-white/[0.08] bg-[#141417] px-2.5 py-1">
            <span
              className={`h-2.5 w-2.5 rounded-full ${
                conflictMode ? 'bg-red-400' : 'bg-emerald-400'
              }`}
            />
            <span className="font-mono text-[10px] text-zinc-200">msm-tray</span>
          </div>
          <span className="font-mono text-[10px] text-zinc-500">EN · System Tray</span>
        </div>
      </div>
    </div>
  );
}
