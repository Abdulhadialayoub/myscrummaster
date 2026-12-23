import * as signalR from '@microsoft/signalr';
import type {
  ContextItemDto,
  DeveloperActivitySummaryDto,
  PlanItemDto,
  ProjectMemberEventDto,
  TaskClaimResponseDto,
} from './types';

export interface BrainHubCallbacks {
  onStateChange: (state: 'connected' | 'reconnecting' | 'disconnected') => void;
  onActivityUpdated: (activity: DeveloperActivitySummaryDto) => void;
  onTaskClaimed: (claim: TaskClaimResponseDto) => void;
  onDevOpsEvent: (item: ContextItemDto) => void;
  onPlanItemUpdated: (item: PlanItemDto) => void;
  onMemberJoined?: (memberEvent: ProjectMemberEventDto) => void;
}

export function createBrainHubConnection(
  token: string,
  repositoryName: string,
  callbacks: BrainHubCallbacks
): signalR.HubConnection {
  const connection = new signalR.HubConnectionBuilder()
    .withUrl('/hubs/project-brain', {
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
