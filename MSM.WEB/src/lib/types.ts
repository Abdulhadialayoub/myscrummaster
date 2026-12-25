export type ActivityStatus = 0 | 1 | 2 | 'Active' | 'Idle' | 'Stale';
export type OverlapStatus = 0 | 1 | 2 | 3 | 'Clear' | 'Related' | 'InProgress' | 'DirectConflict';

export function normalizeActivityStatus(value: ActivityStatus): 'Active' | 'Idle' | 'Stale' {
  if (value === 0 || value === 'Active') return 'Active';
  if (value === 1 || value === 'Idle') return 'Idle';
  return 'Stale';
}

export function normalizeOverlapStatus(
  value: OverlapStatus
): 'Clear' | 'Related' | 'InProgress' | 'DirectConflict' {
  if (value === 3 || value === 'DirectConflict') return 'DirectConflict';
  if (value === 2 || value === 'InProgress') return 'InProgress';
  if (value === 1 || value === 'Related') return 'Related';
  return 'Clear';
}

export interface UserProfileDto {
  id: string;
  email: string;
  displayName?: string | null;
  role: string;
  authMethod: string;
  twoFactorEnabled?: boolean;
  azureUniqueName?: string | null;
  createdAtUtc?: string | null;
  lastSeenAtUtc?: string | null;
}

export interface AuthResponseDto {
  accessToken: string;
  expiresAtUtc: string;
  user: UserProfileDto;
  requiresTwoFactor?: boolean;
  twoFactorChallengeToken?: string | null;
}

export interface TwoFactorStatusDto {
  enabled: boolean;
  enabledAtUtc?: string | null;
  remainingRecoveryCodes: number;
}

export interface TwoFactorSetupResponseDto {
  manualKey: string;
  otpAuthUri: string;
  issuer: string;
  accountEmail: string;
}

export interface EnableTwoFactorResponseDto {
  enabled: boolean;
  recoveryCodes: string[];
}

export interface ForgotPasswordResponseDto {
  message: string;
  devPreviewCode?: string | null;
  expiresAtUtc?: string | null;
}

export interface CreatedPatResponseDto {
  id: string;
  name: string;
  tokenPrefix: string;
  plainTextToken: string;
  createdAtUtc: string;
  expiresAtUtc: string;
}

export interface PatSummaryDto {
  id: string;
  name: string;
  tokenPrefix: string;
  createdAtUtc: string;
  lastUsedAtUtc?: string | null;
  expiresAtUtc: string;
  isRevoked: boolean;
}

export interface ActiveFileDto {
  relativePath: string;
  lastModifiedUtc: string;
  isStaged: boolean;
  changeType: string;
  linesAdded?: number | null;
  linesDeleted?: number | null;
  changedSymbols?: string[] | null;
}

export interface DeveloperActivitySummaryDto {
  developerEmail: string;
  developerName?: string | null;
  repositoryName: string;
  activeBranch: string;
  status: ActivityStatus;
  modifiedFiles: ActiveFileDto[];
  claimedTaskSummary?: string | null;
  plannedFiles: string[];
  lastHeartbeatUtc: string;
  /** AI agents of this person that work on a task right now. */
  agents?: AgentWorkDto[] | null;
}

export interface AgentWorkDto {
  id: string;
  name: string;
  tasks: string[];
  files: string[];
}

export interface TeamActivityResponseDto {
  repositoryName?: string | null;
  generatedAtUtc: string;
  activeDevelopers: DeveloperActivitySummaryDto[];
}

export interface OverlapMatchDto {
  developerEmail: string;
  developerName?: string | null;
  branch: string;
  activityStatus: ActivityStatus;
  severity: OverlapStatus;
  confidenceScore: number;
  matchedFiles: string[];
  activeTaskSummary?: string | null;
  lastActivityUtc: string;
}

export interface OverlapCheckResponseDto {
  hasOverlap: boolean;
  status: OverlapStatus;
  matches: OverlapMatchDto[];
  recommendation: string;
}

export interface ContextItemDto {
  sourceType: string;
  title: string;
  summary: string;
  authorEmail?: string | null;
  branch?: string | null;
  relatedFiles: string[];
  occurredAtUtc: string;
  externalUrl?: string | null;
}

export interface ContextResponseDto {
  repositoryName: string;
  query: string;
  relevantActiveWork: DeveloperActivitySummaryDto[];
  historicalContext: ContextItemDto[];
}

export interface TaskClaimResponseDto {
  claimId: string;
  developerEmail: string;
  developerName?: string | null;
  repositoryName: string;
  activeBranch: string;
  summary: string;
  plannedFiles: string[];
  createdAtUtc: string;
  expiresAtUtc: string;
}

export interface ProjectMemberDto {
  id: string;
  developerId?: string | null;
  email: string;
  displayName?: string | null;
  role: string;
  status: string;
  joinedAtUtc: string;
}

