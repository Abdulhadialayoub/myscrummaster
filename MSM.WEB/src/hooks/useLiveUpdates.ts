import { useEffect, useRef, useState, type Dispatch, type RefObject, type SetStateAction } from 'react';
import { api, ApiError } from '../lib/api';
import { createTeamHubConnection } from '../lib/signalr';
import { playSound } from '../lib/sound';
import type {
  ContextItemDto,
  DeveloperActivitySummaryDto,
  HubState,
  NotifyFn,
  PlanItemDto,
  ProjectMessageDto,
  UserProfileDto,
} from '../lib/types';

/** SignalR itself stops trying after about 40 seconds. */
const RETRY_MS = 5000;

interface LiveUpdatesOptions {
  token: string | null;
  user: UserProfileDto | null;
  repositoryName: string;
  enabled: boolean;
  silent: boolean;
  selectedProjectIdRef: RefObject<string | null>;
  setDevelopers: Dispatch<SetStateAction<DeveloperActivitySummaryDto[]>>;
  setEvents: Dispatch<SetStateAction<ContextItemDto[]>>;
  setPlanItems: Dispatch<SetStateAction<PlanItemDto[]>>;
  reloadDashboard: () => Promise<void>;
  reloadProjects: (preferredId?: string) => Promise<void>;
  /** The server no longer accepts the session. */
  onUnauthorized: () => void;
  onDiagramsChanged: () => void;
  onMessage: (message: ProjectMessageDto) => void;
  /** True when the message is already on screen, so it needs no alert. */
  isReading: (message: ProjectMessageDto) => boolean;
  notify: NotifyFn;
}

