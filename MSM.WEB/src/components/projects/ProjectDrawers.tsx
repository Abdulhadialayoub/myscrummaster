import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError } from '../../lib/api';
import type { ProjectDetailDto } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';

interface DrawerProps {
  token: string;
  open: boolean;
  onClose: () => void;
  /** Shows or clears the message above the project details. */
  onFeedback: (message: string | null) => void;
}

interface OpenProjectDrawerProps extends DrawerProps {
  onOpened: (project: ProjectDetailDto, message: string) => void;
}

export function CreateProjectDrawer({ token, open, onClose, onFeedback, onOpened }: OpenProjectDrawerProps) {
  const [newName, setNewName] = useState('');
  const [newRepo, setNewRepo] = useState('');
  const [newDesc, setNewDesc] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) setError(null);
  }, [open]);

  async function handleCreateProject(e: FormEvent) {
    e.preventDefault();
    setError(null);
    onFeedback(null);
    setBusy(true);
    try {
      const created = await api.createProject(token, {
        name: newName,
        repositoryName: newRepo,
        description: newDesc || undefined,
      });
      setNewName('');
      setNewRepo('');
      setNewDesc('');
      onOpened(created, `Workspace '${created.name}' created.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to create project.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={open}
      title="New Project Workspace"
      subtitle="Create a workspace to share your existing Git repository with teammates (Git remains read-only)."
      onClose={onClose}
    >
      <form onSubmit={handleCreateProject} className="space-y-4">
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Project Name</label>
          <input
            type="text"
            required
            minLength={2}
            value={newName}
            onChange={(e) => setNewName(e.target.value)}
            placeholder="e.g. E-Commerce Backend"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Git Repository Name</label>
          <input
            type="text"
            required
            minLength={2}
            value={newRepo}
            onChange={(e) => setNewRepo(e.target.value)}
            placeholder="e.g. ecommerce-api"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
          <p className="mt-1.5 text-[11px] text-zinc-500">
            For a repository that is only on your computer, use its folder name.
          </p>
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Description (Optional)</label>
          <textarea
            rows={3}
            value={newDesc}
            onChange={(e) => setNewDesc(e.target.value)}
            placeholder="Brief project note..."
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Creating...' : 'Create Project'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}

export function JoinProjectDrawer({ token, open, onClose, onFeedback, onOpened }: OpenProjectDrawerProps) {
  const [joinCode, setJoinCode] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) setError(null);
  }, [open]);

  async function handleJoinByCode(e: FormEvent) {
    e.preventDefault();
    setError(null);
    onFeedback(null);
    setBusy(true);
    try {
      const joined = await api.joinProjectByCode(token, joinCode);
      setJoinCode('');
      onOpened(joined, `Joined project '${joined.name}'.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Invalid invite code or failed to join project.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={open}
      title="Join with Invite Code"
      subtitle="Enter the MSM-XXXX-XXXX invite code shared by your teammate."
      onClose={onClose}
    >
      <form onSubmit={handleJoinByCode} className="space-y-4">
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Invite Code</label>
          <input
            type="text"
            required
            value={joinCode}
            onChange={(e) => setJoinCode(e.target.value)}
            placeholder="MSM-XXXX-XXXX"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2.5 font-mono text-sm uppercase text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Joining...' : 'Join Project'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}

interface AddMemberDrawerProps extends DrawerProps {
  detail: ProjectDetailDto | null;
  onAdded: (message: string) => Promise<void>;
}

export function AddMemberDrawer({ token, open, onClose, onFeedback, detail, onAdded }: AddMemberDrawerProps) {
  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteName, setInviteName] = useState('');
  const [inviteRole, setInviteRole] = useState('Member');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    // The last role may not be allowed in this project.
    setInviteRole('Member');
  }, [open]);

  async function handleAddMember(e: FormEvent) {
    e.preventDefault();
    if (!detail) return;
    setError(null);
    onFeedback(null);
    setBusy(true);
    try {
      const added = await api.addProjectMember(token, detail.id, {
        email: inviteEmail,
        displayName: inviteName || undefined,
        role: inviteRole,
      });
      setInviteEmail('');
      setInviteName('');
      await onAdded(
        added.status === 'Invited'
          ? `${added.email} is invited. Send them the invite code ${detail.inviteCode} to join.`
          : `${added.email} has been added to the team.`
      );
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to add member.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={open}
      title="Add Teammate"
      subtitle={
        detail
          ? `Add a new member to ${detail.name} or invite them by email.`
          : 'Add team member'
      }
      onClose={onClose}
    >
      <form onSubmit={handleAddMember} className="space-y-4">
        <p className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 text-xs leading-relaxed text-zinc-400">
          They are listed as <span className="text-amber-400">Pending Invite</span> with the role you choose, and
          become <span className="text-emerald-400">Active</span> when they sign in and enter the project&apos;s
          invite code. No email is sent, so share the code yourself. To change the role of a member, enter their email
          again.
        </p>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Email</label>
          <input
            type="email"
            required
            value={inviteEmail}
            onChange={(e) => setInviteEmail(e.target.value)}
            placeholder="teammate@company.com"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Full Name (Optional)</label>
          <input
            type="text"
            value={inviteName}
            onChange={(e) => setInviteName(e.target.value)}
            placeholder="e.g. Alex Rivera"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Project Role</label>
          <CustomSelect
            size="md"
            surface="base"
            ariaLabel="Project Role"
            value={inviteRole}
            onChange={(val) => setInviteRole(val)}
            options={[
              { value: 'Member', label: 'Member', description: 'Developer' },
              { value: 'Maintainer', label: 'Maintainer', description: 'Can manage members' },
              ...(detail?.currentUserRole === 'Owner'
                ? [{ value: 'Owner', label: 'Owner', description: 'Can also delete the project' }]
                : []),
            ]}
          />
        </div>
        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Adding...' : 'Add / Invite to Team'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}
