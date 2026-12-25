const SOUND_STORAGE_KEY = 'msm_sound_enabled';
const SOUND_EVENT_NAME = 'msm-sound-change';
const PREFS_STORAGE_KEY = 'msm_notification_prefs';
const PREFS_EVENT_NAME = 'msm-notification-prefs-change';

export interface NotificationPreferences {
  conflict: boolean;
  task: boolean;
  message: boolean;
  memberJoined: boolean;
  memberLeft: boolean;
  activity: boolean;
  devops: boolean;
  additions: boolean;
}

export type NotificationPreferenceKey = keyof NotificationPreferences;

export const DEFAULT_NOTIFICATION_PREFERENCES: NotificationPreferences = {
  conflict: true,
  task: true,
  message: true,
  memberJoined: true,
  memberLeft: true,
  activity: true,
  devops: true,
  additions: true,
};

let sharedContext: AudioContext | null = null;

export function isSoundEnabled(): boolean {
  if (typeof window === 'undefined') return true;
  try {
    return localStorage.getItem(SOUND_STORAGE_KEY) !== 'false';
  } catch {
    return true;
  }
}

export function setSoundEnabledState(enabled: boolean) {
  try {
    localStorage.setItem(SOUND_STORAGE_KEY, String(enabled));
  } catch {
    // Ignore when storage access is restricted.
  }

  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent<boolean>(SOUND_EVENT_NAME, { detail: enabled }));
  }
}

export function getNotificationPreferences(): NotificationPreferences {
  if (typeof window === 'undefined') return { ...DEFAULT_NOTIFICATION_PREFERENCES };
  try {
    const raw = localStorage.getItem(PREFS_STORAGE_KEY);
    if (!raw) return { ...DEFAULT_NOTIFICATION_PREFERENCES };
    const parsed = JSON.parse(raw) as Partial<NotificationPreferences>;
    return {
      conflict: parsed.conflict !== false,
      task: parsed.task !== false,
      message: parsed.message !== false,
      memberJoined: parsed.memberJoined !== false,
      memberLeft: parsed.memberLeft !== false,
      activity: parsed.activity !== false,
      devops: parsed.devops !== false,
      additions: parsed.additions !== false,
    };
  } catch {
    return { ...DEFAULT_NOTIFICATION_PREFERENCES };
  }
}

function saveNotificationPreferences(prefs: NotificationPreferences) {
  try {
    localStorage.setItem(PREFS_STORAGE_KEY, JSON.stringify(prefs));
  } catch {
    // Ignore when storage access is restricted.
  }

  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent<NotificationPreferences>(PREFS_EVENT_NAME, { detail: prefs }));
  }
}

export function setNotificationPreferenceState(key: NotificationPreferenceKey, enabled: boolean) {
  const next: NotificationPreferences = {
    ...getNotificationPreferences(),
    [key]: enabled,
  };
  saveNotificationPreferences(next);
  return next;
}

export function resetNotificationPreferencesState(): NotificationPreferences {
  const next = { ...DEFAULT_NOTIFICATION_PREFERENCES };
  saveNotificationPreferences(next);
  return next;
}

export function isEventSoundEnabled(key: NotificationPreferenceKey): boolean {
  if (!isSoundEnabled()) return false;
  return getNotificationPreferences()[key];
}

export const SOUND_CHANGE_EVENT = SOUND_EVENT_NAME;
export const SOUND_KEY = SOUND_STORAGE_KEY;
export const PREFS_CHANGE_EVENT = PREFS_EVENT_NAME;
export const PREFS_KEY = PREFS_STORAGE_KEY;

function getAudioContext(): AudioContext | null {
  if (typeof window === 'undefined') return null;

  const AudioCtx =
    window.AudioContext ||
    (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
  if (!AudioCtx) return null;

  try {
    if (!sharedContext || sharedContext.state === 'closed') {
      sharedContext = new AudioCtx();
      busyUntil = 0;
    }
    if (sharedContext.state === 'suspended') {
      void sharedContext.resume().catch(() => undefined);
    }
    return sharedContext;
  } catch {
    return null;
  }
}

function playTone(
  ctx: AudioContext,
  startOffsetSec: number,
  frequency: number,
  durationSec: number,
  type: OscillatorType,
  peakGain: number
) {
  const start = ctx.currentTime + startOffsetSec;
  const end = start + durationSec;

  const oscillator = ctx.createOscillator();
  const gain = ctx.createGain();

  oscillator.type = type;
  oscillator.frequency.setValueAtTime(frequency, start);

  gain.gain.setValueAtTime(0.0001, start);
  gain.gain.exponentialRampToValueAtTime(peakGain, start + 0.015);
  gain.gain.exponentialRampToValueAtTime(0.0001, end);

  oscillator.connect(gain);
  gain.connect(ctx.destination);

  oscillator.start(start);
  oscillator.stop(end + 0.01);
}

interface SoundDesign {
  wave: OscillatorType;
  gain: number;
  /** Start and length in seconds, frequency in Hz. */
  notes: [start: number, frequency: number, length: number][];
}

/** Each sound has its own rhythm and direction, not only its own pitch. The Windows app plays the same ones: keep AlertSounds.cs equal. */
export const SOUNDS: Record<NotificationPreferenceKey, SoundDesign> = {
  // Harsh alarm that jumps between high and low.
  conflict: { wave: 'square', gain: 0.045, notes: [[0, 622, 0.12], [0.13, 440, 0.12], [0.26, 622, 0.12], [0.39, 440, 0.2]] },
  // Two knocks and a long higher note.
  task: { wave: 'triangle', gain: 0.1, notes: [[0, 392, 0.09], [0.13, 392, 0.09], [0.26, 587, 0.4]] },
  // Two very short high pops.
  message: { wave: 'sine', gain: 0.07, notes: [[0, 1319, 0.06], [0.1, 1319, 0.08]] },
  // Melody that climbs four steps.
  memberJoined: { wave: 'sine', gain: 0.07, notes: [[0, 523, 0.14], [0.11, 659, 0.14], [0.22, 784, 0.14], [0.33, 1047, 0.4]] },
  // The same melody going down.
  memberLeft: { wave: 'sine', gain: 0.07, notes: [[0, 784, 0.14], [0.11, 659, 0.14], [0.22, 523, 0.4]] },
  // One long low hum.
  activity: { wave: 'triangle', gain: 0.09, notes: [[0, 294, 0.45]] },
  // Slow doorbell that falls.
  devops: { wave: 'sine', gain: 0.07, notes: [[0, 988, 0.35], [0.28, 740, 0.5]] },
  // One short tick.
  additions: { wave: 'sine', gain: 0.06, notes: [[0, 880, 0.07]] },
};

/** When the last planned sound ends, on the clock of the audio context. */
let busyUntil = 0;

/** Plays after the sound before it, because one action can raise several events and mixed sounds cannot be told apart. */
export function playSound(key: NotificationPreferenceKey, force = false) {
  if (!force && !isEventSoundEnabled(key)) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  const wait = Math.max(0, busyUntil - ctx.currentTime);
  // In a burst, a sound that comes much later than its event only confuses.
  if (wait > 2) return;

  const { wave, gain, notes } = SOUNDS[key];
  try {
    for (const [start, frequency, length] of notes) {
      playTone(ctx, wait + start, frequency, length, wave, gain);
    }
    const [lastStart, , lastLength] = notes[notes.length - 1];
    busyUntil = ctx.currentTime + wait + lastStart + lastLength + 0.1;
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}
