import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react';
import { api } from '../../lib/api';
import { findMentionQuery, matchMembers, mentionLabel } from '../../lib/mentions';
import type { ProjectMemberDto } from '../../lib/types';

interface MessageInputProps {
  token: string;
  projectId: string;
  value: string;
  onChange: (value: string) => void;
  onSend: () => void;
}

/** Text box of a message. Typing @ offers the members of the project; Enter sends. */
export function MessageInput({ token, projectId, value, onChange, onSend }: MessageInputProps) {
  const [caret, setCaret] = useState(0);
  const [members, setMembers] = useState<ProjectMemberDto[]>([]);
  const [loadFailed, setLoadFailed] = useState(false);
  const [active, setActive] = useState(0);
  const [closedAt, setClosedAt] = useState<number | null>(null);
  const inputRef = useRef<HTMLTextAreaElement>(null);
  const listId = useId();

  const mention = findMentionQuery(value, caret);
  const typing = mention !== null;
  const options = mention && mention.at !== closedAt ? matchMembers(members, mention.query) : [];
  const activeIndex = Math.min(active, options.length - 1);

  // Loaded on each new @, so people who just joined are in the list.
  useEffect(() => {
    if (!typing) return;
    let current = true;
    api
      .getProjectDetail(token, projectId)
      .then((detail) => {
        if (!current) return;
        setMembers(detail.members);
        setLoadFailed(false);
      })
      .catch(() => {
        if (current) setLoadFailed(true);
      });
    return () => {
      current = false;
    };
  }, [typing, token, projectId]);

  function choose(member: ProjectMemberDto) {
    const input = inputRef.current;
    if (!input || !mention) return;
    input.focus();
    input.setRangeText(`@${mentionLabel(member, members)} `, mention.at, caret, 'end');
    onChange(input.value);
    setCaret(input.selectionStart);
  }

  function handleKeyDown(event: KeyboardEvent) {
    // isComposing: Enter also confirms a word in Arabic, Chinese and other input methods.
    if (event.nativeEvent.isComposing) return;
    if (options.length > 0) {
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        const step = event.key === 'ArrowDown' ? 1 : -1;
        setActive((activeIndex + step + options.length) % options.length);
        return;
      }
      if (event.key === 'Enter' || event.key === 'Tab') {
        event.preventDefault();
        choose(options[activeIndex]);
        return;
      }
      if (event.key === 'Escape') {
        // Closes only the list, not the drawer around it.
        event.stopPropagation();
        setClosedAt(mention?.at ?? null);
        return;
      }
    }
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      onSend();
    }
  }

  return (
    <div className="relative min-w-0 flex-1">
      {options.length > 0 && (
        <ul
          id={listId}
          role="listbox"
          aria-label="Mention a member"
          className="msm-scrollbar absolute bottom-full left-0 z-20 mb-1 max-h-44 w-full max-w-xs overflow-y-auto rounded-lg border border-white/[0.12] bg-[#111113] p-1 shadow-lg"
        >
          {options.map((member, index) => (
            <li
              key={member.id}
              id={`${listId}-${index}`}
              role="option"
              aria-selected={index === activeIndex}
              // Keeps the focus and the caret in the text box.
              onMouseDown={(event) => event.preventDefault()}
              onClick={() => choose(member)}
              className={`cursor-pointer rounded-md px-2.5 py-1.5 ${index === activeIndex ? 'bg-white/[0.09]' : 'hover:bg-white/[0.04]'}`}
            >
              <div className="truncate font-medium text-zinc-100">{member.displayName || member.email}</div>
              {member.displayName && <div className="truncate text-[11px] text-zinc-500">{member.email}</div>}
            </li>
          ))}
        </ul>
      )}
      <textarea
        ref={inputRef}
        dir="auto"
        rows={2}
        maxLength={2000}
        value={value}
        onChange={(event) => {
          onChange(event.target.value);
          setCaret(event.target.selectionStart);
          setActive(0);
          setClosedAt(null);
        }}
        onSelect={(event) => setCaret(event.currentTarget.selectionStart)}
        onBlur={() => setClosedAt(mention?.at ?? null)}
        onKeyDown={handleKeyDown}
        aria-label="Message"
        aria-autocomplete="list"
        aria-controls={options.length > 0 ? listId : undefined}
        aria-activedescendant={options.length > 0 ? `${listId}-${activeIndex}` : undefined}
        placeholder="Write a message. Type @ to mention someone. Do not paste code or passwords."
        className="block w-full resize-none rounded-lg border border-white/[0.10] bg-[#09090B] px-3 py-2 text-zinc-100 placeholder:text-zinc-500"
      />
      {typing && loadFailed && (
        <p role="alert" className="mt-1 text-[11px] text-amber-400">
          The member list could not be loaded. You can still type a full name after the @.
        </p>
      )}
    </div>
  );
}
