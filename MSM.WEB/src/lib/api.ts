import type {
  ActivityRetentionDto,
  AdminOverviewDto,
  AdminUserSummaryDto,
  AuthResponseDto,
  CreatedUserDto,
  AzureDevOpsConfigSummaryDto,
  AzureDevOpsSyncResultDto,
  ContextResponseDto,
  CreatedPatResponseDto,
  DownloadInfoDto,
  EnableTwoFactorResponseDto,
  ForgotPasswordResponseDto,
  OverlapCheckResponseDto,
  PatSummaryDto,
  PlanItemDto,
  ProjectDetailDto,
  ProjectDiagramDto,
  ProjectMessageDto,
  ProjectMemberDto,
  ProjectSummaryDto,
  TaskClaimResponseDto,
  TeamActivityResponseDto,
  TwoFactorSetupResponseDto,
  TwoFactorStatusDto,
  UserProfileDto,
} from './types';
import { apiBase } from './serverUrl';

export class ApiError extends Error {
  status: number;
  errorCode?: string;
  correlationId?: string;
  constructor(status: number, message: string, errorCode?: string, correlationId?: string) {
    super(message);
    this.status = status;
    this.errorCode = errorCode;
    this.correlationId = correlationId;
  }
}

const ERROR_CODE_MESSAGES: Record<string, string> = {
  AUTH_INVALID_CREDENTIALS: 'Invalid email or password.',
  AUTH_EMAIL_ALREADY_EXISTS: 'An account with this email address already exists.',
  AUTH_UNAUTHORIZED: 'A valid session is required to perform this action.',
  AUTH_SESSION_INVALID: 'Your session is invalid or has expired. Please sign in again.',
  AUTH_TWO_FACTOR_REQUIRED: 'A two-factor authentication code is required for this account.',
  AUTH_TWO_FACTOR_INVALID_CODE: 'The verification or recovery code is invalid.',
  AUTH_TWO_FACTOR_CHALLENGE_EXPIRED: 'Your two-factor authentication session has expired. Please sign in again.',
  AUTH_TWO_FACTOR_NOT_CONFIGURED: 'Two-factor authentication is not configured for this account.',
  AUTH_TWO_FACTOR_ALREADY_ENABLED: 'Two-factor authentication is already enabled for this account.',
  AUTH_RESET_CODE_INVALID: 'The password reset code is invalid.',
  AUTH_RESET_CODE_EXPIRED: 'The password reset code is invalid or has expired.',
  AUTH_CURRENT_PASSWORD_INVALID: 'Your current password is incorrect.',
  AUTH_ACCOUNT_DISABLED: 'This account has been disabled. Contact your administrator.',
  EMAIL_DELIVERY_FAILED: 'The email delivery service is currently unavailable. Please try again later.',
  USER_NOT_FOUND: 'User not found.',
  ADMIN_LAST_ACCOUNT_PROTECTED: 'Cannot remove Admin privileges from the last Admin account.',
  ADMIN_OWN_ACCOUNT_PROTECTED: 'You cannot disable or delete your own account.',
  USER_OWNS_PROJECT: 'This user is the only owner of a project. Delete that project first, or disable the account instead.',
  PROJECT_NOT_FOUND: 'Project not found.',
  PROJECT_MEMBER_NOT_FOUND: 'Project member not found.',
  PROJECT_ACCESS_DENIED: 'You do not have permission to access this project or perform this action.',
  PROJECT_REPOSITORY_TAKEN: 'This repository is already linked to another project. Ask its owner for an invite code.',
  PROJECT_INVALID_INVITE_CODE: 'The invite code is invalid or has expired.',
  PROJECT_OWNER_CANNOT_BE_REMOVED: 'A project needs an Owner. Make another member an Owner first, or delete the project.',
  PLAN_ITEM_NOT_FOUND: 'Plan item not found.',
  DEVOPS_NOT_CONFIGURED: 'Azure DevOps integration is not configured for this project.',
  DEVOPS_SYNC_FAILED: 'An error occurred while syncing with Azure DevOps.',
  RATE_LIMITED: 'Too many requests. Please wait a moment and try again.',
  DATABASE_UNAVAILABLE: 'Unable to connect to the database right now. Please try again shortly.',
  UPSTREAM_TIMEOUT: 'The server timed out. Please try again.',
  INTERNAL_SERVER_ERROR: 'An unexpected server error occurred. Please try again.',
};

