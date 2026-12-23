import { useCallback, useEffect, useState } from 'react';
import {
  getNotificationPreferences,
  isSoundEnabled,
  type NotificationPreferenceKey,
  type NotificationPreferences,
  playNotificationSound,
  PREFS_CHANGE_EVENT,
  PREFS_KEY,
  resetNotificationPreferencesState,
  setNotificationPreferenceState,
  setSoundEnabledState,
  SOUND_CHANGE_EVENT,
  SOUND_KEY,
} from '../lib/sound';

export function useSoundSettings() {
  const [soundEnabled, setEnabled] = useState<boolean>(isSoundEnabled);
  const [preferences, setPreferences] = useState<NotificationPreferences>(getNotificationPreferences);

  useEffect(() => {
    function handleChange(event: Event) {
      const next = (event as CustomEvent<boolean>).detail;
      if (typeof next === 'boolean') {
        setEnabled(next);
      }
    }

    function handlePrefsChange(event: Event) {
      const next = (event as CustomEvent<NotificationPreferences>).detail;
      if (next && typeof next === 'object') {
        setPreferences(next);
      }
    }

    function handleStorage(event: StorageEvent) {
      if (event.key === SOUND_KEY) {
        setEnabled(event.newValue !== 'false');
      }
      if (event.key === PREFS_KEY) {
        setPreferences(getNotificationPreferences());
      }
    }

    window.addEventListener(SOUND_CHANGE_EVENT, handleChange);
    window.addEventListener(PREFS_CHANGE_EVENT, handlePrefsChange);
    window.addEventListener('storage', handleStorage);
    return () => {
      window.removeEventListener(SOUND_CHANGE_EVENT, handleChange);
      window.removeEventListener(PREFS_CHANGE_EVENT, handlePrefsChange);
      window.removeEventListener('storage', handleStorage);
    };
  }, []);

  const setSoundEnabled = useCallback((next: boolean) => {
    setSoundEnabledState(next);
    setEnabled(next);
    if (next) {
      playNotificationSound(true);
    }
  }, []);

  const toggleSound = useCallback(() => {
    const next = !soundEnabled;
    setSoundEnabledState(next);
    setEnabled(next);
    if (next) {
      playNotificationSound(true);
    }
  }, [soundEnabled]);

  const setPreference = useCallback((key: NotificationPreferenceKey, enabled: boolean) => {
    const next = setNotificationPreferenceState(key, enabled);
    setPreferences(next);
  }, []);

  const resetPreferences = useCallback(() => {
    const next = resetNotificationPreferencesState();
    setPreferences(next);
  }, []);

  return {
    soundEnabled,
    setSoundEnabled,
    toggleSound,
    preferences,
    setPreference,
    resetPreferences,
  };
}
