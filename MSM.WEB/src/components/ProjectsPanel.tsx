import { useEffect, useRef, useState, type FormEvent } from 'react';
import gsap from 'gsap';
import {
  Check,
  Copy,
  FolderKanban,
  FolderPlus,
  GitPullRequest,
  ListTodo,
  Plus,
  Radio,
  RefreshCw,
  Search,
  Ticket,
  Trash2,
  UserPlus,
  Users,
  X,
} from 'lucide-react';
import { copyText } from '../lib/clipboard';
import { getInitials } from '../lib/format';
import { api, ApiError } from '../lib/api';
import type { ProjectDetailDto, ProjectSummaryDto } from '../lib/types';
import { CustomSelect } from './reactbits/CustomSelect';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectsPanelProps {
  token: string;
  userRole: string;
  projects: ProjectSummaryDto[];
  loadingProjects?: boolean;
  selectedProjectId: string | null;
  onSelectProject: (project: ProjectSummaryDto) => void;
  onProjectsChanged: (preferredProjectId?: string) => void;
  onNavigateTab?: (tab: 'radar' | 'plan' | 'devops') => void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

type DrawerKind = 'create' | 'join' | 'invite' | null;

export function ProjectsPanel({
  token,
  userRole,
  projects,
  loadingProjects = false,
  selectedProjectId,
  onSelectProject,
  onProjectsChanged,
  onNavigateTab,
  onNotify,
}: ProjectsPanelProps) {
  const [detail, setDetail] = useState<ProjectDetailDto | null>(null);
  const [loadingDetail, setLoadingDetail] = useState(false);
  const [openDrawer, setOpenDrawer] = useState<DrawerKind>(null);
  const [memberSearch, setMemberSearch] = useState('');

  const [newName, setNewName] = useState('');
  const [newRepo, setNewRepo] = useState('');
  const [newDesc, setNewDesc] = useState('');

  const [joinCode, setJoinCode] = useState('');

  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteName, setInviteName] = useState('');
  const [inviteRole, setInviteRole] = useState<'Member' | 'Maintainer'>('Member');

  const [copiedCode, setCopiedCode] = useState(false);
  const [confirmRemoveMemberId, setConfirmRemoveMemberId] = useState<string | null>(null);
  const [removingMemberId, setRemovingMemberId] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const detailRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    setMemberSearch('');
    setConfirmRemoveMemberId(null);
    setConfirmDelete(false);
    setError(null);

    if (!selectedProjectId || !projects.some((p) => p.id === selectedProjectId)) {
      setDetail(null);
      setLoadingDetail(false);
      return;
    }

    setDetail((prev) => (prev && prev.id === selectedProjectId ? prev : null));

    let cancelled = false;
    setLoadingDetail(true);
    api
      .getProjectDetail(token, selectedProjectId)
      .then((d) => {
        if (!cancelled) {
          setDetail(d);
          setLoadingDetail(false);
        }
      })
      .catch((err) => {
        if (!cancelled) {
          setLoadingDetail(false);
          setError(err instanceof ApiError ? err.message : 'Failed to load project details.');
        }
      });

    return () => {
      cancelled = true;
    };
  }, [token, selectedProjectId, projects]);

  useEffect(() => {
    const el = detailRef.current;
    if (!el || !detail) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        el,
        { opacity: 0, y: 8 },
        { opacity: 1, y: 0, duration: 0.3, ease: 'power2.out', clearProps: 'transform' }
      );
    }, detailRef);

    return () => ctx.revert();
  }, [detail?.id]);

  async function refreshDetail(projectId: string) {
    const updated = await api.getProjectDetail(token, projectId);
    setDetail(updated);
  }

  async function handleCreateProject(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setFeedback(null);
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
      setDetail(created);
      setOpenDrawer(null);
      const msg = `Workspace '${created.name}' created.`;
      setFeedback(msg);
      onNotify?.(msg, 'success');
      onProjectsChanged(created.id);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to create project.');
    } finally {
      setBusy(false);
    }
  }

  async function handleJoinByCode(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    setBusy(true);
    try {
      const joined = await api.joinProjectByCode(token, joinCode);
      setJoinCode('');
      setDetail(joined);
      setOpenDrawer(null);
      const msg = `Joined project '${joined.name}'.`;
      setFeedback(msg);
      onNotify?.(msg, 'success');
      onProjectsChanged(joined.id);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Invalid invite code or failed to join project.');
    } finally {
      setBusy(false);
    }
  }

  async function handleAddMember(e: FormEvent) {
    e.preventDefault();
    if (!detail) return;
    setError(null);
    setFeedback(null);
    setBusy(true);
    try {
      const added = await api.addProjectMember(token, detail.id, {
        email: inviteEmail,
        displayName: inviteName || undefined,
        role: inviteRole,
      });
      setInviteEmail('');
      setInviteName('');
      await refreshDetail(detail.id);
      setOpenDrawer(null);
      onProjectsChanged(detail.id);
      const msg =
        added.status === 'Invited'
          ? `${added.email} is invited. Send them the invite code ${detail.inviteCode} to join.`
          : `${added.email} has been added to the team.`;
      setFeedback(msg);
      onNotify?.(msg, 'success');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to add member.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRemoveMember(memberId: string) {
    if (!detail) return;
    setError(null);
    setFeedback(null);
    setRemovingMemberId(memberId);
    try {
      await api.removeProjectMember(token, detail.id, memberId);
      setConfirmRemoveMemberId(null);
      await refreshDetail(detail.id);
      onProjectsChanged(detail.id);
      onNotify?.('Member removed from project.', 'info');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to remove member.');
    } finally {
      setRemovingMemberId(null);
    }
  }

  async function handleDeleteProject() {
    if (!detail) return;
    setError(null);
    setFeedback(null);
    setBusy(true);
    try {
      await api.deleteProject(token, detail.id);
      onNotify?.(`Project '${detail.name}' deleted.`, 'info');
      onProjectsChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to delete project.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRegenerateCode() {
    if (!detail) return;
    setError(null);
    try {
      const res = await api.regenerateInviteCode(token, detail.id);
      setDetail({ ...detail, inviteCode: res.inviteCode });
      onProjectsChanged(detail.id);
      onNotify?.('Invite code regenerated.', 'success');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to regenerate invite code.');
    }
  }

  async function handleCopyCode(code: string) {
    try {
      await copyText(code);
      setCopiedCode(true);
      onNotify?.('Invite code copied.', 'success');
      setTimeout(() => setCopiedCode(false), 1800);
    } catch {
      onNotify?.('Failed to copy invite code.', 'error');
    }
  }

  const canManageMembers =
    detail !== null &&
    (userRole === 'Admin' || detail.currentUserRole === 'Owner' || detail.currentUserRole === 'Maintainer');

  const activeMemberCount = detail ? detail.members.filter((m) => m.status === 'Active').length : 0;
  const invitedMemberCount = detail ? detail.members.filter((m) => m.status !== 'Active').length : 0;
  const normalizedMemberSearch = memberSearch.trim().toLowerCase();
  const filteredMembers = detail
    ? detail.members.filter(
        (m) =>
          !normalizedMemberSearch ||
          m.email.toLowerCase().includes(normalizedMemberSearch) ||
          (m.displayName ?? '').toLowerCase().includes(normalizedMemberSearch) ||
          m.role.toLowerCase().includes(normalizedMemberSearch)
      )
    : [];

  return (
    <div className="space-y-5">
      {/* Master-Detail Workspace Grid */}
      <div className="grid gap-5 lg:grid-cols-12">
        {/* Left Project List Rail */}
        <aside className="min-w-0 lg:col-span-4 xl:col-span-3">
          <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
            <div className="flex items-center justify-between gap-2 border-b border-white/[0.06] px-4 py-3">
              <div className="flex items-center gap-2 text-xs font-medium text-zinc-200">
                <FolderKanban className="h-3.5 w-3.5 text-zinc-400" />
                <span>Workspaces ({projects.length})</span>
              </div>
              <button
                type="button"
                onClick={() => {
                  setError(null);
                  setOpenDrawer('create');
                }}
                className="inline-flex items-center gap-1 rounded-md bg-zinc-100 px-2.5 py-1 text-[11px] font-medium text-zinc-950 transition hover:bg-white"
              >
                <Plus className="h-3 w-3" />
                New
              </button>
            </div>

            {loadingProjects && projects.length === 0 ? (
              <div className="space-y-2 p-2.5" aria-busy="true" aria-label="Loading projects">
                {[0, 1, 2].map((i) => (
                  <div key={i} className="animate-pulse rounded-lg border border-white/[0.05] bg-[#09090B] p-3">
                    <div className="h-3.5 w-28 rounded bg-white/[0.08]" />
                    <div className="mt-2 h-2.5 w-20 rounded bg-white/[0.05]" />
                  </div>
                ))}
              </div>
            ) : projects.length === 0 ? (
              <div className="p-5 text-center text-xs text-zinc-500">
                No workspaces yet.
              </div>
            ) : (
              <div className="divide-y divide-white/[0.05] p-1.5">
                {projects.map((p) => {
                  const selected = p.id === selectedProjectId;
                  return (
                    <button
                      key={p.id}
                      type="button"
                      onClick={() => onSelectProject(p)}
                      className={`group relative flex w-full flex-col rounded-lg px-3 py-2.5 text-left transition ${
                        selected
                          ? 'bg-white/[0.08] text-white'
                          : 'text-zinc-300 hover:bg-white/[0.04] hover:text-white'
                      }`}
                    >
                      {selected && (
                        <span
                          aria-hidden="true"
                          className="absolute top-2 bottom-2 left-0.5 w-0.5 rounded-full bg-zinc-100"
                        />
                      )}
                      <div className="flex items-center justify-between gap-2">
                        <span className="truncate text-xs font-medium">{p.name}</span>
                        <span className="shrink-0 rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 text-[10px] font-medium text-zinc-300">
                          {p.currentUserRole}
                        </span>
                      </div>
                      <div className="mt-1.5 flex items-center justify-between gap-2 text-[11px] text-zinc-500">
                        <span className="truncate font-mono text-zinc-400">{p.repositoryName}</span>
                        <span className="shrink-0 tabular-nums">
                          {p.memberCount} {p.memberCount === 1 ? 'member' : 'members'}
                        </span>
                      </div>
                    </button>
                  );
                })}
              </div>
            )}

            <div className="border-t border-white/[0.06] p-2.5">
              <button
                type="button"
                onClick={() => {
                  setError(null);
                  setOpenDrawer('join');
                }}
                className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
              >
                <Ticket className="h-3.5 w-3.5 text-zinc-400" />
                Join with Invite Code
              </button>
            </div>
          </div>
        </aside>

        {/* Right Detail & Team Column */}
        <div className="min-w-0 space-y-5 lg:col-span-8 xl:col-span-9">
          {error && !openDrawer && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-4 py-2.5 text-xs text-red-400">
              {error}
            </div>
          )}
          {feedback && (
            <div className="rounded-lg border border-emerald-500/25 bg-emerald-500/[0.08] px-4 py-2.5 text-xs text-emerald-400">
              {feedback}
            </div>
          )}

          {loadingProjects && projects.length === 0 ? (
            <div className="space-y-5" aria-busy="true" aria-label="Loading projects">
              <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5">
                <div className="h-4 w-44 rounded bg-white/[0.08]" />
                <div className="mt-4 grid gap-3 sm:grid-cols-3">
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                </div>
              </div>
            </div>
          ) : projects.length === 0 ? (
            <SpotlightCard className="p-8 text-center">
              <FolderKanban className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
              <div className="text-sm font-medium text-zinc-200">You don&apos;t have a workspace yet</div>
              <p className="mt-1 text-xs text-zinc-500">
                Create a new project to connect your existing Git repository with your team, or join an
                existing project using an invite code.
              </p>
              <div className="mt-4 flex flex-wrap justify-center gap-2">
                <button
                  type="button"
                  onClick={() => {
                    setError(null);
                    setOpenDrawer('create');
                  }}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  <FolderPlus className="h-3.5 w-3.5" />
                  Create New Project
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setError(null);
                    setOpenDrawer('join');
                  }}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-2 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.07]"
                >
                  <Ticket className="h-3.5 w-3.5 text-zinc-400" />
                  Join with Invite Code
                </button>
              </div>
            </SpotlightCard>
          ) : loadingDetail ? (
            <div className="space-y-5" aria-busy="true" aria-label="Loading project team">
              <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5">
                <div className="flex flex-wrap items-start justify-between gap-4">
                  <div className="space-y-2">
                    <div className="h-4 w-44 rounded bg-white/[0.08]" />
                    <div className="h-3 w-32 rounded bg-white/[0.05]" />
                  </div>
                  <div className="h-8 w-40 rounded-lg bg-white/[0.06]" />
                </div>
                <div className="mt-5 grid gap-3 sm:grid-cols-3">
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                  <div className="h-16 rounded-lg bg-white/[0.04]" />
                </div>
              </div>
              <div className="animate-pulse overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
                <div className="border-b border-white/[0.06] px-5 py-3.5">
                  <div className="h-4 w-32 rounded bg-white/[0.08]" />
                </div>
                <div className="divide-y divide-white/[0.06]">
                  {[0, 1].map((i) => (
                    <div key={i} className="flex items-center justify-between gap-3 px-5 py-3.5">
                      <div className="flex items-center gap-3">
                        <div className="h-8 w-8 rounded-full bg-white/[0.06]" />
                        <div className="space-y-1.5">
                          <div className="h-3 w-28 rounded bg-white/[0.08]" />
                          <div className="h-2.5 w-36 rounded bg-white/[0.05]" />
                        </div>
                      </div>
                      <div className="h-5 w-20 rounded-full bg-white/[0.06]" />
                    </div>
                  ))}
                </div>
              </div>
            </div>
          ) : !detail ? (
            <SpotlightCard className="p-8 text-center">
              <Users className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
              <div className="text-sm font-medium text-zinc-300">
                Select a project from the left to view its team and invite code
              </div>
            </SpotlightCard>
          ) : (
            <div ref={detailRef} className="space-y-5">
              {/* Workspace Overview Card */}
              <SpotlightCard className="p-5">
                <div className="flex flex-wrap items-start justify-between gap-4">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="text-base font-semibold text-zinc-100">{detail.name}</h2>
                      <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] font-medium text-zinc-300">
                        {detail.currentUserRole}
                      </span>
                    </div>
                    <div className="mt-1.5 flex flex-wrap items-center gap-2 text-xs text-zinc-400">
                      <code className="rounded border border-white/[0.07] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-300">
                        {detail.repositoryName}
                      </code>
                      {detail.description && <span className="text-zinc-500">· {detail.description}</span>}
                    </div>
                  </div>

                  {onNavigateTab && (
                    <div className="flex flex-wrap items-center gap-2">
                      <button
                        type="button"
                        onClick={() => onNavigateTab('radar')}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
                      >
                        <Radio className="h-3.5 w-3.5 text-emerald-400" />
                        Live Radar
                      </button>
                      <button
                        type="button"
                        onClick={() => onNavigateTab('plan')}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:text-white"
                      >
                        <ListTodo className="h-3.5 w-3.5 text-zinc-400" />
                        Project Plan
                      </button>
                    </div>
                  )}
                </div>

                {/* 3 Metadata Tiles */}
                <div className="mt-5 grid gap-3 sm:grid-cols-3">
                  <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
                    <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Team Status</div>
                    <div className="mt-1.5 flex items-baseline gap-2">
                      <span className="tabular-nums text-sm font-semibold text-zinc-100">
                        {detail.members.length} {detail.members.length === 1 ? 'member' : 'members'}
                      </span>
                      <span className="text-[11px] text-zinc-500">
                        {activeMemberCount} active
                        {invitedMemberCount > 0 ? ` · ${invitedMemberCount} pending` : ''}
                      </span>
                    </div>
                  </div>

                  <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
                    <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Azure DevOps</div>
                    <div className="mt-1.5 flex items-center justify-between gap-2 text-xs">
                      {detail.azureDevOpsConfig?.isConfigured ? (
                        <span className="inline-flex items-center gap-1.5 truncate text-emerald-400">
                          <GitPullRequest className="h-3.5 w-3.5 shrink-0" />
                          <span className="truncate font-mono">{detail.azureDevOpsConfig.repositoryName}</span>
                        </span>
                      ) : (
                        <span className="text-zinc-500">Not connected</span>
                      )}
                      {onNavigateTab && (
                        <button
                          type="button"
                          onClick={() => onNavigateTab('devops')}
                          className="shrink-0 text-[11px] font-medium text-zinc-300 transition hover:text-white"
                        >
                          {detail.azureDevOpsConfig?.isConfigured ? 'Open' : 'Configure'}
                        </button>
                      )}
                    </div>
                  </div>

                  <div className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3">
                    <div className="text-[10px] tracking-wider text-zinc-500 uppercase">Team Invite Code</div>
                    <div className="mt-1 flex items-center justify-between gap-2">
                      <code className="truncate font-mono text-sm font-semibold text-zinc-100">
                        {detail.inviteCode}
                      </code>
                      <div className="flex shrink-0 items-center gap-1">
                        <button
                          type="button"
                          onClick={() => void handleCopyCode(detail.inviteCode)}
                          className="rounded-md border border-white/[0.08] bg-white/[0.04] p-1 text-zinc-300 transition hover:bg-white/[0.08]"
                          title="Copy Code"
                        >
                          {copiedCode ? (
                            <Check className="h-3.5 w-3.5 text-emerald-400" />
                          ) : (
                            <Copy className="h-3.5 w-3.5" />
                          )}
                        </button>
                        {(userRole === 'Admin' || detail.currentUserRole === 'Owner') && (
                          <button
                            type="button"
                            onClick={() => void handleRegenerateCode()}
                            className="rounded-md border border-white/[0.08] bg-white/[0.04] p-1 text-zinc-300 transition hover:bg-white/[0.08]"
                            title="Regenerate Invite Code"
                          >
                            <RefreshCw className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    </div>
                  </div>
                </div>
              </SpotlightCard>

              {/* Team Members Card */}
              <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.06] px-5 py-3.5">
                  <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
                    <Users className="h-4 w-4 text-zinc-400" />
                    Project Team ({detail.members.length})
                  </div>

                  <div className="flex flex-wrap items-center gap-2">
                    {detail.members.length > 3 && (
                      <div className="relative">
                        <Search className="pointer-events-none absolute top-2 left-2.5 h-3.5 w-3.5 text-zinc-500" />
                        <input
                          type="text"
                          value={memberSearch}
                          onChange={(e) => setMemberSearch(e.target.value)}
                          placeholder="Search members..."
                          className="w-40 rounded-lg border border-white/[0.08] bg-[#09090B] py-1.5 pr-7 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                        />
                        {memberSearch && (
                          <button
                            type="button"
                            onClick={() => setMemberSearch('')}
                            aria-label="Clear member search"
                            className="absolute top-1.5 right-2 rounded p-0.5 text-zinc-500 hover:text-zinc-200"
                          >
                            <X className="h-3 w-3" />
                          </button>
                        )}
                      </div>
                    )}

                    {canManageMembers && (
                      <button
                        type="button"
                        onClick={() => {
                          setError(null);
                          setOpenDrawer('invite');
                        }}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.04] px-3 py-1.5 text-xs font-medium text-zinc-100 transition hover:border-white/[0.18] hover:bg-white/[0.08]"
                      >
                        <UserPlus className="h-3.5 w-3.5" />
                        Add Member
                      </button>
                    )}
                  </div>
                </div>

                <div className="divide-y divide-white/[0.06]">
                  {filteredMembers.length === 0 ? (
                    <div className="p-6 text-center text-xs text-zinc-500">
                      No members match your search.
                    </div>
                  ) : (
                    filteredMembers.map((m) => {
                      const label = m.displayName || m.email;
                      const isActive = m.status === 'Active';
                      return (
                        <div
                          key={m.id}
                          className="flex flex-wrap items-center justify-between gap-3 px-5 py-3.5 text-xs"
                        >
                          <div className="flex min-w-0 items-center gap-3">
                            <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-white/[0.10] bg-white/[0.04] text-[11px] font-semibold text-zinc-200">
                              {getInitials(label)}
                            </div>
                            <div className="min-w-0">
                              <div className="truncate font-medium text-zinc-100">{label}</div>
                              <div className="truncate font-mono text-[11px] text-zinc-500">{m.email}</div>
                            </div>
                          </div>

                          <div className="flex items-center gap-2">
                            <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[11px] font-medium text-zinc-300">
                              {m.role}
                            </span>
                            <span
                              className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] font-medium ${
                                isActive
                                  ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-400'
                                  : 'border-amber-500/20 bg-amber-500/10 text-amber-400'
                              }`}
                            >
                              <span
                                className={`h-1.5 w-1.5 rounded-full ${
                                  isActive ? 'bg-emerald-400' : 'bg-amber-400'
                                }`}
                              />
                              {isActive ? 'Active' : 'Pending Invite'}
                            </span>
                            {canManageMembers &&
                              m.role !== 'Owner' &&
                              (confirmRemoveMemberId === m.id ? (
                                <div className="inline-flex items-center gap-1.5">
                                  <button
                                    type="button"
                                    disabled={removingMemberId === m.id}
                                    onClick={() => void handleRemoveMember(m.id)}
                                    className="rounded-md border border-red-500/30 bg-red-500/15 px-2.5 py-1 text-[11px] font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
                                  >
                                    {removingMemberId === m.id ? 'Removing...' : 'Remove'}
                                  </button>
                                  <button
                                    type="button"
                                    disabled={removingMemberId === m.id}
                                    onClick={() => setConfirmRemoveMemberId(null)}
                                    className="rounded-md border border-white/[0.08] bg-white/[0.03] px-2 py-1 text-[11px] text-zinc-400 transition hover:text-zinc-100"
                                  >
                                    Cancel
                                  </button>
                                </div>
                              ) : (
                                <button
                                  type="button"
                                  onClick={() => setConfirmRemoveMemberId(m.id)}
                                  className="rounded-md p-1.5 text-zinc-500 transition hover:bg-red-500/10 hover:text-red-400"
                                  title="Remove Member"
                                  aria-label={`Remove ${label}`}
                                >
                                  <Trash2 className="h-3.5 w-3.5" />
                                </button>
                              ))}
                          </div>
                        </div>
                      );
                    })
                  )}
                </div>

                <div className="border-t border-white/[0.06] bg-[#0C0C0E] px-5 py-2.5 text-[11px] text-zinc-500">
                  Tip: Teammates can join directly with invite code{' '}
                  <code className="font-mono text-zinc-300">{detail.inviteCode}</code>. Pre-adding
                  an email only sets that person&apos;s role; they still need the code.
                </div>
              </div>

              {(userRole === 'Admin' || detail.currentUserRole === 'Owner') && (
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/[0.08] bg-[#111113] px-5 py-3.5">
                  <div className="min-w-0 text-xs text-zinc-400">
                    {confirmDelete
                      ? `Delete '${detail.name}' with its plan, team and activity for everyone? This cannot be undone.`
                      : 'Delete this project. Your Git repository is not affected.'}
                  </div>
                  {confirmDelete ? (
                    <div className="inline-flex items-center gap-1.5">
                      <button
                        type="button"
                        disabled={busy}
                        onClick={() => void handleDeleteProject()}
                        className="rounded-md border border-red-500/30 bg-red-500/15 px-3 py-1.5 text-xs font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
                      >
                        {busy ? 'Deleting...' : 'Delete Permanently'}
                      </button>
                      <button
                        type="button"
                        disabled={busy}
                        onClick={() => setConfirmDelete(false)}
                        className="rounded-md border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs text-zinc-400 transition hover:text-zinc-100"
                      >
                        Cancel
                      </button>
                    </div>
                  ) : (
                    <button
                      type="button"
                      onClick={() => setConfirmDelete(true)}
                      className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] px-3 py-1.5 text-xs font-medium text-zinc-300 transition hover:bg-red-500/10 hover:text-red-400"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                      Delete Project
                    </button>
                  )}
                </div>
              )}
            </div>
          )}
        </div>
      </div>

      {/* Drawer: New Project */}
      <SlideOverDrawer
        open={openDrawer === 'create'}
        title="New Project Workspace"
        subtitle="Create a workspace to share your existing Git repository with teammates (Git remains read-only)."
        onClose={() => setOpenDrawer(null)}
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

      {/* Drawer: Join with Invite Code */}
      <SlideOverDrawer
        open={openDrawer === 'join'}
        title="Join with Invite Code"
        subtitle="Enter the MSM-XXXX-XXXX invite code shared by your teammate."
        onClose={() => setOpenDrawer(null)}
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

      {/* Drawer: Add Teammate */}
      <SlideOverDrawer
        open={openDrawer === 'invite'}
        title="Add Teammate"
        subtitle={
          detail
            ? `Add a new member to ${detail.name} or invite them by email.`
            : 'Add team member'
        }
        onClose={() => setOpenDrawer(null)}
      >
        <form onSubmit={handleAddMember} className="space-y-4">
          <p className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3 text-xs leading-relaxed text-zinc-400">
            They are listed as <span className="text-amber-400">Pending Invite</span> with the role you choose, and
            become <span className="text-emerald-400">Active</span> when they sign in and enter the project&apos;s
            invite code. No email is sent, so share the code yourself.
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
              onChange={(val) => setInviteRole(val as 'Member' | 'Maintainer')}
              options={[
                { value: 'Member', label: 'Member', description: 'Developer' },
                { value: 'Maintainer', label: 'Maintainer', description: 'Can manage members' },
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
    </div>
  );
}
