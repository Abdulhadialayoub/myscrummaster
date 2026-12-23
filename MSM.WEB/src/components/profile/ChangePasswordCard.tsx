import { useState, type FormEvent } from 'react';
import { Eye, EyeOff, KeyRound, Lock } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import type { NotifyFn } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';

interface ChangePasswordCardProps {
  token: string;
  onNotify?: NotifyFn;
}

export function ChangePasswordCard({ token, onNotify }: ChangePasswordCardProps) {
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleChangePassword(e: FormEvent) {
    e.preventDefault();
    setError(null);
    if (newPassword !== confirmNewPassword) {
      setError('New password and confirmation do not match.');
      return;
    }

    setBusy(true);
    try {
      await api.changePassword(token, currentPassword, newPassword);
      setCurrentPassword('');
      setNewPassword('');
      setConfirmNewPassword('');
      onNotify?.('Account password updated.', 'success');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to update password.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SpotlightCard className="p-6">
      <div className="flex items-start gap-3">
        <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
          <KeyRound className="h-4 w-4 text-zinc-300" />
        </div>
        <div>
          <h2 className="text-sm font-semibold text-zinc-100">Change Password</h2>
          <p className="mt-0.5 text-xs text-zinc-400">
            Use a strong, unique password to keep your account secure.
          </p>
        </div>
      </div>

      <form onSubmit={handleChangePassword} className="mt-5 space-y-4">
        <PasswordField label="Current Password" value={currentPassword} onChange={setCurrentPassword} />
        <PasswordField
          label="New Password (min. 8 characters)"
          minLength={8}
          value={newPassword}
          onChange={setNewPassword}
        />
        <PasswordField
          label="Confirm New Password"
          minLength={8}
          value={confirmNewPassword}
          onChange={setConfirmNewPassword}
        />

        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}

        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Updating...' : 'Update Password'}
        </button>
      </form>
    </SpotlightCard>
  );
}

interface PasswordFieldProps {
  label: string;
  value: string;
  minLength?: number;
  onChange: (value: string) => void;
}

function PasswordField({ label, value, minLength, onChange }: PasswordFieldProps) {
  const [visible, setVisible] = useState(false);

  return (
    <div>
      <label className="mb-1.5 block text-xs font-medium text-zinc-300">{label}</label>
      <div className="relative">
        <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
        <input
          type={visible ? 'text' : 'password'}
          required
          minLength={minLength}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          placeholder="••••••••"
          className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
        />
        <button
          type="button"
          onClick={() => setVisible((prev) => !prev)}
          aria-label={visible ? 'Hide password' : 'Show password'}
          className="absolute top-1.5 right-2 p-1 text-zinc-500 hover:text-zinc-200"
        >
          {visible ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
        </button>
      </div>
    </div>
  );
}
