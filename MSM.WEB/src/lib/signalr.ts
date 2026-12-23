import * as signalR from '@microsoft/signalr';
import type {
  ContextItemDto,
  DeveloperActivitySummaryDto,
  HubState,
  PlanItemDto,
  ProjectMemberEventDto,
  TaskClaimResponseDto,
} from './types';
import { apiBase } from './serverUrl';

export interface TeamHubCallbacks {
  onStateChange: (state: HubState) => void;
  onActivityUpdated: (activity: DeveloperActivitySummaryDto) => void;
  onTaskClaimed: (claim: TaskClaimResponseDto) => void;
  onDevOpsEvent: (item: ContextItemDto) => void;
  onPlanItemUpdated: (item: PlanItemDto) => void;
  onMemberJoined?: (memberEvent: ProjectMemberEventDto) => void;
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
