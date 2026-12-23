import { useState, type FormEvent } from 'react';
import { Copy } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { copyText } from '../../lib/clipboard';
import type { CreatedUserDto, NotifyFn } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { ROLE_OPTIONS } from './roleOptions';

interface AddUserFormProps {
  token: string;
  onCreated: () => void;
  onClose: () => void;
  onNotify?: NotifyFn;
}

const INPUT_CLASS =
  'w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none';

export function AddUserForm({ token, onCreated, onClose, onNotify }: AddUserFormProps) {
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

  if (created) {
    return (
      <div role="status" className="space-y-3 border-b border-white/[0.06] bg-[#0C0C0E] px-5 py-4 text-xs">
        <p className="text-zinc-300">
          <span className="font-medium text-zinc-100">{created.user.email}</span> can sign in with
          this temporary password. It is shown only once, so send it to them privately and ask them
          to change it in Profile &amp; Security.
        </p>
        <div className="flex flex-wrap items-center gap-2">
          <code className="min-w-0 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono break-all text-zinc-100">
            {created.temporaryPassword}
          </code>
          <button
            type="button"
            onClick={() => void handleCopy(created.temporaryPassword)}
            className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-2 font-medium text-zinc-950 transition hover:bg-white"
          >
            <Copy className="h-3.5 w-3.5" />
            Copy Password
          </button>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-white/[0.08] px-3 py-2 text-zinc-300 transition hover:border-white/[0.15] hover:text-white"
          >
            Close
          </button>
        </div>
      </div>
    );
  }

  return (
    <form
      onSubmit={handleSubmit}
      className="space-y-3 border-b border-white/[0.06] bg-[#0C0C0E] px-5 py-4 text-xs"
    >
      <div className="grid gap-3 sm:grid-cols-3">
        <label className="block min-w-0 font-medium text-zinc-300">
          Email
          <input
            type="email"
            required
            autoFocus
            maxLength={320}
            autoComplete="off"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className={`mt-1.5 ${INPUT_CLASS}`}
          />
        </label>
        <label className="block min-w-0 font-medium text-zinc-300">
          Name (optional)
          <input
            type="text"
            maxLength={200}
            autoComplete="off"
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            className={`mt-1.5 ${INPUT_CLASS}`}
          />
        </label>
        <div className="min-w-0 font-medium text-zinc-300">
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
      </div>

      {error && (
        <p role="alert" className="text-red-300">
          {error}
        </p>
      )}

      <div className="flex items-center gap-2">
        <button
          type="submit"
          disabled={saving}
          className="rounded-lg bg-zinc-100 px-3.5 py-2 font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {saving ? 'Creating...' : 'Create User'}
        </button>
        <button
          type="button"
          onClick={onClose}
          className="rounded-lg border border-white/[0.08] px-3.5 py-2 text-zinc-300 transition hover:border-white/[0.15] hover:text-white"
        >
          Cancel
        </button>
      </div>
    </form>
  );
}
