import { vi } from 'vitest';
import type {
  DeveloperActivitySummaryDto,
  PlanItemDto,
  ProjectDetailDto,
  ProjectSummaryDto,
  UserProfileDto,
} from '../lib/types';

export interface ApiCall {
  route: string;
  body: unknown;
  authorization: string | null;
}

type Reply = unknown | ((body: never) => unknown);

export function errorReply(status: number, body?: unknown): Response {
  return new Response(body === undefined ? '' : JSON.stringify(body), { status });
}

/** Answers fetch by "METHOD /path" (query ignored) and returns the recorded calls. Pass a function to compute a reply or return errorReply(). */
export function mockApi(routes: Record<string, Reply>): ApiCall[] {
  const calls: ApiCall[] = [];
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    const route = `${init.method ?? 'GET'} ${url.split('?')[0]}`;
    const body = init.body ? JSON.parse(init.body as string) : undefined;
    calls.push({ route, body, authorization: new Headers(init.headers).get('Authorization') });
    if (!(route in routes)) throw new Error(`No mock for ${route}`);
    const reply = routes[route];
    const result = typeof reply === 'function' ? await reply(body) : reply;
    if (result instanceof Response) return result;
    return result === undefined ? new Response(null, { status: 204 }) : Response.json(result);
  });
  return calls;
}

export function planItem(changes: Partial<PlanItemDto> = {}): PlanItemDto {
  return {
    id: changes.title ?? 'task',
    projectId: 'p1',
    repositoryName: 'shop',
    title: 'Task',
    status: 0,
    priority: 'Medium',
    targetFiles: [],
    createdAtUtc: '2026-01-01T00:00:00Z',
    updatedAtUtc: '2026-01-01T00:00:00Z',
    ...changes,
  };
}

/** A teammate named `name`, active and editing `files`. */
export function developer(
  name: string,
  files: string[] = [],
  changes: Partial<DeveloperActivitySummaryDto> = {}
): DeveloperActivitySummaryDto {
  return {
    developerEmail: `${name.toLowerCase()}@example.test`,
    developerName: name,
    repositoryName: 'shop',
    activeBranch: 'main',
    status: 0,
    modifiedFiles: files.map((relativePath) => ({
      relativePath,
      lastModifiedUtc: '2026-01-01T00:00:00Z',
      isStaged: false,
      changeType: 'modified',
    })),
    plannedFiles: [],
    lastHeartbeatUtc: '2026-01-01T00:00:00Z',
    ...changes,
  };
}

export const user: UserProfileDto = {
  id: 'u1',
  email: 'owner@example.test',
  displayName: 'Owner One',
  role: 'Developer',
  authMethod: 'Jwt',
};

export const project: ProjectSummaryDto = {
  id: 'p1',
  name: 'Shop',
  repositoryName: 'shop',
  inviteCode: 'MSM-TEST-CODE',
  currentUserRole: 'Owner',
  memberCount: 2,
  createdAtUtc: '2026-01-01T00:00:00Z',
};

export function projectDetail(currentUserRole = 'Owner'): ProjectDetailDto {
  const member = { status: 'Active', joinedAtUtc: '2026-01-01T00:00:00Z' };
  return {
    ...project,
    currentUserRole,
    members: [
      { ...member, id: 'm1', email: user.email, displayName: 'Owner One', role: 'Owner' },
      { ...member, id: 'm2', email: 'ann@example.test', displayName: 'Ann Dev', role: 'Member' },
    ],
  };
}
