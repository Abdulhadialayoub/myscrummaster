import { useEffect, useRef, useState } from 'react';
import gsap from 'gsap';
import { FolderKanban, FolderPlus, LogOut, Ticket, Trash2, Users } from 'lucide-react';
import { api, ApiError } from '../lib/api';
import type { NotifyFn, ProjectDetailDto, ProjectSummaryDto, UserProfileDto } from '../lib/types';
import { ConfirmActionCard } from './projects/ConfirmActionCard';
import { AddMemberDrawer, CreateProjectDrawer, JoinProjectDrawer } from './projects/ProjectDrawers';
import { ProjectListRail } from './projects/ProjectListRail';
import { ProjectOverviewCard } from './projects/ProjectOverviewCard';
import { ProjectDetailSkeleton, ProjectsSkeleton } from './projects/ProjectSkeletons';
import { TeamMembersCard } from './projects/TeamMembersCard';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface ProjectsPanelProps {
  token: string;
  user: UserProfileDto | null;
  projects: ProjectSummaryDto[];
  loadingProjects?: boolean;
  selectedProjectId: string | null;
  onSelectProject: (project: ProjectSummaryDto) => void;
  onProjectsChanged: (preferredProjectId?: string) => void;
  onNavigateTab?: (tab: 'radar' | 'plan' | 'devops') => void;
  onNotify?: NotifyFn;
}

type DrawerKind = 'create' | 'join' | 'invite' | null;

export function ProjectsPanel({
  token,
  user,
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
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const detailRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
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

  function openDrawerFor(kind: 'create' | 'join' | 'invite') {
    setError(null);
    setOpenDrawer(kind);
  }

  function handleSaved(message: string, projectId: string) {
    setOpenDrawer(null);
    setFeedback(message);
    onNotify?.(message, 'success');
    onProjectsChanged(projectId);
  }

  function handleOpened(project: ProjectDetailDto, message: string) {
    setDetail(project);
    handleSaved(message, project.id);
  }

  async function handleMemberAdded(message: string) {
    if (!detail) return;
    await refreshDetail(detail.id);
    handleSaved(message, detail.id);
  }

  async function handleRemoveMember(memberId: string) {
    if (!detail) return;
    setError(null);
    setFeedback(null);
    try {
      await api.removeProjectMember(token, detail.id, memberId);
      await refreshDetail(detail.id);
      onProjectsChanged(detail.id);
      onNotify?.('Member removed from project.', 'info');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to remove member.');
    }
  }

  async function handleLeaveProject(memberId: string) {
    if (!detail) return;
    setError(null);
    setFeedback(null);
    try {
      await api.removeProjectMember(token, detail.id, memberId);
      onNotify?.(`You left '${detail.name}'.`, 'info');
      onProjectsChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to leave the project.');
    }
  }

  async function handleDeleteProject() {
    if (!detail) return;
    setError(null);
    setFeedback(null);
    try {
      await api.deleteProject(token, detail.id);
      onNotify?.(`Project '${detail.name}' deleted.`, 'info');
      onProjectsChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to delete project.');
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

  const canOwn = detail?.currentUserRole === 'Owner';
  const activeMembers = detail?.members.filter((m) => m.status === 'Active') ?? [];
  const me = activeMembers.find(
    (m) => user && (m.developerId === user.id || m.email.toLowerCase() === user.email.toLowerCase())
  );
  const isOnlyOwner = me?.role === 'Owner' && !activeMembers.some((m) => m !== me && m.role === 'Owner');
  const drawerProps = { token, onClose: () => setOpenDrawer(null), onFeedback: setFeedback };

  return (
    <div className="space-y-5">
      {/* Master-Detail Workspace Grid */}
      <div className="grid gap-5 lg:grid-cols-12">
        <ProjectListRail
          projects={projects}
          loading={loadingProjects}
          selectedProjectId={selectedProjectId}
          onSelectProject={onSelectProject}
          onCreate={() => openDrawerFor('create')}
          onJoin={() => openDrawerFor('join')}
        />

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
            <ProjectsSkeleton />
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
                  onClick={() => openDrawerFor('create')}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  <FolderPlus className="h-3.5 w-3.5" />
                  Create New Project
                </button>
                <button
                  type="button"
                  onClick={() => openDrawerFor('join')}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-2 text-xs font-medium text-zinc-200 transition hover:bg-white/[0.07]"
                >
                  <Ticket className="h-3.5 w-3.5 text-zinc-400" />
                  Join with Invite Code
                </button>
              </div>
            </SpotlightCard>
          ) : loadingDetail ? (
            <ProjectDetailSkeleton />
          ) : !detail ? (
            <SpotlightCard className="p-8 text-center">
              <Users className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
              <div className="text-sm font-medium text-zinc-300">
                Select a project from the left to view its team and invite code
              </div>
            </SpotlightCard>
          ) : (
            <div ref={detailRef} className="space-y-5">
              <ProjectOverviewCard
                detail={detail}
                canOwn={canOwn}
                onRegenerateCode={() => void handleRegenerateCode()}
                onNavigateTab={onNavigateTab}
                onNotify={onNotify}
              />
              <TeamMembersCard
                detail={detail}
                canManage={canOwn || detail.currentUserRole === 'Maintainer'}
                onAddMember={() => openDrawerFor('invite')}
                onRemoveMember={handleRemoveMember}
              />
              {me && (
                <ConfirmActionCard
                  icon={LogOut}
                  label="Leave Project"
                  text={
                    isOnlyOwner
                      ? 'You are the only Owner. To leave, first make a teammate an Owner: enter their email under Add Member.'
                      : 'Leave this project. The others stay in it and are told that you left.'
                  }
                  confirmText={`Leave '${detail.name}'? You lose access at once and need the invite code to come back. Your tasks stay in the plan.`}
                  confirmLabel="Leave"
                  busyLabel="Leaving..."
                  disabled={isOnlyOwner}
                  onConfirm={() => handleLeaveProject(me.id)}
                />
              )}
              {canOwn && (
                <ConfirmActionCard
                  icon={Trash2}
                  label="Delete Project"
                  text="Delete this project. Your Git repository is not affected."
                  confirmText={`Delete '${detail.name}' with its plan, team and activity for everyone? This cannot be undone.`}
                  confirmLabel="Delete Permanently"
                  busyLabel="Deleting..."
                  onConfirm={handleDeleteProject}
                />
              )}
            </div>
          )}
        </div>
      </div>

      <CreateProjectDrawer {...drawerProps} open={openDrawer === 'create'} onOpened={handleOpened} />
      <JoinProjectDrawer {...drawerProps} open={openDrawer === 'join'} onOpened={handleOpened} />
      <AddMemberDrawer
        {...drawerProps}
        open={openDrawer === 'invite'}
        detail={detail}
        onAdded={handleMemberAdded}
      />
    </div>
  );
}
