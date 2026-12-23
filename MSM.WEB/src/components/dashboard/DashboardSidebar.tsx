import { ChevronLeft, ChevronRight, FolderKanban, LogOut, Settings, X } from 'lucide-react';
import { getInitials } from '../../lib/format';
import type { TabKey } from '../../lib/navigation';
import type { ProjectSummaryDto, UserProfileDto } from '../../lib/types';
import { BrandLogo } from '../BrandLogo';
import { CustomSelect } from '../reactbits/CustomSelect';
import { ShinyText } from '../reactbits/ShinyText';
import type { SidebarTabGroup } from './dashboardTabs';

interface DashboardSidebarProps {
  collapsed: boolean;
  groups: SidebarTabGroup[];
  activeTab: TabKey;
  user: UserProfileDto;
  projects: ProjectSummaryDto[];
  selectedProjectId: string | null;
  onToggleCollapsed: () => void;
  onSelectTab: (tab: TabKey) => void;
  onSelectProject: (project: ProjectSummaryDto) => void;
  onGoHome: () => void;
  onSignOut: () => void;
  /** Closes the mobile menu. */
  onClose: () => void;
}

export function DashboardSidebar({
  collapsed,
  groups,
  activeTab,
  user,
  projects,
  selectedProjectId,
  onToggleCollapsed,
  onSelectTab,
  onSelectProject,
  onGoHome,
  onSignOut,
  onClose,
}: DashboardSidebarProps) {
  return (
    <div className="relative flex h-full flex-col">
      {/* Floating Edge Toggle (Desktop only) */}
      <button
        type="button"
        onClick={onToggleCollapsed}
        title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        className="hidden lg:flex absolute -right-3 top-5 z-30 h-6 w-6 items-center justify-center rounded-full border border-white/[0.12] bg-[#111113] text-zinc-400 shadow-md transition hover:border-white/[0.25] hover:text-white"
      >
        {collapsed ? <ChevronRight className="h-3.5 w-3.5" /> : <ChevronLeft className="h-3.5 w-3.5" />}
      </button>

      {/* Brand (click to view public landing page) */}
      <div
        className={`flex items-center border-b border-white/[0.06] py-3.5 ${
          collapsed ? 'justify-center px-2' : 'justify-between gap-2 px-4'
        }`}
      >
        <button
          type="button"
          title="Go to landing page"
          onClick={() => {
            onGoHome();
            onClose();
          }}
          className="group flex min-w-0 items-center gap-2.5 text-left transition hover:opacity-90"
        >
          <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.12] bg-white/[0.04] text-zinc-100 transition group-hover:border-white/[0.22]">
            <BrandLogo className="h-4 w-4" />
          </div>
          {!collapsed && (
            <div className="min-w-0">
              <div className="truncate text-sm font-semibold tracking-tight text-zinc-100">
                MyScrumMaster
              </div>
              <div className="truncate text-[11px]">
                <ShinyText text="Project Hub" />
              </div>
            </div>
          )}
        </button>

        <button
          type="button"
          onClick={onClose}
          className="rounded-lg border border-white/[0.08] p-1.5 text-zinc-400 hover:text-white lg:hidden"
        >
          <X className="h-4 w-4" />
        </button>
      </div>

      {/* Active Project Selector */}
      {!collapsed && (
        <div className="border-b border-white/[0.06] px-3.5 py-3">
          <div className="mb-1.5 flex items-center justify-between text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
            <span>Active Project</span>
            <button
              type="button"
              onClick={() => {
                onSelectTab('projects');
                onClose();
              }}
              className="text-zinc-400 transition hover:text-zinc-100"
            >
              Manage
            </button>
          </div>

          {projects.length > 0 ? (
            <CustomSelect
              size="sm"
              surface="base"
              ariaLabel="Active Project"
              value={selectedProjectId ?? ''}
              onChange={(val) => {
                const found = projects.find((p) => p.id === val);
                if (found) onSelectProject(found);
              }}
              options={projects.map((p) => ({
                value: p.id,
                label: p.name,
                description: p.repositoryName,
                badge: p.currentUserRole,
              }))}
            />
          ) : (
            <button
              type="button"
              onClick={() => {
                onSelectTab('projects');
                onClose();
              }}
              className="flex w-full items-center justify-between gap-2 rounded-lg border border-dashed border-white/[0.12] bg-[#09090B] px-2.5 py-2 text-left text-xs text-zinc-400 transition hover:border-white/[0.22] hover:text-zinc-100"
            >
              <span className="truncate">No project selected · Create / Join</span>
              <FolderKanban className="h-3.5 w-3.5 shrink-0 text-zinc-500" />
            </button>
          )}
        </div>
      )}

      {/* Categorized Navigation */}
      <nav
        data-lenis-prevent=""
        className={`msm-scrollbar-sidebar overscroll-contain min-h-0 flex-1 space-y-4 overflow-y-auto py-3 ${collapsed ? 'px-2' : 'px-3'}`}
      >
        {groups.map((group) => (
          <div key={group.title} className="space-y-1.5">
            {!collapsed && (
              <div className="px-2.5 pb-1 text-[10px] font-medium tracking-wider text-zinc-600 uppercase">
                {group.title}
              </div>
            )}
            {group.items.map((tab) => {
              const Icon = tab.icon;
              const active = activeTab === tab.key;
              return (
                <button
                  key={tab.key}
                  type="button"
                  title={collapsed ? tab.label : undefined}
                  onClick={() => {
                    onSelectTab(tab.key);
                    onClose();
                  }}
                  aria-current={active ? 'page' : undefined}
                  className={`flex items-center border text-[13px] font-medium transition ${
                    collapsed
                      ? 'mx-auto h-9 w-9 justify-center rounded-lg'
                      : 'w-full justify-between gap-2.5 rounded-lg px-2.5 py-2'
                  } ${
                    active
                      ? 'border-white/[0.22] bg-white/[0.09] text-white'
                      : 'border-white/[0.10] text-zinc-400 hover:border-white/[0.16] hover:bg-white/[0.04] hover:text-zinc-100'
                  }`}
                >
                  <span className="flex min-w-0 items-center gap-2.5">
                    <Icon className={`h-4 w-4 shrink-0 ${active ? 'text-white' : 'text-zinc-500'}`} />
                    {!collapsed && <span className="truncate">{tab.label}</span>}
                  </span>
                  {!collapsed && tab.badge !== undefined && (
                    <span className="tabular-nums rounded-md bg-white/[0.06] px-1.5 py-0.5 text-[10px] text-zinc-300">
                      {tab.badge}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        ))}
      </nav>

      {/* Bottom Account Controls */}
      <div className={`space-y-2 border-t border-white/[0.06] ${collapsed ? 'p-2.5' : 'p-3'}`}>
        {collapsed ? (
          <button
            type="button"
            title="Profile & Security"
            onClick={() => {
              onSelectTab('profile');
              onClose();
            }}
            className={`mx-auto flex h-9 w-9 items-center justify-center rounded-lg border text-xs font-semibold transition ${
              activeTab === 'profile'
                ? 'border-white/[0.22] bg-white/[0.10] text-white'
                : 'border-white/[0.07] bg-[#09090B] text-zinc-200 hover:border-white/[0.16] hover:text-white'
            }`}
          >
            {getInitials(user.displayName || user.email)}
          </button>
        ) : (
          <button
            type="button"
            onClick={() => {
              onSelectTab('profile');
              onClose();
            }}
            className={`group flex w-full items-center justify-between gap-2 rounded-lg border px-2.5 py-2 text-left text-xs transition ${
              activeTab === 'profile'
                ? 'border-white/[0.22] bg-white/[0.08]'
                : 'border-white/[0.07] bg-[#09090B] hover:border-white/[0.16]'
            }`}
          >
            <div className="min-w-0 flex-1">
              <div className="flex items-center gap-1.5">
                <span className="truncate font-medium text-zinc-100">
                  {user.displayName || user.email}
                </span>
                <span className="shrink-0 rounded bg-white/[0.07] px-1.5 py-0.5 text-[10px] font-medium text-zinc-300">
                  {user.role}
                </span>
              </div>
              <div className="mt-0.5 truncate font-mono text-[10px] text-zinc-500">{user.email}</div>
            </div>
            <Settings
              className={`h-3.5 w-3.5 shrink-0 transition ${
                activeTab === 'profile'
                  ? 'text-zinc-100'
                  : 'text-zinc-500 group-hover:text-zinc-200'
              }`}
            />
          </button>
        )}

        <button
          type="button"
          title={collapsed ? 'Sign Out' : undefined}
          onClick={onSignOut}
          className={`flex items-center rounded-lg border border-white/[0.07] text-xs text-zinc-400 transition hover:border-red-500/25 hover:bg-red-500/[0.08] hover:text-red-400 ${
            collapsed ? 'mx-auto h-9 w-9 justify-center' : 'w-full gap-2 px-2.5 py-2'
          }`}
        >
          <LogOut className="h-3.5 w-3.5 shrink-0" />
          {!collapsed && <span>Sign Out</span>}
        </button>
      </div>
    </div>
  );
}
