import { useState } from 'react';
import { Bell, CheckCircle2, KeyRound, ShieldCheck, User } from 'lucide-react';
import { useSoundSettings } from '../hooks/useSoundSettings';
import { api } from '../lib/api';
import type { NotifyFn, UserProfileDto } from '../lib/types';
import { ChangePasswordCard } from './profile/ChangePasswordCard';
import { ChecklistSection, type ChecklistItem } from './profile/ChecklistSection';
import { GeneralSection } from './profile/GeneralSection';
import { NotificationsSection } from './profile/NotificationsSection';
import { TokensSummaryCard } from './profile/TokensSummaryCard';
import { TwoFactorCard } from './profile/TwoFactorCard';
import { TwoFactorGuideCard } from './profile/TwoFactorGuideCard';
import { useProfileForm } from './profile/useProfileForm';

type ProfileCategoryKey = 'general' | 'twofactor' | 'password' | 'notifications' | 'checklist';

interface ProfilePanelProps {
  token: string;
  user: UserProfileDto;
  projectCount: number;
  activePatCount: number;
  onUserUpdated: (updated: UserProfileDto) => void;
  /** Left out for the Super Admin, who has no projects or access tokens to manage. */
  onOpenTokens?: () => void;
  onNotify?: NotifyFn;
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
  const form = useProfileForm(token, user, onUserUpdated, onNotify);
  const { soundEnabled } = useSoundSettings();

  async function refreshProfile() {
    try {
      const refreshed = await api.getMe(token);
      onUserUpdated(refreshed);
    } catch {
      // Session handling is managed by the parent layer.
    }
  }

  const checklistItems: ChecklistItem[] = [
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
    ...(onOpenTokens
      ? [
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
        ]
      : []),
  ];

  const completedCount = checklistItems.filter((item) => item.done).length;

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
          <GeneralSection
            user={user}
            form={form}
            projectCount={projectCount}
            activePatCount={activePatCount}
            onOpenTwoFactor={() => setActiveSection('twofactor')}
            onOpenTokens={onOpenTokens}
          />
        )}

        {activeSection === 'twofactor' && (
          <div className="grid gap-5 xl:grid-cols-12">
            <div className="min-w-0 xl:col-span-7">
              <TwoFactorCard
                token={token}
                userEmail={user.email}
                onProfileUpdated={refreshProfile}
                onNotify={onNotify}
              />
            </div>
            <TwoFactorGuideCard />
          </div>
        )}

        {activeSection === 'password' && (
          <div className="grid gap-5 xl:grid-cols-12">
            <div className="min-w-0 xl:col-span-7">
              <ChangePasswordCard token={token} onNotify={onNotify} />
            </div>
            {onOpenTokens && <TokensSummaryCard activePatCount={activePatCount} onOpenTokens={onOpenTokens} />}
          </div>
        )}

        {activeSection === 'notifications' && <NotificationsSection onNotify={onNotify} />}

        {activeSection === 'checklist' && (
          <ChecklistSection items={checklistItems} completedCount={completedCount} />
        )}
      </div>
    </div>
  );
}
