import { useEffect, useState, type FormEvent } from 'react';
import {
  Activity,
  AlertTriangle,
  Bell,
  Check,
  CheckCircle2,
  ChevronRight,
  Circle,
  GitBranch,
  GitPullRequest,
  KeyRound,
  ListTodo,
  Lock,
  Mail,
  Monitor,
  RotateCcw,
  ShieldAlert,
  ShieldCheck,
  Smartphone,
  Terminal,
  User,
  UserPlus,
  Volume2,
  VolumeX,
} from 'lucide-react';
import { useSoundSettings } from '../hooks/useSoundSettings';
import { api, ApiError } from '../lib/api';
import {
  playActivitySound,
  playConflictSound,
  playMemberJoinedSound,
  playNotificationSound,
  playSuccessSound,
  type NotificationPreferenceKey,
} from '../lib/sound';
import type { UserProfileDto } from '../lib/types';
import { SecurityPanel } from './SecurityPanel';
import { SpotlightCard } from './reactbits/SpotlightCard';

type ProfileCategoryKey = 'general' | 'twofactor' | 'password' | 'notifications' | 'checklist';

interface ProfilePanelProps {
  token: string;
  user: UserProfileDto;
  projectCount: number;
  activePatCount: number;
  onUserUpdated: (updated: UserProfileDto) => void;
  onOpenTokens: () => void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

function formatDate(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  return Number.isNaN(d.getTime())
    ? '—'
    : d.toLocaleDateString('en-US', { day: '2-digit', month: 'short', year: 'numeric' });
}

function getInitials(displayName?: string | null, email?: string): string {
  const source = (displayName || email || 'MS').trim();
  const parts = source.split(/[\s.@_-]+/).filter(Boolean);
  if (parts.length >= 2) {
    return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
  }
  return source.slice(0, 2).toUpperCase();
}

export function ProfilePanel({
  token,
  user,
  projectCount,
  activePatCount,
  onUserUpdated,
  onOpenTokens,
  onNotify,
}: ProfilePanelProps) {
  const [activeSection, setActiveSection] = useState<ProfileCategoryKey>('general');
  const [displayName, setDisplayName] = useState(user.displayName ?? '');
  const [azureUniqueName, setAzureUniqueName] = useState(user.azureUniqueName ?? '');
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [savedFlag, setSavedFlag] = useState(false);
  const {
    soundEnabled,
    setSoundEnabled,
    preferences,
    setPreference,
    resetPreferences,
  } = useSoundSettings();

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

  async function refreshProfile() {
    try {
      const refreshed = await api.getMe(token);
      onUserUpdated(refreshed);
    } catch {
      // Session handling is managed by the parent layer.
    }
  }

  const checklistItems = [
    {
      label: 'Display name set',
      done: Boolean(user.displayName?.trim()),
      hint: 'Shown across the team radar and task assignments.',
      actionLabel: 'Edit',
      onAction: () => setActiveSection('general'),
    },
    {
      label: 'Two-factor authentication (2FA) enabled',
      done: Boolean(user.twoFactorEnabled),
      hint: 'Protect your account with TOTP authenticator codes and one-time recovery codes.',
      actionLabel: user.twoFactorEnabled ? 'Manage' : 'Enable',
      onAction: () => setActiveSection('twofactor'),
    },
    {
      label: 'CLI / MCP Access Token (PAT) created',
      done: activePatCount > 0,
      hint:
        activePatCount > 0
          ? `${activePatCount} active ${activePatCount === 1 ? 'PAT' : 'PATs'} configured.`
          : 'Create at least 1 PAT for the local CLI watcher and IDE MCP server.',
      actionLabel: activePatCount > 0 ? 'Manage Tokens' : 'Create PAT',
      onAction: onOpenTokens,
    },
    {
      label: 'Azure DevOps / Git author mapped',
      done: Boolean(user.azureUniqueName?.trim()),
      hint: 'Matches push and Pull Request events directly to your profile.',
      actionLabel: 'Map Author',
      onAction: () => setActiveSection('general'),
    },
  ];

  const completedCount = checklistItems.filter((item) => item.done).length;
  const progressPercent = Math.round((completedCount / checklistItems.length) * 100);
  const initials = getInitials(user.displayName, user.email);

  const tabs: {
    key: ProfileCategoryKey;
    label: string;
    icon: typeof User;
    statusDot?: 'active' | 'off';
    badge?: string;
  }[] = [
    { key: 'general', label: 'General', icon: User },
    {
      key: 'twofactor',
      label: 'Two-Factor (2FA)',
      icon: ShieldCheck,
      statusDot: user.twoFactorEnabled ? 'active' : 'off',
    },
    { key: 'password', label: 'Password & Access', icon: KeyRound },
    {
      key: 'notifications',
      label: 'Notifications & Sound',
      icon: Bell,
      statusDot: soundEnabled ? 'active' : 'off',
    },
    {
      key: 'checklist',
      label: 'Security Checklist',
      icon: CheckCircle2,
      badge: `${completedCount}/${checklistItems.length}`,
    },
  ];

  return (
    <div className="w-full space-y-5">
      {/* Full-Width Horizontal Underline Tab Bar */}
      <nav
        aria-label="Profile categories"
        className="flex flex-wrap items-center gap-1 border-b border-white/[0.08]"
      >
        {tabs.map((tab) => {
          const Icon = tab.icon;
          const active = activeSection === tab.key;
          return (
            <button
              key={tab.key}
              type="button"
              onClick={() => setActiveSection(tab.key)}
              className={`-mb-px inline-flex items-center gap-2 border-b-2 px-3.5 py-2.5 text-xs font-medium transition ${
                active
                  ? 'border-zinc-100 text-white'
                  : 'border-transparent text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200'
              }`}
            >
              <Icon className={`h-3.5 w-3.5 shrink-0 ${active ? 'text-white' : 'text-zinc-500'}`} />
              <span>{tab.label}</span>
              {tab.statusDot && (
                <span
                  className={`h-1.5 w-1.5 rounded-full ${
                    tab.statusDot === 'active' ? 'bg-emerald-400' : 'bg-zinc-600'
                  }`}
                />
              )}
              {tab.badge && (
                <span className="tabular-nums rounded-md bg-white/[0.06] px-1.5 py-0.5 text-[10px] text-zinc-300">
                  {tab.badge}
                </span>
              )}
            </button>
          );
        })}
      </nav>

      {/* Full-Width Balanced Category Content */}
      <div key={activeSection} className="msm-fade-up space-y-5">
        {activeSection === 'general' && (
          <div className="grid gap-5 xl:grid-cols-12">
            <SpotlightCard className="p-6 xl:col-span-7">
              <div className="flex flex-wrap items-center justify-between gap-4 border-b border-white/[0.06] pb-5">
                <div className="flex min-w-0 items-center gap-3.5">
                  <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl border border-white/[0.12] bg-[#09090B] text-sm font-semibold text-zinc-100">
                    {initials}
                  </div>
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="truncate text-sm font-semibold text-zinc-100">
                        {user.displayName || user.email}
                      </h2>
                      <span className="rounded-md border border-white/[0.08] bg-white/[0.05] px-2 py-0.5 text-[10px] font-medium text-zinc-300">
                        {user.role}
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
                      onClick={() => {
                        setDisplayName(user.displayName ?? '');
                        setAzureUniqueName(user.azureUniqueName ?? '');
                        setSaveError(null);
                      }}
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
                Your workspaces, access tokens, and session activity.
              </p>

              <div className="mt-5 grid grid-cols-2 gap-3 text-xs">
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
                  onClick={() => setActiveSection('twofactor')}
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
              </div>
            </SpotlightCard>
          </div>
        )}

        {activeSection === 'twofactor' && (
          <div className="grid gap-5 xl:grid-cols-12">
            <div className="min-w-0 xl:col-span-7">
              <SecurityPanel
                token={token}
                userEmail={user.email}
                section="twofactor"
                onProfileUpdated={refreshProfile}
                onNotify={onNotify}
              />
            </div>

            <SpotlightCard className="p-6 xl:col-span-5">
              <div className="flex items-start gap-3">
                <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                  <Smartphone className="h-4 w-4 text-zinc-300" />
                </div>
                <div>
                  <h3 className="text-sm font-semibold text-zinc-100">2FA &amp; Recovery Guide</h3>
                  <p className="mt-0.5 text-xs text-zinc-400">
                    Everything you need to know about two-factor authentication.
                  </p>
                </div>
              </div>

              <div className="mt-5 space-y-3 text-xs">
                <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
                  <div className="font-medium text-zinc-100">Supported Apps</div>
                  <p className="mt-1 leading-relaxed text-zinc-400">
                    Fully compatible with standard TOTP (6-digit / 30-second) apps such as Google
                    Authenticator, Microsoft Authenticator, 1Password, or Authy.
                  </p>
                </div>

                <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
                  <div className="font-medium text-zinc-100">8 Recovery Codes</div>
                  <p className="mt-1 leading-relaxed text-zinc-400">
                    When you enable 2FA, you receive 8 one-time{' '}
                    <code className="font-mono text-zinc-200">XXXX-XXXX</code> recovery codes. Use
                    them to sign in if you lose access to your device.
                  </p>
                </div>

                <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
                  <div className="flex items-center gap-1.5 font-medium text-zinc-100">
                    <ShieldAlert className="h-3.5 w-3.5 text-amber-400" />
                    <span>CLI &amp; MCP Unaffected</span>
                  </div>
                  <p className="mt-1 leading-relaxed text-zinc-400">
                    Two-factor authentication only protects web dashboard logins. Local{' '}
                    <code className="font-mono text-zinc-200">msm watch</code> and IDE MCP
                    connections continue working seamlessly via PAT (
                    <code className="font-mono text-zinc-200">msm_pat_...</code>).
                  </p>
                </div>
              </div>
            </SpotlightCard>
          </div>
        )}

        {activeSection === 'password' && (
          <div className="grid gap-5 xl:grid-cols-12">
            <div className="min-w-0 xl:col-span-7">
              <SecurityPanel
                token={token}
                userEmail={user.email}
                section="password"
                onProfileUpdated={refreshProfile}
                onNotify={onNotify}
              />
            </div>

            <SpotlightCard className="p-6 xl:col-span-5">
              <div className="flex items-start gap-3">
                <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                  <KeyRound className="h-4 w-4 text-zinc-300" />
                </div>
                <div>
                  <h3 className="text-sm font-semibold text-zinc-100">
                    Personal Access Tokens (PAT)
                  </h3>
                  <p className="mt-0.5 text-xs text-zinc-400">
                    Long-lived tokens for the terminal watcher and AI agent MCP integrations.
                  </p>
                </div>
              </div>

              <div className="mt-5 rounded-xl border border-white/[0.07] bg-[#09090B] p-4 text-xs">
                <div className="text-[11px] text-zinc-500">Active PAT Count</div>
                <div className="mt-1 tabular-nums text-2xl font-semibold text-zinc-100">
                  {activePatCount}
                </div>
                <p className="mt-2 leading-relaxed text-zinc-400">
                  For security, only SHA-256 hashes are stored; you can revoke tokens for unused
                  devices at any time.
                </p>
                <button
                  type="button"
                  onClick={onOpenTokens}
                  className="mt-4 inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  <KeyRound className="h-3.5 w-3.5" />
                  <span>Manage Tokens</span>
                </button>
              </div>
            </SpotlightCard>
          </div>
        )}

        {activeSection === 'notifications' && (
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
                {(
                  [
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
                  ] as {
                    key: NotificationPreferenceKey;
                    title: string;
                    desc: string;
                    icon: typeof Bell;
                    iconClass: string;
                    onTest: () => void;
                  }[]
                ).map((item) => {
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
                    <code className="font-mono text-zinc-200">Sound Alerts</code> toggle. When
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
        )}

        {activeSection === 'checklist' && (
          <SpotlightCard className="p-6">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div className="flex items-start gap-3">
                <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                  <ShieldCheck className="h-4 w-4 text-emerald-400" />
                </div>
                <div>
                  <h2 className="text-sm font-semibold text-zinc-100">Account Security Checklist</h2>
                  <p className="mt-0.5 text-xs text-zinc-400">
                    Recommended setup steps for secure, seamless team synchronization.
                  </p>
                </div>
              </div>
              <span className="tabular-nums shrink-0 rounded-md border border-white/[0.08] bg-[#09090B] px-3 py-1 text-xs font-medium text-zinc-200">
                {completedCount}/{checklistItems.length} completed
              </span>
            </div>

            <div className="mt-4 h-1.5 w-full overflow-hidden rounded-full bg-white/[0.06]">
              <div
                className={`h-full rounded-full transition-all duration-300 ${
                  completedCount === checklistItems.length ? 'bg-emerald-400' : 'bg-zinc-200'
                }`}
                style={{ width: `${progressPercent}%` }}
              />
            </div>

            <div className="mt-5 grid gap-3 md:grid-cols-2">
              {checklistItems.map((item) => (
                <div
                  key={item.label}
                  className="flex flex-col justify-between gap-4 rounded-xl border border-white/[0.07] bg-[#09090B] p-4 sm:flex-row sm:items-center"
                >
                  <div className="flex min-w-0 items-start gap-3">
                    {item.done ? (
                      <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-emerald-400" />
                    ) : (
                      <Circle className="mt-0.5 h-4 w-4 shrink-0 text-zinc-600" />
                    )}
                    <div className="min-w-0">
                      <div
                        className={`text-xs font-medium ${
                          item.done ? 'text-zinc-100' : 'text-zinc-200'
                        }`}
                      >
                        {item.label}
                      </div>
                      <div className="mt-1 text-[11px] leading-relaxed text-zinc-500">
                        {item.hint}
                      </div>
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={item.onAction}
                    className="inline-flex min-w-[128px] shrink-0 items-center justify-center gap-1 rounded-lg border border-white/[0.09] bg-[#111113] px-3 py-2 text-[11px] font-medium text-zinc-200 transition hover:border-white/[0.18] hover:text-white"
                  >
                    <span>{item.actionLabel}</span>
                    <ChevronRight className="h-3 w-3 text-zinc-400" />
                  </button>
                </div>
              ))}
            </div>
          </SpotlightCard>
        )}
      </div>
    </div>
  );
}