/** Keeps one SignalR connection open for the active repository and applies its events. */
export function useLiveUpdates({
  token,
  user,
  repositoryName,
  enabled,
  silent,
  selectedProjectIdRef,
  setDevelopers,
  setEvents,
  setPlanItems,
  reloadDashboard,
  reloadProjects,
  onUnauthorized,
  onDiagramsChanged,
  onMessage,
  isReading,
  notify,
}: LiveUpdatesOptions): HubState {
  const [hubState, setHubState] = useState<HubState>('disconnected');
  const lastPlanSoundAtRef = useRef(0);

  // Refs keep the connection open when these values change.
  const userRef = useRef(user);
  userRef.current = user;
  const reloadDashboardRef = useRef(reloadDashboard);
  reloadDashboardRef.current = reloadDashboard;
  const reloadProjectsRef = useRef(reloadProjects);
  reloadProjectsRef.current = reloadProjects;
  const onUnauthorizedRef = useRef(onUnauthorized);
  onUnauthorizedRef.current = onUnauthorized;
  const onDiagramsChangedRef = useRef(onDiagramsChanged);
  onDiagramsChangedRef.current = onDiagramsChanged;
  const onMessageRef = useRef(onMessage);
  onMessageRef.current = onMessage;
  const isReadingRef = useRef(isReading);
  isReadingRef.current = isReading;
  const silentRef = useRef(silent);
  silentRef.current = silent;
  const notifyRef = useRef(notify);
  notifyRef.current = notify;

  useEffect(() => {
    const repo = repositoryName.trim();
    if (!token || !user?.id || !repo || !enabled) {
      setHubState('disconnected');
      return;
    }

    const session = token;
    let disposed = false;
    let lost = false;
    let retryTimer: number | undefined;

    function changeState(nextState: HubState) {
      if (disposed) return;
      setHubState(nextState);
      if (nextState === 'connected' && lost) {
        // Whatever happened meanwhile did not arrive as an event.
        void reloadDashboardRef.current();
        notifyRef.current('You are connected again.', 'info');
      }
      lost = nextState !== 'connected';
    }

    async function start() {
      try {
        await connection.start();
        if (disposed) return;
        changeState('connected');
      } catch {
        if (disposed) return;
        changeState('disconnected');
        retryTimer = window.setTimeout(() => void start(), RETRY_MS);
        // SignalR does not say why it was refused, so ask the API whether the session still works.
        api.getMe(session).catch((err) => {
          if (!disposed && err instanceof ApiError && err.status === 401) onUnauthorizedRef.current();
        });
        return;
      }
      await connection.invoke('JoinRepository', repo).catch(() => changeState('disconnected'));
    }

    setHubState('connecting');
    const connection = createTeamHubConnection(token, repo, {
      onStateChange: (nextState) => {
        changeState(nextState);
        // Closed after its own attempts to reconnect.
        if (!disposed && nextState === 'disconnected') void start();
      },
      onActivityUpdated: (updated) => {
        if (disposed) return;
        setDevelopers((prev) => {
          const idx = prev.findIndex(
            (d) =>
              d.developerEmail.toLowerCase() === updated.developerEmail.toLowerCase() &&
              d.repositoryName.toLowerCase() === updated.repositoryName.toLowerCase()
          );
          if (idx === -1) return [updated, ...prev];
          const next = [...prev];
          next[idx] = updated;
          return next;
        });
      },
      onTaskClaimed: (claim) => {
        if (disposed) return;
        const currentUser = userRef.current;
        const isOther =
          !currentUser || claim.developerEmail.toLowerCase() !== currentUser.email.toLowerCase();
        if (isOther) {
          if (!silentRef.current) playSound('activity');
          notifyRef.current(
            `${claim.developerName || claim.developerEmail} claimed a new task: ${claim.summary}`,
            'info'
          );
        }
        void reloadDashboardRef.current();
      },
      onDevOpsEvent: (item) => {
        if (disposed) return;
        if (!silentRef.current) playSound('devops');
        notifyRef.current(`DevOps event: ${item.title}`, 'info');
        setEvents((prev) => [item, ...prev].slice(0, 30));
      },
      onPlanItemUpdated: (updatedItem) => {
        if (disposed) return;
        if (selectedProjectIdRef.current && updatedItem.projectId !== selectedProjectIdRef.current) {
          return;
        }
        const now = Date.now();
        if (now - lastPlanSoundAtRef.current >= 800) {
          lastPlanSoundAtRef.current = now;
          if (!silentRef.current) playSound('additions');
        }
        setPlanItems((prev) => {
          const idx = prev.findIndex((p) => p.id === updatedItem.id);
          if (idx === -1) return [updatedItem, ...prev];
          const next = [...prev];
          next[idx] = updatedItem;
          return next;
        });
      },
      onTaskAssigned: (task) => {
        if (disposed) return;
        if (!silentRef.current) playSound('task');
        notifyRef.current(`${task.assignedBy} gave you a task in ${task.projectName}: ${task.title}`, 'info');
      },
      onMessagePosted: (message) => {
        if (disposed) return;
        onMessageRef.current(message);
        const myEmail = userRef.current?.email.toLowerCase();
        const isMine = message.authorEmail.toLowerCase() === myEmail;
        if (isMine || isReadingRef.current(message)) return;
        if (!silentRef.current) playSound('message');
        const text = message.text.length > 120 ? `${message.text.slice(0, 120)}…` : message.text;
        const mentionsMe = message.mentions.some((m) => m.emails.some((email) => email.toLowerCase() === myEmail));
        notifyRef.current(
          `${message.authorName || message.authorEmail} ${mentionsMe ? 'mentioned you in' : 'in'} ${message.planItemTitle || message.projectName}: ${text}`,
          'info'
        );
      },
      onDiagramsChanged: () => {
        if (!disposed) onDiagramsChangedRef.current();
      },
      onMemberJoined: (memberEvent) => {
        if (disposed) return;
        const currentUser = userRef.current;
        const actor = memberEvent.member.displayName || memberEvent.member.email;
        const isSelf =
          currentUser && memberEvent.member.email.toLowerCase() === currentUser.email.toLowerCase();
        if (!isSelf) {
          if (!silentRef.current) playSound('memberJoined');
          // Not 'success': that tone has a sound of its own.
          notifyRef.current(`${actor} joined "${memberEvent.projectName}".`, 'info');
        }
        void reloadProjectsRef.current(selectedProjectIdRef.current ?? undefined);
      },
      onMemberLeft: ({ member, projectName, removedBy }) => {
        if (disposed) return;
        const myEmail = userRef.current?.email.toLowerCase();
        const isMe = member.email.toLowerCase() === myEmail;
        // My own click already says what happened.
        if (removedBy ? removedBy.toLowerCase() !== myEmail : !isMe) {
          if (!silentRef.current) playSound('memberLeft');
          const who = isMe ? 'You were' : `${member.displayName || member.email} ${removedBy ? 'was' : 'left'}`;
          notifyRef.current(`${who} ${removedBy ? 'removed from ' : ''}"${projectName}".`, 'info');
        }
        void reloadProjectsRef.current(selectedProjectIdRef.current ?? undefined);
        if (!isMe) void reloadDashboardRef.current();
      },
    });

    void start();

    return () => {
      disposed = true;
      window.clearTimeout(retryTimer);
      void connection.stop();
    };
  }, [token, user?.id, repositoryName, enabled]);

  return hubState;
}