function fallbackStatusMessage(status: number, hasBody: boolean): string {
  switch (status) {
    case 400:
      return 'The submitted information is invalid. Please check your input.';
    case 401:
      return 'Session authentication failed. Please sign in again.';
    case 403:
      return 'You do not have permission to perform this action.';
    case 404:
      return 'The requested resource was not found.';
    case 409:
      return 'This action conflicts with existing records.';
    case 429:
      return 'Too many requests. Please wait a moment and try again.';
    case 500:
      return hasBody
        ? 'An unexpected server error occurred. Please try again.'
        : 'Unable to reach the server (HTTP 500). Please verify that the backend API (MSM.UI) is running.';
    case 502:
    case 503:
    case 504:
      return 'The server is currently unavailable. Please try again shortly.';
    default:
      return `Request failed (HTTP ${status}).`;
  }
}

async function requestJson<T>(
  url: string,
  token: string | null,
  options: RequestInit = {}
): Promise<T> {
  const headers = new Headers(options.headers);
  if (!headers.has('Content-Type') && options.body) {
    headers.set('Content-Type', 'application/json');
  }
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  let response: Response;
  try {
    response = await fetch(apiBase + url, { ...options, headers });
  } catch (err) {
    if (err instanceof DOMException && err.name === 'AbortError') {
      throw err;
    }
    throw new ApiError(
      0,
      'Unable to connect to the server. Please check your network connection or API URL.',
      'NETWORK_ERROR'
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  let parsed: unknown = null;
  if (text) {
    try {
      parsed = JSON.parse(text);
    } catch {
      parsed = null;
    }
  }

  if (!response.ok) {
    let errorCode: string | undefined;
    let correlationId: string | undefined;
    let serverMessage: string | undefined;

    if (parsed && typeof parsed === 'object') {
      const p = parsed as Record<string, unknown>;
      if (typeof p.errorCode === 'string') {
        errorCode = p.errorCode;
      }
      if (typeof p.correlationId === 'string') {
        correlationId = p.correlationId;
      }
      if (p.errors && typeof p.errors === 'object') {
        const firstErr = Object.values(p.errors as Record<string, string[]>).flat()[0];
        if (firstErr) serverMessage = firstErr;
      }
      if (!serverMessage) {
        if (typeof p.detail === 'string') {
          serverMessage = p.detail;
        } else if (typeof p.error === 'string') {
          serverMessage = p.error;
        } else if (typeof p.title === 'string') {
          serverMessage = p.title;
        }
      }
    }

    const mapped =
      errorCode && errorCode !== 'VALIDATION_ERROR' ? ERROR_CODE_MESSAGES[errorCode] : undefined;
    const message = mapped ?? serverMessage ?? fallbackStatusMessage(response.status, Boolean(text.trim()));
    throw new ApiError(response.status, message, errorCode, correlationId);
  }

  return parsed as T;
}

export const api = {
  login(email: string, password: string) {
    return requestJson<AuthResponseDto>('/api/auth/login', null, {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
  },

  register(email: string, password: string, displayName: string) {
    return requestJson<AuthResponseDto>('/api/auth/register', null, {
      method: 'POST',
      body: JSON.stringify({ email, password, displayName: displayName || null }),
    });
  },

  verifyTwoFactorLogin(challengeToken: string, code: string) {
    return requestJson<AuthResponseDto>('/api/auth/2fa/verify-login', null, {
      method: 'POST',
      body: JSON.stringify({ challengeToken, code }),
    });
  },

  forgotPassword(email: string) {
    return requestJson<ForgotPasswordResponseDto>('/api/auth/forgot-password', null, {
      method: 'POST',
      body: JSON.stringify({ email }),
    });
  },

  resetPassword(email: string, code: string, newPassword: string) {
    return requestJson<void>('/api/auth/reset-password', null, {
      method: 'POST',
      body: JSON.stringify({ email, code, newPassword }),
    });
  },

  changePassword(token: string, currentPassword: string, newPassword: string) {
    return requestJson<void>('/api/auth/change-password', token, {
      method: 'POST',
      body: JSON.stringify({ currentPassword, newPassword }),
    });
  },

  getTwoFactorStatus(token: string) {
    return requestJson<TwoFactorStatusDto>('/api/auth/2fa/status', token);
  },

  setupTwoFactor(token: string) {
    return requestJson<TwoFactorSetupResponseDto>('/api/auth/2fa/setup', token, {
      method: 'POST',
    });
  },

  enableTwoFactor(token: string, code: string) {
    return requestJson<EnableTwoFactorResponseDto>('/api/auth/2fa/enable', token, {
      method: 'POST',
      body: JSON.stringify({ code }),
    });
  },

  disableTwoFactor(token: string, currentPassword: string, code: string) {
    return requestJson<void>('/api/auth/2fa/disable', token, {
      method: 'POST',
      body: JSON.stringify({ currentPassword, code }),
    });
  },

  regenerateRecoveryCodes(token: string, currentPassword: string, code: string) {
    return requestJson<EnableTwoFactorResponseDto>('/api/auth/2fa/recovery-codes', token, {
      method: 'POST',
      body: JSON.stringify({ currentPassword, code }),
    });
  },

  getMe(token: string) {
    return requestJson<UserProfileDto>('/api/auth/me', token);
  },

  updateProfile(
    token: string,
    payload: { displayName?: string | null; azureUniqueName?: string | null }
  ) {
    return requestJson<UserProfileDto>('/api/auth/profile', token, {
      method: 'PATCH',
      body: JSON.stringify(payload),
    });
  },

  approveDevice(token: string, codeChallenge: string, deviceName: string) {
    return requestJson<{ code: string; expiresAtUtc: string }>('/api/auth/device/approve', token, {
      method: 'POST',
      body: JSON.stringify({ codeChallenge, deviceName }),
    });
  },

  listTokens(token: string) {
    return requestJson<PatSummaryDto[]>('/api/auth/tokens', token);
  },

  createToken(token: string, name: string, expiryDays: number) {
    return requestJson<CreatedPatResponseDto>('/api/auth/tokens', token, {
      method: 'POST',
      body: JSON.stringify({ name, expiryDays }),
    });
  },

  revokeToken(token: string, id: string) {
    return requestJson<void>(`/api/auth/tokens/${id}`, token, { method: 'DELETE' });
  },

  getActivity(token: string, repository?: string) {
    const query = repository ? `?repository=${encodeURIComponent(repository)}` : '';
    return requestJson<TeamActivityResponseDto>(`/api/team/activity${query}`, token);
  },

  checkOverlap(
    token: string,
    payload: {
      requesterEmail: string;
      repositoryName: string;
      activeBranch: string;
      taskDescription: string;
      plannedFiles: string[];
    }
  ) {
    return requestJson<OverlapCheckResponseDto>('/api/team/overlap/check', token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  claimTask(
    token: string,
    payload: {
      developerEmail: string;
      developerName?: string | null;
      repositoryName: string;
      activeBranch: string;
      summary: string;
      plannedFiles: string[];
    }
  ) {
    return requestJson<TaskClaimResponseDto>('/api/team/tasks/claim', token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  getContext(
    token: string,
    payload: { repositoryName: string; query: string; files?: string[]; maxItems?: number }
  ) {
    return requestJson<ContextResponseDto>('/api/team/context', token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  listProjects(token: string) {
    return requestJson<ProjectSummaryDto[]>('/api/projects', token);
  },

  createProject(
    token: string,
    payload: { name: string; repositoryName: string; description?: string }
  ) {
    return requestJson<ProjectDetailDto>('/api/projects', token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  getProjectDetail(token: string, id: string) {
    return requestJson<ProjectDetailDto>(`/api/projects/${id}`, token);
  },

  addProjectMember(
    token: string,
    projectId: string,
    payload: { email: string; displayName?: string; role: string }
  ) {
    return requestJson<ProjectMemberDto>(`/api/projects/${projectId}/members`, token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  deleteProject(token: string, projectId: string) {
    return requestJson<void>(`/api/projects/${projectId}`, token, { method: 'DELETE' });
  },

  removeProjectMember(token: string, projectId: string, memberId: string) {
    return requestJson<void>(`/api/projects/${projectId}/members/${memberId}`, token, {
      method: 'DELETE',
    });
  },

  regenerateInviteCode(token: string, projectId: string) {
    return requestJson<{ inviteCode: string }>(`/api/projects/${projectId}/invite-code/regenerate`, token, {
      method: 'POST',
    });
  },

  joinProjectByCode(token: string, inviteCode: string) {
    return requestJson<ProjectDetailDto>('/api/projects/join', token, {
      method: 'POST',
      body: JSON.stringify({ inviteCode }),
    });
  },

  configureAzureDevOps(
    token: string,
    projectId: string,
    payload: {
      organizationUrl: string;
      projectName: string;
      repositoryName: string;
      personalAccessToken?: string;
    }
  ) {
    return requestJson<AzureDevOpsConfigSummaryDto>(`/api/projects/${projectId}/devops-config`, token, {
      method: 'PUT',
      body: JSON.stringify(payload),
    });
  },

  syncAzureDevOps(token: string, projectId: string) {
    return requestJson<AzureDevOpsSyncResultDto>(`/api/projects/${projectId}/devops-sync`, token, {
      method: 'POST',
    });
  },

  listPlanItems(token: string, projectId: string) {
    return requestJson<PlanItemDto[]>(`/api/projects/${projectId}/plan`, token);
  },

  createPlanItem(
    token: string,
    projectId: string,
    payload: {
      title: string;
      description?: string;
      acceptanceCriteria?: string;
      priority: string;
      assigneeEmail?: string;
      linkedBranch?: string;
      targetFiles?: string[];
      milestone?: string;
      section?: string;
    }
  ) {
    return requestJson<PlanItemDto>(`/api/projects/${projectId}/plan`, token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  importMarkdownPlan(token: string, projectId: string, markdown: string) {
    return requestJson<PlanItemDto[]>(`/api/projects/${projectId}/plan/import-markdown`, token, {
      method: 'POST',
      body: JSON.stringify({ markdown }),
    });
  },

  getDiagrams(token: string, projectId: string) {
    return requestJson<ProjectDiagramDto[]>(`/api/projects/${projectId}/diagrams`, token);
  },

  /** Adds a diagram, or replaces the one with the same title. */
  saveDiagram(token: string, projectId: string, diagram: Pick<ProjectDiagramDto, 'title' | 'kind' | 'source'>) {
    return requestJson<ProjectDiagramDto>(`/api/projects/${projectId}/diagrams`, token, {
      method: 'POST',
      body: JSON.stringify(diagram),
    });
  },

  deleteDiagram(token: string, projectId: string, diagramId: string) {
    return requestJson<void>(`/api/projects/${projectId}/diagrams/${diagramId}`, token, { method: 'DELETE' });
  },

  getMessages(token: string, projectId: string, planItemId?: string) {
    const query = planItemId ? `?planItemId=${planItemId}` : '';
    return requestJson<ProjectMessageDto[]>(`/api/projects/${projectId}/messages${query}`, token);
  },

  postMessage(token: string, projectId: string, text: string, planItemId?: string) {
    return requestJson<ProjectMessageDto>(`/api/projects/${projectId}/messages`, token, {
      method: 'POST',
      body: JSON.stringify({ text, planItemId }),
    });
  },

  updatePlanItem(
    token: string,
    projectId: string,
    itemId: string,
    payload: {
      status?: number;
      assigneeEmail?: string;
      linkedBranch?: string;
      linkedPrUrl?: string;
      title?: string;
      description?: string;
    }
  ) {
    return requestJson<PlanItemDto>(`/api/projects/${projectId}/plan/${itemId}`, token, {
      method: 'PATCH',
      body: JSON.stringify(payload),
    });
  },

  deletePlanItem(token: string, projectId: string, itemId: string) {
    return requestJson<void>(`/api/projects/${projectId}/plan/${itemId}`, token, {
      method: 'DELETE',
    });
  },

  getDownloadsInfo() {
    return requestJson<DownloadInfoDto>('/api/downloads/info', null);
  },

  getAdminOverview(token: string) {
    return requestJson<AdminOverviewDto>('/api/admin/overview', token);
  },

  getActivityRetention(token: string) {
    return requestJson<ActivityRetentionDto>('/api/admin/activity-retention', token);
  },

  updateActivityRetention(token: string, hours: number) {
    return requestJson<ActivityRetentionDto>('/api/admin/activity-retention', token, {
      method: 'PUT',
      body: JSON.stringify({ hours }),
    });
  },

  /** Deletes old activity now instead of at the next hourly run. */
  deleteOldActivity(token: string) {
    return requestJson<{ deleted: number }>('/api/admin/activity-cleanup', token, { method: 'POST' });
  },

  updateUserRole(token: string, userId: string, role: string) {
    return requestJson<AdminUserSummaryDto>(`/api/admin/users/${userId}/role`, token, {
      method: 'PATCH',
      body: JSON.stringify({ role }),
    });
  },

  setUserDisabled(token: string, userId: string, disabled: boolean) {
    return requestJson<AdminUserSummaryDto>(`/api/admin/users/${userId}/status`, token, {
      method: 'PATCH',
      body: JSON.stringify({ disabled }),
    });
  },

  createUser(token: string, payload: { email: string; displayName: string; role: string }) {
    return requestJson<CreatedUserDto>('/api/admin/users', token, {
      method: 'POST',
      body: JSON.stringify(payload),
    });
  },

  deleteUser(token: string, userId: string) {
    return requestJson<void>(`/api/admin/users/${userId}`, token, { method: 'DELETE' });
  },
};
