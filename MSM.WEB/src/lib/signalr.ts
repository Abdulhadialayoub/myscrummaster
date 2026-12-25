import * as signalR from '@microsoft/signalr';
import type {
  ContextItemDto,
  DeveloperActivitySummaryDto,
  HubState,
  PlanItemDto,
  ProjectMemberEventDto,
  ProjectMemberLeftDto,
  ProjectMessageDto,
  TaskAssignedDto,
  TaskClaimResponseDto,
} from './types';
import { apiBase } from './serverUrl';

export interface TeamHubCallbacks {
  onStateChange: (state: HubState) => void;
  onActivityUpdated: (activity: DeveloperActivitySummaryDto) => void;
  onTaskClaimed: (claim: TaskClaimResponseDto) => void;
  onDevOpsEvent: (item: ContextItemDto) => void;
  onPlanItemUpdated: (item: PlanItemDto) => void;
  /** Someone else gave the signed-in user a task, in any of their projects. */
  onTaskAssigned: (task: TaskAssignedDto) => void;
  /** A message in any of the signed-in user's projects, their own included. */
  onMessagePosted: (message: ProjectMessageDto) => void;
  /** Someone saved or deleted a diagram of the open repository's project. */
  onDiagramsChanged: () => void;
  onMemberJoined?: (memberEvent: ProjectMemberEventDto) => void;
  /** Someone left or was removed, in any of the signed-in user's projects; also the user themselves. */
  onMemberLeft: (memberLeft: ProjectMemberLeftDto) => void;
}

export function createTeamHubConnection(
  token: string,
  repositoryName: string,
  callbacks: TeamHubCallbacks
): signalR.HubConnection {
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(`${apiBase}/hubs/team`, {
      accessTokenFactory: () => token,
    })
    .withAutomaticReconnect()
    .configureLogging(signalR.LogLevel.Warning)
    .build();

  connection.on('ActivityUpdated', callbacks.onActivityUpdated);
  connection.on('TaskClaimed', callbacks.onTaskClaimed);
  connection.on('DevOpsEventReceived', callbacks.onDevOpsEvent);
  connection.on('PlanItemUpdated', callbacks.onPlanItemUpdated);
  connection.on('TaskAssigned', callbacks.onTaskAssigned);
  connection.on('MessagePosted', callbacks.onMessagePosted);
  connection.on('DiagramsChanged', callbacks.onDiagramsChanged);
  connection.on('MemberLeft', callbacks.onMemberLeft);
  if (callbacks.onMemberJoined) {
    connection.on('MemberJoined', callbacks.onMemberJoined);
  }

  connection.onreconnecting(() => callbacks.onStateChange('reconnecting'));
  connection.onreconnected(async () => {
    callbacks.onStateChange('connected');
    if (repositoryName) {
      await connection.invoke('JoinRepository', repositoryName).catch(() => undefined);
    }
  });
  connection.onclose(() => callbacks.onStateChange('disconnected'));

  return connection;
}
