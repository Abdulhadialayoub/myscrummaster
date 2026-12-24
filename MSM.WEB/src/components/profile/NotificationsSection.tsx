import {
  Activity,
  AlertTriangle,
  GitPullRequest,
  ListTodo,
  Monitor,
  RotateCcw,
  Terminal,
  UserPlus,
  Volume2,
  VolumeX,
} from 'lucide-react';
import { useSoundSettings } from '../../hooks/useSoundSettings';
import {
  playActivitySound,
  playConflictSound,
  playMemberJoinedSound,
  playNotificationSound,
  playSuccessSound,
  type NotificationPreferenceKey,
} from '../../lib/sound';
import type { NotifyFn } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';

interface SoundCategory {
  key: NotificationPreferenceKey;
  title: string;
  desc: string;
  icon: typeof Activity;
  iconClass: string;
  onTest: () => void;
}

const SOUND_CATEGORIES: SoundCategory[] = [
  {
    key: 'conflict',
    title: 'File & Parallel Work Conflicts',
    desc: 'Plays a distinct alert tone when teammates edit the same file or conflicting branches.',
    icon: AlertTriangle,
    iconClass: 'text-red-400',
    onTest: () => playConflictSound(true),
  },
  {
    key: 'memberJoined',
    title: 'New Team Member Joined',
    desc: 'Plays a warm welcome chime when someone joins the project via invite code or member add.',
    icon: UserPlus,
    iconClass: 'text-emerald-400',
    onTest: () => playMemberJoinedSound(true),
  },
  {
    key: 'activity',
    title: 'Live Coding & Task Claims',
    desc: 'Notifies you when a teammate starts modifying files or claims a task.',
    icon: Activity,
    iconClass: 'text-amber-400',
    onTest: () => playActivitySound(true),
  },
  {
    key: 'devops',
    title: 'Azure DevOps Push & Pull Requests',
    desc: 'Plays a brief notification chime when a new push or PR arrives in the remote repo.',
    icon: GitPullRequest,
    iconClass: 'text-zinc-200',
    onTest: () => playNotificationSound(true),
  },
  {
    key: 'additions',
    title: 'Plan Updates & Save Confirmations',
    desc: 'Plays a confirmation chime when tasks are created or moved, or when settings are saved.',
    icon: ListTodo,
    iconClass: 'text-emerald-300',
    onTest: () => playSuccessSound(true),
  },
];

