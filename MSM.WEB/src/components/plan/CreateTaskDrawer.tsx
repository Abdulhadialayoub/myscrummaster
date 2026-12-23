import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError } from '../../lib/api';
import type { ProjectMemberDto } from '../../lib/types';
import { CustomSelect } from '../reactbits/CustomSelect';
import { SlideOverDrawer } from '../reactbits/SlideOverDrawer';
import { buildMemberSelectOptions } from './planShared';

interface CreateTaskDrawerProps {
  token: string;
  projectId: string;
  open: boolean;
  onClose: () => void;
  /** Shows or clears the message above the board. */
  onFeedback: (message: string | null) => void;
  /** Called with a success message after the plan changed on the server. */
  onSaved: (message: string) => void;
  members: ProjectMemberDto[];
  milestones: string[];
  sections: string[];
}

export function CreateTaskDrawer({
  token,
  projectId,
  open,
  onClose,
  onFeedback,
  onSaved,
  members,
  milestones,
  sections,
}: CreateTaskDrawerProps) {
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [acceptanceCriteria, setAcceptanceCriteria] = useState('');
  const [priority, setPriority] = useState('Medium');
  const [assigneeEmail, setAssigneeEmail] = useState('');
  const [linkedBranch, setLinkedBranch] = useState('');
  const [targetFilesText, setTargetFilesText] = useState('');
  const [milestone, setMilestone] = useState('');
  const [section, setSection] = useState('');

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) setError(null);
  }, [open]);

  async function handleCreate(e: FormEvent) {
    e.preventDefault();
    setError(null);
    onFeedback(null);
    setBusy(true);
    try {
      const files = targetFilesText
        .split(/[,\n]/)
        .map((s) => s.trim())
        .filter(Boolean);

      await api.createPlanItem(token, projectId, {
        title,
        description: description || undefined,
        acceptanceCriteria: acceptanceCriteria || undefined,
        priority,
        assigneeEmail: assigneeEmail || undefined,
        linkedBranch: linkedBranch || undefined,
        targetFiles: files,
        milestone: milestone || undefined,
        section: section || undefined,
      });

      setTitle('');
      setDescription('');
      setAcceptanceCriteria('');
      setAssigneeEmail('');
      setLinkedBranch('');
      setTargetFilesText('');
      onSaved('New task added to the project plan.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to add task.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <SlideOverDrawer
      open={open}
      title="Create New Plan Task"
      subtitle="Add a task card visible to both your team and AI agents."
      onClose={onClose}
    >
      <form onSubmit={handleCreate} className="space-y-4">
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Task Title</label>
          <input
            type="text"
            required
            minLength={2}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            placeholder="e.g. Order cancellation service"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Description</label>
          <textarea
            rows={3}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Technical scope..."
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">
            Acceptance Criteria (Rules for AI Agents)
          </label>
          <textarea
            rows={2}
            value={acceptanceCriteria}
            onChange={(e) => setAcceptanceCriteria(e.target.value)}
            placeholder="e.g. Must be idempotent and include unit tests"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] p-2.5 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div className="grid gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Priority</label>
            <CustomSelect
              size="md"
              surface="base"
              ariaLabel="Priority"
              value={priority}
              onChange={setPriority}
              options={[
                { value: 'Low', label: 'Low' },
                { value: 'Medium', label: 'Medium' },
                { value: 'High', label: 'High' },
                { value: 'Critical', label: 'Critical' },
              ]}
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Assignee</label>
            <CustomSelect
              size="md"
              surface="base"
              ariaLabel="Assignee"
              value={assigneeEmail}
              onChange={setAssigneeEmail}
              options={buildMemberSelectOptions(
                members,
                [{ value: '', label: 'Unassigned' }],
                true
              )}
            />
          </div>
        </div>
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="min-w-0">
            <label htmlFor="plan-milestone" className="mb-1.5 block text-xs font-medium text-zinc-300">
              Milestone
            </label>
            <input
              id="plan-milestone"
              type="text"
              list="plan-milestones"
              maxLength={200}
              value={milestone}
              onChange={(e) => setMilestone(e.target.value)}
              placeholder="e.g. Login"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
            <datalist id="plan-milestones">
              {milestones.map((name) => (
                <option key={name} value={name} />
              ))}
            </datalist>
          </div>
          <div className="min-w-0">
            <label htmlFor="plan-section" className="mb-1.5 block text-xs font-medium text-zinc-300">
              Section
            </label>
            <input
              id="plan-section"
              type="text"
              list="plan-sections"
              maxLength={200}
              value={section}
              onChange={(e) => setSection(e.target.value)}
              placeholder="e.g. Backend"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
            <datalist id="plan-sections">
              {sections.map((name) => (
                <option key={name} value={name} />
              ))}
            </datalist>
          </div>
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Target Branch</label>
          <input
            type="text"
            value={linkedBranch}
            onChange={(e) => setLinkedBranch(e.target.value)}
            placeholder="feature/order-cancel"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        <div>
          <label className="mb-1.5 block text-xs font-medium text-zinc-300">Target Files</label>
          <input
            type="text"
            value={targetFilesText}
            onChange={(e) => setTargetFilesText(e.target.value)}
            placeholder="Services/OrderService.cs, Controllers/OrderController.cs"
            className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
          />
        </div>
        {error && (
          <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
            {error}
          </div>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
        >
          {busy ? 'Adding...' : 'Add Task to Plan'}
        </button>
      </form>
    </SlideOverDrawer>
  );
}
