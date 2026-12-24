import { useCallback, useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { Send } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { getInitials } from '../../lib/format';
import type { ProjectMessageDto } from '../../lib/types';

interface MessageThreadProps {
  token: string;
  projectId: string;
  /** Shows the notes of this task; without it, the project's team chat. */
  planItemId?: string;
  /** Any change reloads the messages, for example a new live message or a reconnect. */
  refreshKey: string;
  emptyText: string;
  listClassName: string;
}

/** Messages of one place, oldest first, with a box to write a new one. */
export function MessageThread({ token, projectId, planItemId, refreshKey, emptyText, listClassName }: MessageThreadProps) {
  const [messages, setMessages] = useState<ProjectMessageDto[] | null>(null);
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [sendError, setSendError] = useState<string | null>(null);
  const listRef = useRef<HTMLDivElement>(null);
  const requestRef = useRef(0);

  const load = useCallback(async () => {
    const request = ++requestRef.current;
    try {
      const loaded = await api.getMessages(token, projectId, planItemId);
      if (request !== requestRef.current) return;
      setMessages(loaded);
      setLoadError(null);
    } catch (err) {
      if (request !== requestRef.current) return;
      setLoadError(err instanceof ApiError ? err.message : 'Failed to load messages.');
    }
  }, [token, projectId, planItemId]);

  useEffect(() => {
    void load();
  }, [load, refreshKey]);

  useEffect(() => {
    const list = listRef.current;
    if (list) list.scrollTop = list.scrollHeight;
  }, [messages]);

  async function send() {
    if (sending || !text.trim()) return;
    setSending(true);
    setSendError(null);
    try {
      await api.postMessage(token, projectId, text.trim(), planItemId);
      setText('');
      await load();
    } catch (err) {
      setSendError(err instanceof ApiError ? err.message : 'The message was not sent.');
    } finally {
      setSending(false);
    }
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    void send();
  }

  function handleKeyDown(event: KeyboardEvent) {
    // isComposing: Enter also confirms a word in Arabic, Chinese and other input methods.
    if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      void send();
    }
  }

  return (
    <div className="text-xs">
      <div
        ref={listRef}
        role="log"
        aria-label="Messages"
        aria-busy={messages === null && !loadError}
        tabIndex={0}
        data-lenis-prevent=""
        className={`space-y-3 overflow-y-auto rounded-xl border border-white/[0.07] bg-[#09090B] p-4 ${listClassName}`}
      >
        {loadError ? (
          <div role="alert" className="flex flex-wrap items-center justify-between gap-2 text-red-400">
            <span>{loadError}</span>
            <button
              type="button"
              onClick={() => void load()}
              className="rounded-md border border-red-500/30 bg-red-500/10 px-2.5 py-1 font-medium text-red-200 hover:bg-red-500/20"
            >
              Retry
            </button>
          </div>
        ) : messages === null ? (
          [0, 1].map((i) => <div key={i} className="h-10 animate-pulse rounded-lg bg-white/[0.04]" />)
        ) : messages.length === 0 ? (
          <p className="text-zinc-500">{emptyText}</p>
        ) : (
          messages.map((message) => {
            const author = message.authorName || message.authorEmail;
            return (
              <article key={message.id} className="flex gap-2.5">
                <div
                  aria-hidden="true"
                  className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-white/[0.08] text-[10px] font-medium text-zinc-300"
                >
                  {getInitials(author)}
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-baseline gap-x-2">
                    <span className="font-medium text-zinc-100">{author}</span>
                    <time dateTime={message.createdAtUtc} className="text-[11px] text-zinc-500">
                      {new Date(message.createdAtUtc).toLocaleString('en-US', { dateStyle: 'medium', timeStyle: 'short' })}
                    </time>
                  </div>
                  <p dir="auto" className="mt-0.5 leading-relaxed break-words whitespace-pre-wrap text-zinc-300">
                    {message.text}
                  </p>
                </div>
              </article>
            );
          })
        )}
      </div>

      <form onSubmit={handleSubmit} className="mt-3 flex items-end gap-2">
        <textarea
          dir="auto"
          rows={2}
          maxLength={2000}
          value={text}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={handleKeyDown}
          aria-label="Message"
          placeholder="Write a message. Do not paste code or passwords."
          className="min-w-0 flex-1 resize-none rounded-lg border border-white/[0.10] bg-[#09090B] px-3 py-2 text-zinc-100 placeholder:text-zinc-500"
        />
        <button
          type="submit"
          disabled={sending || !text.trim()}
          className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          <Send className="h-3.5 w-3.5" />
          {sending ? 'Sending...' : 'Send'}
        </button>
      </form>
      {sendError && (
        <p role="alert" className="mt-2 text-red-400">
          {sendError}
        </p>
      )}
    </div>
  );
}
