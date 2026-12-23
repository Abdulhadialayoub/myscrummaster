const SOUND_STORAGE_KEY = 'msm_sound_enabled';
const SOUND_EVENT_NAME = 'msm-sound-change';
const PREFS_STORAGE_KEY = 'msm_notification_prefs';
const PREFS_EVENT_NAME = 'msm-notification-prefs-change';

export interface NotificationPreferences {
  conflict: boolean;
  memberJoined: boolean;
  activity: boolean;
  devops: boolean;
  additions: boolean;
}

export type NotificationPreferenceKey = keyof NotificationPreferences;

export const DEFAULT_NOTIFICATION_PREFERENCES: NotificationPreferences = {
  conflict: true,
  memberJoined: true,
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
      memberJoined: parsed.memberJoined !== false,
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

/** Soft ascending 2-note chime for create, save, and successful plan actions */
export function playSuccessSound(force = false) {
  if (!force && !isEventSoundEnabled('additions')) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  try {
    playTone(ctx, 0, 523.25, 0.11, 'sine', 0.06);
    playTone(ctx, 0.075, 659.25, 0.15, 'sine', 0.065);
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}

/** Distinct 2-pulse alert tone for live file conflicts or DirectConflict detection */
export function playConflictSound(force = false) {
  if (!force && !isEventSoundEnabled('conflict')) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  try {
    playTone(ctx, 0, 440, 0.12, 'triangle', 0.075);
    playTone(ctx, 0.14, 349.23, 0.18, 'triangle', 0.08);
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}

/** Warm 3-note welcome chime when a new team member joins the project */
export function playMemberJoinedSound(force = false) {
  if (!force && !isEventSoundEnabled('memberJoined')) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  try {
    playTone(ctx, 0, 523.25, 0.1, 'sine', 0.05);
    playTone(ctx, 0.08, 659.25, 0.1, 'sine', 0.055);
    playTone(ctx, 0.16, 783.99, 0.16, 'sine', 0.06);
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}

/** Crisp 2-pulse tone when a teammate starts live coding or claims a task */
export function playActivitySound(force = false) {
  if (!force && !isEventSoundEnabled('activity')) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  try {
    playTone(ctx, 0, 587.33, 0.09, 'sine', 0.045);
    playTone(ctx, 0.085, 783.99, 0.12, 'sine', 0.05);
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}

/** Subtle single notification tone when a DevOps/PR event arrives via SignalR */
export function playNotificationSound(force = false) {
  if (!force && !isEventSoundEnabled('devops')) return;
  const ctx = getAudioContext();
  if (!ctx) return;

  try {
    playTone(ctx, 0, 783.99, 0.12, 'sine', 0.045);
  } catch {
    // Stay silent if blocked by browser autoplay policy.
  }
}
