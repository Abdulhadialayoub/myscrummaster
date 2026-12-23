import { Check, GitBranch, KeyRound, Lock, Mail, ShieldCheck, User } from 'lucide-react';
import { formatDate, getInitials } from '../../lib/format';
import { roleLabel } from '../../lib/roles';
import type { UserProfileDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import type { ProfileForm } from './useProfileForm';

interface GeneralSectionProps {
  user: UserProfileDto;
  form: ProfileForm;
  projectCount: number;
  activePatCount: number;
  onOpenTwoFactor: () => void;
  /** Left out for the Super Admin, who has no projects or access tokens. */
  onOpenTokens?: () => void;
}

export function GeneralSection({
  user,
  form,
  projectCount,
  activePatCount,
  onOpenTwoFactor,
  onOpenTokens,
}: GeneralSectionProps) {
  const {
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
  } = form;

  return (
    <div className="grid gap-5 xl:grid-cols-12">
      <SpotlightCard className="p-6 xl:col-span-7">
        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-white/[0.06] pb-5">
          <div className="flex min-w-0 items-center gap-3.5">
            <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl border border-white/[0.12] bg-[#09090B] text-sm font-semibold text-zinc-100">
              {getInitials(user.displayName || user.email)}
            </div>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="truncate text-sm font-semibold text-zinc-100">
                  {user.displayName || user.email}
                </h2>
                <span className="rounded-md border border-white/[0.08] bg-white/[0.05] px-2 py-0.5 text-[10px] font-medium text-zinc-300">
                  {roleLabel(user.role)}
                </span>
              </div>
              <p className="mt-0.5 text-xs text-zinc-400">
                Update the profile details shown across team radar, task assignments, and Git
                notifications.
              </p>
            </div>
          </div>
        </div>

        <form onSubmit={handleSaveProfile} className="mt-5 space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Display Name</label>
            <div className="relative">
              <User className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
              <input
                type="text"
                maxLength={200}
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="e.g., Alex Morgan"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-3 pl-9 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Email Address (Read-Only)
            </label>
            <div className="relative">
              <Mail className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-600" />
              <input
                type="email"
                disabled
                value={user.email}
                className="w-full cursor-not-allowed rounded-lg border border-white/[0.06] bg-[#09090B]/60 py-2 pr-9 pl-9 font-mono text-xs text-zinc-400"
              />
              <Lock className="pointer-events-none absolute top-2.5 right-3 h-3.5 w-3.5 text-zinc-600" />
            </div>
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Azure DevOps / Git Author Name (Optional)
            </label>
            <div className="relative">
              <GitBranch className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
              <input
                type="text"
                maxLength={320}
                value={azureUniqueName}
                onChange={(e) => setAzureUniqueName(e.target.value)}
                placeholder="e.g., alex@company.com or Azure uniqueName"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-3 pl-9 font-mono text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
            </div>
            <p className="mt-1 text-[11px] text-zinc-500">
              Used to match Azure DevOps push and PR events directly to your profile.
            </p>
          </div>

          {saveError && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
              {saveError}
            </div>
          )}

          <div className="flex flex-wrap items-center gap-2.5 pt-1">
            <button
              type="submit"
              disabled={saving || !isDirty}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:cursor-not-allowed disabled:opacity-45"
            >
              {savedFlag ? <Check className="h-3.5 w-3.5 text-emerald-600" /> : null}
              {saving
                ? 'Saving...'
                : savedFlag
                  ? 'Saved'
                  : 'Save Changes'}
            </button>
            {isDirty && !saving && (
              <button
                type="button"
                onClick={reset}
                className="rounded-lg border border-white/[0.08] px-3 py-2 text-xs text-zinc-400 transition hover:border-white/[0.15] hover:text-zinc-200"
              >
                Reset
              </button>
            )}
          </div>
        </form>
      </SpotlightCard>

      <SpotlightCard className="p-6 xl:col-span-5">
        <div className="text-sm font-semibold text-zinc-100">Account Overview</div>
        <p className="mt-0.5 text-xs text-zinc-400">
          {onOpenTokens ? 'Your workspaces, access tokens, and session activity.' : 'Your session activity.'}
        </p>

        <div className="mt-5 grid grid-cols-2 gap-3 text-xs">
          {onOpenTokens && (
            <>
              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
                <div className="text-[11px] text-zinc-500">Projects</div>
                <div className="mt-1 tabular-nums text-lg font-semibold text-zinc-100">
                  {projectCount}
                </div>
              </div>
              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
                <div className="text-[11px] text-zinc-500">Active PATs</div>
                <div className="mt-1 tabular-nums text-lg font-semibold text-zinc-100">
                  {activePatCount}
                </div>
              </div>
            </>
          )}
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="text-[11px] text-zinc-500">Joined</div>
            <div className="mt-1 font-medium text-zinc-200">
              {formatDate(user.createdAtUtc)}
            </div>
          </div>
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
            <div className="text-[11px] text-zinc-500">Last Seen</div>
            <div className="mt-1 font-medium text-zinc-200">
              {formatDate(user.lastSeenAtUtc)}
            </div>
          </div>
        </div>

        <div className="mt-5 space-y-2 border-t border-white/[0.06] pt-4">
          <button
            type="button"
            onClick={onOpenTwoFactor}
            className="flex w-full items-center justify-between rounded-lg border border-white/[0.08] bg-[#09090B] px-3.5 py-2.5 text-xs text-zinc-200 transition hover:border-white/[0.16] hover:text-white"
          >
            <span className="inline-flex items-center gap-2">
              <ShieldCheck className="h-3.5 w-3.5 text-emerald-400" />
              <span>Manage 2FA Settings</span>
            </span>
            <span className="text-[11px] text-zinc-500">
              {user.twoFactorEnabled ? 'Enabled →' : 'Disabled →'}
            </span>
          </button>
          {onOpenTokens && (
            <button
              type="button"
              onClick={onOpenTokens}
              className="flex w-full items-center justify-between rounded-lg border border-white/[0.08] bg-[#09090B] px-3.5 py-2.5 text-xs text-zinc-200 transition hover:border-white/[0.16] hover:text-white"
            >
              <span className="inline-flex items-center gap-2">
                <KeyRound className="h-3.5 w-3.5 text-zinc-400" />
                <span>Open CLI &amp; MCP Tokens</span>
              </span>
              <span className="text-[11px] text-zinc-500">{activePatCount} active →</span>
            </button>
          )}
        </div>
      </SpotlightCard>
    </div>
  );
}
