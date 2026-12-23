import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError } from '../../lib/api';
import type { NotifyFn, UserProfileDto } from '../../lib/types';

export type ProfileForm = ReturnType<typeof useProfileForm>;

/** Lives above the profile tabs so unsaved edits survive switching tabs. */
export function useProfileForm(
  token: string,
  user: UserProfileDto,
  onUserUpdated: (updated: UserProfileDto) => void,
  onNotify?: NotifyFn
) {
  const [displayName, setDisplayName] = useState(user.displayName ?? '');
  const [azureUniqueName, setAzureUniqueName] = useState(user.azureUniqueName ?? '');
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [savedFlag, setSavedFlag] = useState(false);

  useEffect(() => {
    setDisplayName(user.displayName ?? '');
    setAzureUniqueName(user.azureUniqueName ?? '');
  }, [user.displayName, user.azureUniqueName]);

  const initialDisplay = (user.displayName ?? '').trim();
  const initialAzure = (user.azureUniqueName ?? '').trim();
  const isDirty =
    displayName.trim() !== initialDisplay || azureUniqueName.trim() !== initialAzure;

  async function handleSaveProfile(e: FormEvent) {
    e.preventDefault();
    if (!isDirty) return;

    setSaveError(null);
    setSavedFlag(false);
    setSaving(true);
    try {
      const updated = await api.updateProfile(token, {
        displayName: displayName.trim() || null,
        azureUniqueName: azureUniqueName.trim() || null,
      });
      onUserUpdated(updated);
      setSavedFlag(true);
      window.setTimeout(() => setSavedFlag(false), 2200);
      onNotify?.('Profile updated.', 'success');
    } catch (err) {
      setSaveError(err instanceof ApiError ? err.message : 'Failed to update profile.');
    } finally {
      setSaving(false);
    }
  }

  function reset() {
    setDisplayName(user.displayName ?? '');
    setAzureUniqueName(user.azureUniqueName ?? '');
    setSaveError(null);
  }

  return {
    displayName,
    setDisplayName,
    azureUniqueName,
    setAzureUniqueName,
    isDirty,
    saving,
    savedFlag,
    saveError,
    handleSaveProfile,
    reset,
  };
}
