import { useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import {
  Bot,
  ListTodo,
  Monitor,
  Play,
  Radio,
  Square,
  Volume2,
  VolumeX,
} from 'lucide-react';
import {
  isSoundEnabled,
  playActivitySound,
  playConflictSound,
  playMemberJoinedSound,
  playSuccessSound,
} from '../lib/sound';
import {
  DEMO_DEVELOPERS,
  DEMO_LIVE_EVENTS,
  MCP_SCENARIOS,
  TOUR_INTERVAL_MS,
  TOUR_STEPS,
  type DemoTeamEvent,
  type DemoViewKey,
} from './demo/demoData';
import { BrandLogo } from './BrandLogo';
import { DemoMcpView } from './demo/DemoMcpView';
import { DemoPlanView } from './demo/DemoPlanView';
import { DemoRadarView } from './demo/DemoRadarView';
import { DemoTrayView } from './demo/DemoTrayView';
import { useDemoPlan } from './demo/useDemoPlan';

export function InteractiveProductDemo() {
  const [activeView, setActiveView] = useState<DemoViewKey>('radar');
  const [selectedDevId, setSelectedDevId] = useState<string>('abdulhadi');
  const [selectedEventIdx, setSelectedEventIdx] = useState<number>(0);
  const [selectedPromptId, setSelectedPromptId] = useState<string>('auth');
  const [trayConflictMode, setTrayConflictMode] = useState<boolean>(true);
  const [traySoundOn, setTraySoundOn] = useState<boolean>(true);
  const [demoSoundOn, setDemoSoundOn] = useState<boolean>(() => isSoundEnabled());
  const [tourPlaying, setTourPlaying] = useState<boolean>(false);
  const [tourStepIdx, setTourStepIdx] = useState<number>(0);

  const stageRef = useRef<HTMLDivElement>(null);

  const plan = useDemoPlan(demoSoundOn, stopTour);
  const selectedDev = DEMO_DEVELOPERS.find((d) => d.id === selectedDevId) ?? DEMO_DEVELOPERS[0];
  const selectedEvent = DEMO_LIVE_EVENTS[selectedEventIdx] ?? DEMO_LIVE_EVENTS[0];
  const selectedScenario =
    MCP_SCENARIOS.find((s) => s.id === selectedPromptId) ?? MCP_SCENARIOS[0];
  const activeTourStep = TOUR_STEPS[tourStepIdx] ?? TOUR_STEPS[0];

  useEffect(() => {
    if (!tourPlaying) return;
    const step = TOUR_STEPS[tourStepIdx] ?? TOUR_STEPS[0];
    setActiveView(step.view);
    if (step.view === 'radar') {
      setSelectedDevId('abdulhadi');
      setSelectedEventIdx(0);
    } else if (step.view === 'mcp') {
      setSelectedPromptId('auth');
    } else if (step.view === 'tray') {
      setTrayConflictMode(true);
    }
  }, [tourPlaying, tourStepIdx]);

  useEffect(() => {
    if (!tourPlaying) return;
    const intervalId = window.setInterval(() => {
      setTourStepIdx((prev) => (prev + 1) % TOUR_STEPS.length);
    }, TOUR_INTERVAL_MS);
    return () => window.clearInterval(intervalId);
  }, [tourPlaying]);

  useEffect(() => {
    const el = stageRef.current;
    if (!el || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    gsap.fromTo(
      el,
      { opacity: 0, y: 8 },
      { opacity: 1, y: 0, duration: 0.24, ease: 'power2.out', clearProps: 'transform' }
    );
  }, [activeView]);

  function playDemoEventSound(kind: DemoTeamEvent['kind']) {
    if (!demoSoundOn) return;

    switch (kind) {
      case 'conflict':
        playConflictSound(true);
        break;
      case 'member':
        playMemberJoinedSound(true);
        break;
      case 'activity':
        playActivitySound(true);
        break;
      case 'plan':
        playSuccessSound(true);
        break;
    }
  }

  function stopTour() {
    if (tourPlaying) setTourPlaying(false);
  }

  function toggleTour() {
    if (tourPlaying) {
      setTourPlaying(false);
      return;
    }
    setTourStepIdx(0);
    setTourPlaying(true);
  }

  function selectViewManually(view: DemoViewKey) {
    stopTour();
    setActiveView(view);
  }

  function showNextDemoEvent() {
    stopTour();
    const nextIndex = (selectedEventIdx + 1) % DEMO_LIVE_EVENTS.length;
    const nextEvent = DEMO_LIVE_EVENTS[nextIndex];
    setSelectedEventIdx(nextIndex);
    if (nextEvent) playDemoEventSound(nextEvent.kind);
  }

  function toggleDemoSound() {
    const next = !demoSoundOn;
    setDemoSoundOn(next);
    if (next) playActivitySound(true);
  }

  function toggleTraySound() {
    const next = !traySoundOn;
    setTraySoundOn(next);
    if (next) playDemoEventSound(trayConflictMode ? 'conflict' : 'member');
  }

  function toggleTrayScenario() {
    stopTour();
    const next = !trayConflictMode;
    setTrayConflictMode(next);
    if (traySoundOn) playDemoEventSound(next ? 'conflict' : 'member');
  }

  const views: { key: DemoViewKey; label: string; icon: typeof Radio }[] = [
    { key: 'radar', label: 'Live Radar', icon: Radio },
    { key: 'plan', label: 'Project Plan', icon: ListTodo },
    { key: 'mcp', label: 'AI Agent (MCP)', icon: Bot },
    { key: 'tray', label: 'Windows Tray', icon: Monitor },
  ];

  return (
    <div className="msm-demo-shell mx-auto w-full max-w-6xl overflow-hidden rounded-2xl border border-white/[0.10] bg-[#0C0C0E] shadow-[0_32px_90px_-24px_rgba(0,0,0,0.85)]">
      {/* Top Window Chrome + Demo Tab Switcher */}
      <div className="flex flex-wrap items-center justify-between gap-2.5 border-b border-white/[0.08] bg-[#111113] px-3 py-2.5 sm:px-4 sm:py-3">
        <div className="flex min-w-0 items-center gap-2.5">
          <div className="flex shrink-0 items-center gap-1.5" aria-hidden="true">
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
            <span className="h-2.5 w-2.5 rounded-full border border-white/[0.14] bg-white/[0.08]" />
          </div>
          <span className="inline-flex min-w-0 items-center gap-1.5 rounded-full border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 font-mono text-[10px] text-zinc-400">
            <span
              aria-hidden="true"
              className="h-1.5 w-1.5 shrink-0 rounded-full bg-emerald-400"
            />
            <span className="truncate">msm.local/workspace · SignalR Live</span>
          </span>
        </div>

        {/* Guided Tour & Audio Controls */}
        <div className="flex shrink-0 items-center gap-1.5 xl:order-3">
          <button
            type="button"
            onClick={toggleTour}
            aria-pressed={tourPlaying}
            aria-label={tourPlaying ? 'Stop guided product tour' : 'Start guided product tour'}
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-[11px] font-medium transition ${
              tourPlaying
                ? 'border-emerald-500/35 bg-emerald-500/[0.12] text-emerald-300 hover:border-emerald-500/50'
                : 'border-white/[0.12] bg-white/[0.04] text-zinc-200 hover:border-white/[0.22] hover:bg-white/[0.08]'
            }`}
          >
            {tourPlaying ? (
              <>
                <Square className="h-2.5 w-2.5 fill-current" />
                <span>Stop Tour</span>
              </>
            ) : (
              <>
                <Play className="h-2.5 w-2.5 fill-current text-emerald-400" />
                <span>Auto-Play Tour</span>
              </>
            )}
          </button>

          <button
            type="button"
            onClick={toggleDemoSound}
            aria-pressed={demoSoundOn}
            aria-label={demoSoundOn ? 'Mute demo alert sounds' : 'Unmute demo alert sounds'}
            title={demoSoundOn ? 'Mute demo sounds' : 'Unmute demo sounds'}
            className={`inline-flex items-center gap-1.5 rounded-full border px-2 py-1 text-[11px] transition sm:px-2.5 ${
              demoSoundOn
                ? 'border-emerald-500/25 bg-emerald-500/[0.08] text-emerald-400 hover:border-emerald-500/40'
                : 'border-white/[0.10] bg-white/[0.04] text-zinc-400 hover:text-zinc-200'
            }`}
          >
            {demoSoundOn ? <Volume2 className="h-3 w-3" /> : <VolumeX className="h-3 w-3" />}
            <span className="hidden sm:inline">{demoSoundOn ? 'Sound On' : 'Muted'}</span>
          </button>
        </div>

        {/* Interactive Feature Switcher */}
        <div
          role="tablist"
          aria-label="Interactive product views"
          className="flex w-full flex-wrap items-center gap-1 rounded-lg border border-white/[0.08] bg-[#09090B] p-1 xl:order-2 xl:w-auto"
        >
          {views.map((v) => {
            const Icon = v.icon;
            const active = activeView === v.key;
            return (
              <button
                key={v.key}
                type="button"
                role="tab"
                aria-selected={active}
                onClick={() => selectViewManually(v.key)}
                className={`inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs font-medium transition ${
                  active
                    ? 'bg-zinc-100 text-zinc-950'
                    : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-100'
                }`}
              >
                <Icon className="h-3 w-3 shrink-0" />
                <span>{v.label}</span>
              </button>
            );
          })}
        </div>
      </div>

      {/* Slim Guided Tour Caption & 4-Segment Progress Bar */}
      {tourPlaying && (
        <div
          role="status"
          aria-live="polite"
          className="flex flex-wrap items-center justify-between gap-2.5 border-b border-white/[0.08] bg-[#0D0D0F] px-3.5 py-2 sm:px-4"
        >
          <div className="flex min-w-0 items-center gap-2 text-xs text-zinc-200">
            <span className="relative flex h-2 w-2 shrink-0" aria-hidden="true">
              <span className="msm-pulse-ring absolute inline-flex h-full w-full rounded-full bg-emerald-400" />
              <span className="relative inline-flex h-2 w-2 rounded-full bg-emerald-400" />
            </span>
            <span className="min-w-0 break-words font-medium">{activeTourStep.caption}</span>
          </div>

          <div
            className="flex shrink-0 items-center gap-1.5"
            aria-label={`Guided tour step ${tourStepIdx + 1} of ${TOUR_STEPS.length}`}
          >
            {TOUR_STEPS.map((step, idx) => (
              <span
                key={step.view}
                aria-hidden="true"
                className={`h-1.5 w-6 rounded-full transition-colors duration-300 sm:w-7 ${
                  idx === tourStepIdx
                    ? 'bg-emerald-400'
                    : idx < tourStepIdx
                      ? 'bg-emerald-400/40'
                      : 'bg-white/[0.12]'
                }`}
              />
            ))}
          </div>
        </div>
      )}

      {/* Product Stage */}
      <div className="grid min-h-[430px] lg:grid-cols-12">
        {/* Mini App Sidebar */}
        <aside className="hidden border-r border-white/[0.07] bg-[#0A0A0C] p-4 lg:col-span-3 lg:flex lg:flex-col lg:justify-between">
          <div>
            <div className="mb-4 flex items-center gap-2 px-2">
              <div className="flex h-6 w-6 items-center justify-center rounded-md border border-white/[0.10] bg-[#111113] text-zinc-100">
                <BrandLogo className="h-3.5 w-3.5" />
              </div>
              <div>
                <span className="text-xs font-semibold text-zinc-100">MyScrumMaster</span>
                <div className="font-mono text-[10px] text-zinc-500">3 members · live stream</div>
              </div>
            </div>
            <div className="px-2 pb-2 text-[10px] font-semibold uppercase tracking-wider text-zinc-500">
              Workspace
            </div>
            <div className="space-y-1">
              {views.map((v) => {
                const Icon = v.icon;
                const active = activeView === v.key;
                return (
                  <button
                    key={v.key}
                    type="button"
                    onClick={() => selectViewManually(v.key)}
                    className={`flex w-full items-center justify-between rounded-lg px-2.5 py-2 text-xs transition ${
                      active
                        ? 'bg-white/[0.08] font-medium text-white'
                        : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-200'
                    }`}
                  >
                    <span className="inline-flex items-center gap-2">
                      <Icon className="h-3.5 w-3.5" />
                      {v.label}
                    </span>
                    {v.key === 'radar' && (
                      <span className="rounded bg-red-500/15 px-1.5 py-0.5 text-[10px] text-red-400">
                        1 Conflict
                      </span>
                    )}
                  </button>
                );
              })}
            </div>
          </div>

          <div className="space-y-2">
            <div className="rounded-lg border border-white/[0.06] bg-[#111113] p-2.5 text-[11px] text-zinc-400">
              <div className="flex items-center justify-between text-zinc-200">
                <span className="font-medium">Team Pulse</span>
                <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
              </div>
              <p className="mt-1 text-[10px] text-zinc-500">
                Abdulhadi and Furkan Melih are actively coding · Muratcan just joined.
              </p>
            </div>
          </div>
        </aside>

        {/* Interactive Content Stage */}
        <div ref={stageRef} className="min-w-0 p-4 sm:p-5 lg:col-span-9">
          {activeView === 'radar' && (
            <DemoRadarView
              selectedDev={selectedDev}
              selectedEvent={selectedEvent}
              soundOn={demoSoundOn}
              onSelectDeveloper={(id) => {
                stopTour();
                setSelectedDevId(id);
              }}
              onNextEvent={showNextDemoEvent}
              onPlaySound={playDemoEventSound}
            />
          )}
          {activeView === 'plan' && <DemoPlanView plan={plan} />}
          {activeView === 'mcp' && (
            <DemoMcpView
              selectedScenario={selectedScenario}
              onSelectScenario={(id) => {
                stopTour();
                setSelectedPromptId(id);
              }}
            />
          )}
          {activeView === 'tray' && (
            <DemoTrayView
              conflictMode={trayConflictMode}
              soundOn={traySoundOn}
              onToggleSound={toggleTraySound}
              onToggleScenario={toggleTrayScenario}
              onPlaySound={playDemoEventSound}
            />
          )}
        </div>
      </div>
    </div>
  );
}