export function NotificationsSection({ onNotify }: { onNotify?: NotifyFn }) {
  const { soundEnabled, setSoundEnabled, preferences, setPreference, resetPreferences } =
    useSoundSettings();

  return (
    <div className="grid gap-5 xl:grid-cols-12">
      <SpotlightCard className="p-6 xl:col-span-7">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.06] pb-4">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
              {soundEnabled ? (
                <Volume2 className="h-4 w-4 text-emerald-400" />
              ) : (
                <VolumeX className="h-4 w-4 text-zinc-500" />
              )}
            </div>
            <div>
              <h2 className="text-sm font-semibold text-zinc-100">
                Sound &amp; Notification Preferences
              </h2>
              <p className="mt-0.5 text-xs text-zinc-400">
                Choose which team events play sound alerts.
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              role="switch"
              aria-checked={soundEnabled}
              onClick={() => setSoundEnabled(!soundEnabled)}
              className={`inline-flex items-center gap-2 rounded-lg border px-3 py-1.5 text-xs font-medium transition ${
                soundEnabled
                  ? 'border-emerald-500/30 bg-emerald-500/10 text-emerald-300'
                  : 'border-white/[0.10] bg-[#09090B] text-zinc-400'
              }`}
            >
              <span
                className={`h-2 w-2 rounded-full ${
                  soundEnabled ? 'bg-emerald-400' : 'bg-zinc-600'
                }`}
              />
              {soundEnabled ? 'Master Sound On' : 'Master Sound Muted'}
            </button>
            <button
              type="button"
              onClick={() => {
                resetPreferences();
                onNotify?.('Notification preferences reset to defaults.', 'info');
              }}
              title="Reset to Defaults"
              className="inline-flex items-center gap-1 rounded-lg border border-white/[0.08] bg-[#09090B] px-2.5 py-1.5 text-[11px] text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
            >
              <RotateCcw className="h-3 w-3" />
              <span>Reset</span>
            </button>
          </div>
        </div>

        {!soundEnabled && (
          <div className="mt-4 rounded-lg border border-amber-500/25 bg-amber-500/[0.07] px-3 py-2 text-xs text-amber-300">
            Master sound is currently muted. You can still customize individual categories and
            preview them with &ldquo;Test&rdquo;.
          </div>
        )}

        <div className="mt-4 space-y-2.5">
          {SOUND_CATEGORIES.map((item) => {
            const Icon = item.icon;
            const checked = preferences[item.key];
            return (
              <div
                key={item.key}
                className="flex flex-col justify-between gap-3 rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5 sm:flex-row sm:items-center"
              >
                <div className="flex min-w-0 items-start gap-3">
                  <Icon className={`mt-0.5 h-4 w-4 shrink-0 ${item.iconClass}`} />
                  <div className="min-w-0">
                    <div className="text-xs font-medium text-zinc-100">{item.title}</div>
                    <p className="mt-0.5 text-[11px] leading-relaxed text-zinc-500">
                      {item.desc}
                    </p>
                  </div>
                </div>

                <div className="flex shrink-0 items-center gap-2">
                  <button
                    type="button"
                    onClick={item.onTest}
                    className="rounded-lg border border-white/[0.09] bg-[#111113] px-2.5 py-1.5 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:text-white"
                  >
                    Test
                  </button>
                  <button
                    type="button"
                    role="switch"
                    aria-checked={checked}
                    onClick={() => setPreference(item.key, !checked)}
                    className={`inline-flex min-w-[72px] items-center justify-center rounded-lg border px-2.5 py-1.5 text-[11px] font-medium transition ${
                      checked
                        ? 'border-emerald-500/30 bg-emerald-500/10 text-emerald-300'
                        : 'border-white/[0.08] bg-[#111113] text-zinc-500'
                    }`}
                  >
                    {checked ? 'On' : 'Off'}
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      </SpotlightCard>

      <SpotlightCard className="p-6 xl:col-span-5">
        <div className="flex items-center gap-2.5 border-b border-white/[0.06] pb-4">
          <Monitor className="h-4 w-4 text-zinc-300" />
          <h3 className="text-sm font-semibold text-zinc-100">
            Web, Tray &amp; CLI Sound Architecture
          </h3>
        </div>

        <div className="mt-4 space-y-3 text-xs">
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="font-medium text-zinc-100">Web Dashboard (Web Audio API)</div>
            <p className="mt-1 leading-relaxed text-zinc-400">
              All preferences are stored in your browser; live SignalR team events play
              synthesized tones based on your selected categories.
            </p>
          </div>

          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="font-medium text-zinc-100">
              Windows System Tray (msm-tray.exe)
            </div>
            <p className="mt-1 leading-relaxed text-zinc-400">
              The bottom-right system tray menu includes a{' '}
              <code className="font-mono text-zinc-200">Notifications &gt; Sound Alerts</code> toggle. When
              enabled, new conflicts and newly active teammates trigger Windows alert sounds
              and toast notifications.
            </p>
          </div>

          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="flex items-center gap-1.5 font-medium text-zinc-100">
              <Terminal className="h-3.5 w-3.5 text-zinc-400" />
              Terminal CLI &amp; MCP Server (msm.exe)
            </div>
            <p className="mt-1 leading-relaxed text-zinc-400">
              <code className="font-mono text-zinc-200">msm.exe</code> communicates with IDEs
              over the MCP stdio protocol, so it never emits audio or control characters—it
              cleanly forwards activity data to the Web dashboard and Tray.
            </p>
          </div>
        </div>
      </SpotlightCard>
    </div>
  );
}
