import type { ProjectMemberDto } from './types';

export interface MentionQuery {
  /** Position of the @. */
  at: number;
  query: string;
}

/** The name being typed after an @ right before the caret, or null. The @ inside an email address does not count. */
export function findMentionQuery(text: string, caret: number): MentionQuery | null {
  const match = /(?:^|[^\p{L}\p{N}])@([^@\n]{0,60})$/u.exec(text.slice(0, caret));
  return match ? { at: caret - match[1].length - 1, query: match[1].toLowerCase() } : null;
}

/** Active members whose name, a later word of it, or email starts with the query. */
export function matchMembers(members: ProjectMemberDto[], query: string): ProjectMemberDto[] {
  return members.filter((member) => {
    const name = member.displayName?.toLowerCase() ?? '';
    return (
      member.status === 'Active' &&
      (name.startsWith(query) || name.includes(` ${query}`) || member.email.toLowerCase().startsWith(query))
    );
  });
}

/** What to write after the @. A name that two members share would mean both, so those get their email. */
export function mentionLabel(member: ProjectMemberDto, members: ProjectMemberDto[]): string {
  const name = member.displayName?.trim();
  const shared = members.some((m) => m.id !== member.id && m.displayName?.trim().toLowerCase() === name?.toLowerCase());
  return name && !shared ? name : member.email;
}
