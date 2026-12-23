import { useState, type FormEvent } from 'react';
import { Copy } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { copyText } from '../../lib/clipboard';
import type { CreatedUserDto, NotifyFn } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { ROLE_OPTIONS } from './roleOptions';

interface AddUserDrawerProps {
  token: string;
  onCreated: () => void;
  onClose: () => void;
  onNotify?: NotifyFn;
}

const INPUT_CLASS =
  'mt-1.5 w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 focus:border-zinc-500 focus:outline-none';

export function AddUserDrawer({ token, onCreated, onClose, onNotify }: AddUserDrawerProps) {
  const [email, setEmail] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [role, setRole] = useState('Developer');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [created, setCreated] = useState<CreatedUserDto | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    try {
      setCreated(await api.createUser(token, { email, displayName, role }));
      onCreated();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to add the user.');
    } finally {
      setSaving(false);
    }
  }

  async function handleCopy(password: string) {
    try {
      await copyText(password);
      onNotify?.('Temporary password copied.', 'success');
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  return (
    <SlideOverDrawer
      open
      title={created ? 'User Created' : 'Add User'}
      subtitle={created ? undefined : 'Creates an account with a temporary password.'}
      onClose={onClose}
    >
      {created ? (
        <div role="status" className="space-y-4 text-xs">
          <p className="leading-relaxed text-zinc-300">
            <span className="font-medium text-zinc-100">{created.user.email}</span> can sign in with
            this temporary password. It is shown only once, so send it to them privately and ask
            them to change it in Profile &amp; Security.
          </p>
          <code className="block rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2.5 font-mono text-sm break-all text-zinc-100">
            {created.temporaryPassword}
          </code>
          <button
            type="button"
            onClick={() => void handleCopy(created.temporaryPassword)}
            className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white"
          >
            <Copy className="h-3.5 w-3.5" />
            Copy Password
          </button>
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4 text-xs">
          <label className="block font-medium text-zinc-300">
            Email
            <input
              type="email"
              required
              autoFocus
              maxLength={320}
              autoComplete="off"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className={INPUT_CLASS}
            />
          </label>
          <label className="block font-medium text-zinc-300">
            Name (optional)
            <input
              type="text"
              maxLength={200}
              autoComplete="off"
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              className={INPUT_CLASS}
            />
          </label>
          <div className="font-medium text-zinc-300">
            Role
            <CustomSelect
              surface="base"
              ariaLabel="Role for the new user"
              className="mt-1.5"
              value={role}
              onChange={setRole}
              options={ROLE_OPTIONS}
            />
          </div>

          {error && (
            <div
              role="alert"
              className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-red-400"
            >
              {error}
            </div>
          )}

          <button
            type="submit"
            disabled={saving}
            className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
          >
            {saving ? 'Creating...' : 'Create User'}
          </button>
        </form>
      )}
    </SlideOverDrawer>
  );
}
