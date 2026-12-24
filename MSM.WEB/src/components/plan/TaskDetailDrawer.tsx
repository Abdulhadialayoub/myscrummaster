import { useEffect, useState } from 'react';
import { ExternalLink, Trash2 } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import {
  normalizePlanStatus,
  toSafeHttpUrl,
  type NotifyFn,
  type PlanItemDto,
  type ProjectMemberDto,
} from '../../lib/types';
import { MessageThread } from '../messages/MessageThread';
import { CustomSelect } from '../reactbits/CustomSelect';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { buildMemberSelectOptions, PLAN_COLUMNS, type PlanColumn } from './planShared';

interface TaskDetailDrawerProps {
  token: string;
  projectId: string;
  /** The open task; null closes the drawer. */
  item: PlanItemDto | null;
  members: ProjectMemberDto[];
  onClose: () => void;
  onStatusChanged: (itemId: string, status: PlanColumn['statusValue']) => void;
  onRefresh: () => void;
  messagesKey: string;
  onNotify?: NotifyFn;
}

export function TaskDetailDrawer({
  token,
  projectId,
  item,
  members,
  onClose,
  onStatusChanged,
  onRefresh,
  messagesKey,
  onNotify,
}: TaskDetailDrawerProps) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    setConfirmDelete(false);
    setError(null);
  }, [item?.id]);

  async function handleChangeStatus(item: PlanItemDto, statusValue: PlanColumn['statusValue']) {
    setError(null);
    setBusy(true);
    try {
      await api.updatePlanItem(token, projectId, item.id, { status: statusValue });
      onStatusChanged(item.id, statusValue);
      onNotify?.('Task status updated.', 'success');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to update status.');
    } finally {
      setBusy(false);
    }
  }

  async function handleChangeAssignee(item: PlanItemDto, nextEmail: string) {
    setError(null);
    setBusy(true);
    try {
      const updated = await api.updatePlanItem(token, projectId, item.id, { assigneeEmail: nextEmail });
      onNotify?.(
        nextEmail ? `Assigned task to ${updated.assigneeName || nextEmail}.` : 'Task unassigned.',
        'success'
      );
      onRefresh();
    } catch (err) {
      const msg = err instanceof ApiError ? err.message : 'Failed to update assignee.';
      setError(msg);
      onNotify?.(msg, 'error');
    } finally {
      setBusy(false);
    }
  }

  async function handleDelete(item: PlanItemDto) {
    setError(null);
    setBusy(true);
    try {
      await api.deletePlanItem(token, projectId, item.id);
      onClose();
      onNotify?.('Task deleted from plan.', 'info');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to delete task.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={item !== null}
      title={item?.title ?? ''}
      subtitle={
        item
          ? [`Priority: ${item.priority}`, item.milestone, item.section]
              .filter(Boolean)
              .join(' · ')
          : undefined
      }
      onClose={onClose}
    >
      {item && (
        <div className="space-y-5 text-xs">
          <div>
            <div className="mb-2 font-medium text-zinc-300">Change Status</div>
            <div className="grid grid-cols-2 gap-2">
              {PLAN_COLUMNS.map((col) => {
                const active =
                  normalizePlanStatus(item.status) === col.key;
                return (
                  <button
                    key={col.key}
                    type="button"
                    disabled={busy || active}
                    onClick={() => void handleChangeStatus(item, col.statusValue)}
                    className={`inline-flex items-center gap-2 rounded-lg border px-3 py-2 font-medium transition ${
                      active
                        ? 'border-white/25 bg-white/[0.09] text-white'
                        : 'border-white/[0.08] bg-[#09090B] text-zinc-400 hover:border-white/[0.16] hover:text-zinc-200'
                    }`}
                  >
                    <span className={`h-1.5 w-1.5 rounded-full ${col.dotClass}`} />
                    {col.label}
                  </button>
                );
              })}
            </div>
          </div>

          <div>
            <label className="mb-2 block font-medium text-zinc-300">Assignee</label>
            <CustomSelect
              size="sm"
              surface="base"
              ariaLabel="Assignee"
              disabled={busy}
              value={item.assigneeEmail ?? ''}
              onChange={(val) => void handleChangeAssignee(item, val)}
              options={buildMemberSelectOptions(
                members,
                [{ value: '', label: 'Unassigned' }],
                true,
                item.assigneeEmail,
                item.assigneeName
              )}
            />
          </div>

          {item.description && (
            <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div className="font-medium text-zinc-100">Description</div>
              <p className="mt-1.5 leading-relaxed text-zinc-400">{item.description}</p>
            </div>
          )}

          {item.acceptanceCriteria && (
            <div className="rounded-xl border border-white/[0.08] bg-[#09090B] p-4">
              <div className="font-medium text-zinc-100">Acceptance Criteria</div>
              <p className="mt-1.5 leading-relaxed text-zinc-300">{item.acceptanceCriteria}</p>
            </div>
          )}

          <div className="space-y-2 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
            <div>
              <span className="text-zinc-500">Assignee:</span>{' '}
              <span className="text-zinc-200">
                {item.assigneeName || item.assigneeEmail || 'Unassigned'}
              </span>
            </div>
            {item.linkedBranch && (
              <div>
                <span className="text-zinc-500">Branch:</span>{' '}
                <code className="font-mono text-zinc-200">{item.linkedBranch}</code>
              </div>
            )}
            {toSafeHttpUrl(item.linkedPrUrl) && (
              <a
                href={toSafeHttpUrl(item.linkedPrUrl)!}
                target="_blank"
                rel="noreferrer"
                className="inline-flex items-center gap-1.5 text-zinc-200 underline decoration-white/20 hover:text-white"
              >
                <ExternalLink className="h-3.5 w-3.5" />
                Open Azure DevOps PR
              </a>
            )}
          </div>

          {item.targetFiles.length > 0 && (
            <div>
              <div className="mb-2 font-medium text-zinc-300">Target Files</div>
              <div className="flex flex-wrap gap-1.5">
                {item.targetFiles.map((f) => (
                  <code
                    key={f}
                    className="rounded-md border border-white/[0.07] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                  >
                    {f}
                  </code>
                ))}
              </div>
            </div>
          )}

          <div>
            <div className="mb-2 font-medium text-zinc-300">Notes</div>
            <MessageThread
              key={item.id}
              token={token}
              projectId={projectId}
              planItemId={item.id}
              refreshKey={messagesKey}
              emptyText="No notes yet."
              listClassName="max-h-64"
            />
          </div>

          {error && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-red-400">
              {error}
            </div>
          )}

          {confirmDelete ? (
            <div className="rounded-xl border border-red-500/25 bg-red-500/[0.07] p-3">
              <div className="mb-2.5 text-[11px] font-medium text-red-300">
                This task will be permanently deleted from the plan. Confirm?
              </div>
              <div className="flex items-center gap-2">
                <button
                  type="button"
                  disabled={busy}
                  onClick={() => void handleDelete(item)}
                  className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-red-500/35 bg-red-500/20 py-2 text-xs font-medium text-red-200 transition hover:bg-red-500/30 disabled:opacity-50"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                  {busy ? 'Deleting...' : 'Confirm Delete'}
                </button>
                <button
                  type="button"
                  disabled={busy}
                  onClick={() => setConfirmDelete(false)}
                  className="rounded-lg border border-white/[0.10] bg-white/[0.04] px-3.5 py-2 text-xs font-medium text-zinc-300 transition hover:bg-white/[0.08]"
                >
                  Cancel
                </button>
              </div>
            </div>
          ) : (
            <button
              type="button"
              disabled={busy}
              onClick={() => setConfirmDelete(true)}
              className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg border border-red-500/25 bg-red-500/[0.07] py-2 text-xs font-medium text-red-400 transition hover:bg-red-500/15"
            >
              <Trash2 className="h-3.5 w-3.5" />
              Delete Task from Plan
            </button>
          )}
        </div>
      )}
    </SlideOverDrawer>
  );
}