export interface ProjectSummaryDto {
  id: string;
  name: string;
  repositoryName: string;
  description?: string | null;
  inviteCode: string;
  currentUserRole: string;
  memberCount: number;
  createdAtUtc: string;
}

export interface AzureDevOpsConfigSummaryDto {
  isConfigured: boolean;
  organizationUrl?: string | null;
  projectName?: string | null;
  repositoryName?: string | null;
  hasPat: boolean;
  lastSyncedAtUtc?: string | null;
}

export interface AzureDevOpsSyncResultDto {
  commitsImported: number;
  pullRequestsImported: number;
  syncedAtUtc: string;
  message: string;
}

export interface ProjectDetailDto {
  id: string;
  name: string;
  repositoryName: string;
  description?: string | null;
  inviteCode: string;
  currentUserRole: string;
  createdAtUtc: string;
  members: ProjectMemberDto[];
  azureDevOpsConfig?: AzureDevOpsConfigSummaryDto | null;
}

export interface ProjectMemberEventDto {
  projectId: string;
  projectName: string;
  repositoryName: string;
  member: ProjectMemberDto;
}

export interface ProjectMemberLeftDto extends ProjectMemberEventDto {
  /** Email of the person who removed the member; empty when the member left. */
  removedBy?: string | null;
}

export type PlanItemStatus = 0 | 1 | 2 | 3 | 'Todo' | 'InProgress' | 'InReview' | 'Done';

export function normalizePlanStatus(
  status: PlanItemStatus
): 'Todo' | 'InProgress' | 'InReview' | 'Done' {
  if (status === 1 || status === 'InProgress') return 'InProgress';
  if (status === 2 || status === 'InReview') return 'InReview';
  if (status === 3 || status === 'Done') return 'Done';
  return 'Todo';
}

export interface PlanItemDto {
  id: string;
  projectId: string;
  repositoryName: string;
  title: string;
  description?: string | null;
  acceptanceCriteria?: string | null;
  milestone?: string | null;
  section?: string | null;
  status: PlanItemStatus;
  priority: string;
  assigneeEmail?: string | null;
  assigneeName?: string | null;
  linkedBranch?: string | null;
  linkedPrUrl?: string | null;
  targetFiles: string[];
  createdAtUtc: string;
  updatedAtUtc: string;
}

/** A member's name in a message: where it starts, its length with the @, and who it means. */
export interface MessageMentionDto {
  start: number;
  length: number;
  emails: string[];
}

export interface ProjectMessageDto {
  id: string;
  projectId: string;
  projectName: string;
  /** Null for the team chat. */
  planItemId?: string | null;
  planItemTitle?: string | null;
  authorEmail: string;
  authorName?: string | null;
  text: string;
  createdAtUtc: string;
  mentions: MessageMentionDto[];
}

export interface ProjectDiagramDto {
  id: string;
  projectId: string;
  title: string;
  /** Position in DIAGRAM_KINDS (lib/diagrams.ts). */
  kind: number;
  /** Mermaid text. */
  source: string;
  updatedAtUtc: string;
  updatedByEmail?: string | null;
}

export interface TaskAssignedDto {
  projectId: string;
  projectName: string;
  itemId: string;
  title: string;
  assignedBy: string;
}

export interface DownloadInfoDto {
  cliAvailable: boolean;
  cliSizeBytes: number;
  trayAvailable: boolean;
  traySizeBytes: number;
  installScriptUrl: string;
  cliDownloadUrl: string;
  trayDownloadUrl: string;
}

export interface AdminUserSummaryDto {
  id: string;
  email: string;
  displayName?: string | null;
  role: string;
  hasPassword: boolean;
  projectCount: number;
  createdAtUtc: string;
  lastSeenAtUtc: string;
  /** Set while the account is disabled. */
  disabledAtUtc?: string | null;
}

export interface CreatedUserDto {
  user: AdminUserSummaryDto;
  temporaryPassword: string;
}

/** How long commits, pull requests and task claims are kept. 0 keeps them forever. */
export interface ActivityRetentionDto {
  hours: number;
}

export interface AdminProjectSummaryDto {
  id: string;
  name: string;
  repositoryName: string;
  inviteCode: string;
  memberCount: number;
  devOpsConfigured: boolean;
  createdAtUtc: string;
}

export interface AdminOverviewDto {
  totalUsers: number;
  adminCount: number;
  totalProjects: number;
  activeLiveDevelopers: number;
  users: AdminUserSummaryDto[];
  projects: AdminProjectSummaryDto[];
}

export function toSafeHttpUrl(raw?: string | null): string | null {
  if (!raw) return null;
  try {
    const parsed = new URL(raw.trim());
    return parsed.protocol === 'https:' || parsed.protocol === 'http:' ? parsed.toString() : null;
  } catch {
    return null;
  }
}

export type HubState = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

export type NotifyFn = (message: string, tone?: 'success' | 'error' | 'info') => void;
