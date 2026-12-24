import { copyText } from '../lib/clipboard';
import { useState } from 'react';
import {
  BookOpen,
  Bot,
  Braces,
  Check,
  Copy,
  ExternalLink,
  GitBranch,
  Lock,
  Rocket,
  Server,
  Terminal,
} from 'lucide-react';
import { AGENTS, AgentIcon } from './AgentIcon';
import { SpotlightCard } from './reactbits/SpotlightCard';
import { serverOrigin } from '../lib/serverUrl';

type DocSectionKey = 'quickstart' | 'privacy' | 'mcp' | 'cli' | 'production';

interface DocsContentProps {
  onOpenDownloads?: () => void;
  onOpenHelp?: () => void;
}

const SECTIONS: { key: DocSectionKey; label: string; icon: typeof Rocket }[] = [
  { key: 'quickstart', label: 'Quickstart', icon: Rocket },
  { key: 'privacy', label: 'Architecture & Git Privacy', icon: Lock },
  { key: 'mcp', label: 'MCP Tool Reference', icon: Bot },
  { key: 'cli', label: 'CLI Command Reference', icon: Terminal },
  { key: 'production', label: 'Azure DevOps & Production', icon: Server },
];

export function DocsContent({ onOpenDownloads, onOpenHelp }: DocsContentProps) {
  const [activeSection, setActiveSection] = useState<DocSectionKey>('quickstart');
  const [copiedKey, setCopiedKey] = useState<string | null>(null);

  async function copy(key: string, text: string) {
    try {
      await copyText(text);
      setCopiedKey(key);
      setTimeout(() => setCopiedKey(null), 1800);
    } catch {
      // Clipboard blocked on non-HTTPS or denied permission
    }
  }

  return (
    <div className="grid gap-6 lg:grid-cols-12">
      {/* Left Section Sidebar */}
      <aside className="min-w-0 lg:col-span-3">
        <div className="sticky top-20 rounded-xl border border-white/[0.08] bg-[#111113] p-2.5">
          <div className="px-2.5 py-1.5 text-[10px] font-medium tracking-wider text-zinc-500 uppercase">
            Documentation Sections
          </div>
          <div className="flex flex-wrap gap-1.5 lg:flex-col lg:gap-1">
            {SECTIONS.map((sec) => {
              const Icon = sec.icon;
              const active = activeSection === sec.key;
              return (
                <button
                  key={sec.key}
                  type="button"
                  onClick={() => setActiveSection(sec.key)}
                  className={`flex items-center gap-2 rounded-lg px-2.5 py-2 text-left text-xs font-medium transition lg:w-full lg:gap-2.5 ${
                    active
                      ? 'bg-white/[0.09] text-white'
                      : 'text-zinc-400 hover:bg-white/[0.04] hover:text-zinc-100'
                  }`}
                >
                  <Icon className={`h-3.5 w-3.5 shrink-0 ${active ? 'text-white' : 'text-zinc-500'}`} />
                  <span>{sec.label}</span>
                </button>
              );
            })}
          </div>

          {(onOpenDownloads || onOpenHelp) && (
            <div className="mt-3 hidden space-y-1.5 border-t border-white/[0.06] pt-3 lg:block">
              {onOpenDownloads && (
                <button
                  type="button"
                  onClick={onOpenDownloads}
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-left text-[11px] text-zinc-300 transition hover:border-white/[0.15] hover:text-white"
                >
                  Download &amp; Setup →
                </button>
              )}
              {onOpenHelp && (
                <button
                  type="button"
                  onClick={onOpenHelp}
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-1.5 text-left text-[11px] text-zinc-300 transition hover:border-white/[0.15] hover:text-white"
                >
                  Help &amp; Troubleshooting →
                </button>
              )}
            </div>
          )}
        </div>
      </aside>

      {/* Main Documentation Content */}
      <div className="min-w-0 lg:col-span-9">
        <div key={activeSection} className="msm-fade-up space-y-6">
        {activeSection === 'quickstart' && (
          <div className="space-y-4">
            <SpotlightCard className="p-6">
              <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
                <BookOpen className="h-4 w-4 text-zinc-400" />
                Team Onboarding in 4 Steps
              </div>
              <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">
                Getting set up with MyScrumMaster takes 2 minutes and requires no .NET SDK on
                developer machines.
              </p>

              <div className="mt-5 grid gap-3 sm:grid-cols-2">
                {[
                  {
                    step: '01 · Create Account & Project',
                    desc: 'Sign up in the Dashboard. Create a workspace for your existing repo under Projects & Team or join with an MSM-XXXX-XXXX invite code.',
                  },
                  {
                    step: '02 · Install CLI & Tray',
                    desc: 'Run the one-line PowerShell installer. msm.exe and msm-tray.exe are installed to %LOCALAPPDATA%\\MSM\\bin and added to PATH automatically.',
                  },
                  {
                    step: '03 · Run msm setup',
                    desc: 'In your project folder. It signs you in with the browser, creates the project if it is new, and connects your AI tools. The repository can be only on your computer.',
                  },
                  {
                    step: '04 · Import Your Plan',
                    desc: 'Run the import_plan prompt in your AI tool, or use Import Markdown on the Project Plan page. Copy AI Prompt there turns any notes into milestones and tasks.',
                  },
                ].map((item) => (
                  <div
                    key={item.step}
                    className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4"
                  >
                    <div className="font-mono text-xs font-medium text-zinc-200">{item.step}</div>
                    <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">{item.desc}</p>
                  </div>
                ))}
              </div>
            </SpotlightCard>

            <SpotlightCard className="p-6">
              <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
                <Bot className="h-4 w-4 text-zinc-400" />
                Supported AI Agents
              </div>
              <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">
                Connect the agent you use with one command, or all of them with{' '}
                <code className="font-mono text-zinc-300">msm setup --ide all</code>.
              </p>
              <ul className="mt-5 grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
                {AGENTS.map((agent) => (
                  <li
                    key={agent.key}
                    className="flex min-w-0 items-center gap-3 rounded-xl border border-white/[0.10] bg-[#09090B] p-3.5"
                  >
                    <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg border border-white/[0.10] bg-white/[0.04] text-zinc-100">
                      <AgentIcon path={agent.path} className="h-5 w-5" />
                    </div>
                    <div className="min-w-0">
                      <div className="text-xs font-medium text-zinc-100">{agent.label}</div>
                      <code className="mt-0.5 block font-mono text-[11px] break-words text-zinc-400">
                        msm setup --ide {agent.key}
                      </code>
                    </div>
                  </li>
                ))}
              </ul>
            </SpotlightCard>

            <SpotlightCard className="p-5">
              <div className="mb-2 flex items-center justify-between text-xs text-zinc-400">
                <span>Quickstart Flow (PowerShell)</span>
                <button
                  type="button"
                  onClick={() =>
                    void copy(
                      'qs',
                      `irm ${serverOrigin}/install.ps1 | iex\nmsm setup --ide all --repo . --server ${serverOrigin}`
                    )
                  }
                  className="inline-flex items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.04] px-2.5 py-1 text-zinc-300 hover:bg-white/[0.08] hover:text-white"
                >
                  {copiedKey === 'qs' ? (
                    <Check className="h-3.5 w-3.5 text-emerald-400" />
                  ) : (
                    <Copy className="h-3.5 w-3.5" />
                  )}
                  Copy
                </button>
              </div>
              <pre className="overflow-x-auto rounded-lg border border-white/[0.07] bg-[#09090B] p-4 font-mono text-xs leading-relaxed text-zinc-200">{`irm ${serverOrigin}/install.ps1 | iex
msm setup --ide all --repo . --server ${serverOrigin}`}</pre>
            </SpotlightCard>

            <SpotlightCard className="p-6">
              <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
                <Braces className="h-4 w-4 text-zinc-400" />
                Build on the API
              </div>
              <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">
                Connect your own tools to your projects, plans and team activity. Sign in to the API
                with a personal access token from the Tokens (PAT) tab.
              </p>
              <a
                href={`${serverOrigin}/swagger`}
                target="_blank"
                rel="noreferrer"
                className="mt-4 inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                Open API Reference
                <ExternalLink className="h-3.5 w-3.5" />
              </a>
            </SpotlightCard>
          </div>
        )}

        {activeSection === 'privacy' && (
          <div className="space-y-4">
            <SpotlightCard className="p-6">
              <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
                <Lock className="h-4 w-4 text-zinc-400" />
                100% Read-Only Git Guarantee
              </div>
              <p className="mt-2 text-xs leading-relaxed text-zinc-400">
                MSM never runs write commands against your local Git repository (no{' '}
                <code className="font-mono text-zinc-300">commit</code>,{' '}
                <code className="font-mono text-zinc-300">push</code>,{' '}
                <code className="font-mono text-zinc-300">checkout</code>, or file mutations).
                It only reads <code className="font-mono text-zinc-300">.git/HEAD</code> and{' '}
                <code className="font-mono text-zinc-300">git status --porcelain=v2</code>,
                automatically respecting <code className="font-mono text-zinc-300">.gitignore</code>{' '}
                rules.
              </p>

              <div className="mt-5 overflow-x-auto rounded-xl border border-white/[0.08]">
                <table className="w-full min-w-[540px] text-left text-xs">
                  <thead className="bg-[#09090B] text-zinc-500">
                    <tr>
                      <th className="px-4 py-2.5 font-medium">Data Type</th>
                      <th className="px-4 py-2.5 font-medium">Sent to Server?</th>
                      <th className="px-4 py-2.5 font-medium">Details</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-white/[0.06] bg-[#111113]">
                    <tr>
                      <td className="px-4 py-3 font-medium text-zinc-200">Relative File Path &amp; Branch</td>
                      <td className="px-4 py-3 text-emerald-400">Yes (Metadata)</td>
                      <td className="px-4 py-3 text-zinc-400">e.g. Services/AuthService.cs, feature/auth</td>
                    </tr>
                    <tr>
                      <td className="px-4 py-3 font-medium text-zinc-200">Line Counts &amp; Symbol Names</td>
                      <td className="px-4 py-3 text-emerald-400">Yes (Names Only)</td>
                      <td className="px-4 py-3 text-zinc-400">git diff --numstat (+24 / -6) and hunk header (LoginAsync)</td>
                    </tr>
                    <tr>
                      <td className="px-4 py-3 font-medium text-zinc-200">Source Code Body / Diff Content</td>
                      <td className="px-4 py-3 text-zinc-300">No (0 Lines)</td>
                      <td className="px-4 py-3 text-zinc-400">No source code, secrets, or environment variables are ever transmitted</td>
                    </tr>
                    <tr>
                      <td className="px-4 py-3 font-medium text-zinc-200">Stale Session Protection</td>
                      <td className="px-4 py-3 text-zinc-300">Automatic TTL</td>
                      <td className="px-4 py-3 text-zinc-400">15m Active · 4h Idle · 4h+ Stale (triggers no conflict warnings)</td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </SpotlightCard>
          </div>
        )}

        {activeSection === 'mcp' && (
          <SpotlightCard className="p-6">
            <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
              <Bot className="h-4 w-4 text-zinc-400" />
              8 Core MCP Tools (JSON-RPC 2.0 `stdio`)
            </div>
            <p className="mt-1.5 text-xs text-zinc-400">
              These agents automatically discover the following 11 tools via{' '}
              <code className="font-mono text-zinc-200">msm mcp-serve</code>:
            </p>
            <ul className="mt-3 flex flex-wrap gap-2">
              {AGENTS.map((agent) => (
                <li
                  key={agent.key}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-[#09090B] px-2.5 py-1.5 text-xs font-medium text-zinc-200"
                >
                  <AgentIcon path={agent.path} className="h-3.5 w-3.5" />
                  {agent.label}
                </li>
              ))}
            </ul>

            <div className="mt-5 grid gap-3 sm:grid-cols-2">
              {[
                {
                  name: 'msm_start_task',
                  when: 'First, before editing any code',
                  params: 'item_id or task_description, planned_files[], confirm',
                  desc: 'Checks for conflicts, announces the work, and moves the plan card to InProgress in one step. Stops and asks when a teammate is on the same files.',
                },
                {
                  name: 'msm_check_overlap',
                  when: 'Exploring an idea without starting it',
                  params: 'task_description, planned_files[], branch',
                  desc: 'Runs 3-layer overlap analysis (direct file match, similar task wording, and branch/history) and returns Clear / Related / InProgress / DirectConflict.',
                },
                {
                  name: 'msm_claim_task',
                  when: 'Announcing work without a conflict check',
                  params: 'summary, planned_files[], branch',
                  desc: 'Broadcasts your intent and target files to the team before the first line is written, pushing instant updates over SignalR.',
                },
                {
                  name: 'msm_get_team_activity',
                  when: 'Checking who is working on what right now',
                  params: 'branch (optional)',
                  desc: 'Lists every teammate’s touched files along with live Active / Idle / Stale status.',
                },
                {
                  name: 'msm_get_context',
                  when: 'Understanding recent architecture changes & PRs',
                  params: 'query, max_items',
                  desc: 'Returns token-efficient summaries of relevant pushes, Pull Requests, and active team context without scanning the whole repo.',
                },
                {
                  name: 'msm_get_plan',
                  when: 'Picking a task from the sprint / backlog',
                  params: 'item_id, status, milestone, section (all optional)',
                  desc: 'Reads shared Project Plan (Kanban) cards, acceptance criteria, and target files from the Dashboard.',
                },
                {
                  name: 'msm_sync_plan',
                  when: 'Sharing an approved plan.md with the team',
                  params: 'path (optional, default plan.md)',
                  desc: 'Sends only headings and checklist lines. Repeating it updates tasks and never duplicates or deletes them.',
                },
                {
                  name: 'msm_update_plan_item',
                  when: 'Starting, reviewing, completing, or editing a task',
                  params: 'item_id, status, title, description, assignee_email, linked_branch, linked_pr_url',
                  desc: 'Moves a plan card to InProgress / InReview / Done or edits it, and updates the board in real time. Only the fields you pass change.',
                },
                {
                  name: 'msm_add_plan_item',
                  when: 'Adding one task to the plan',
                  params: 'title, description, priority, milestone, section, assignee_email, target_files[]',
                  desc: 'Adds a single card to the shared plan. For a whole plan, use msm_sync_plan.',
                },
                {
                  name: 'msm_list_projects',
                  when: 'Checking which projects you belong to',
                  params: 'none',
                  desc: 'Lists your projects with your role, and marks the one linked to the open repository.',
                },
                {
                  name: 'msm_create_project',
                  when: 'Starting a project for a new repository',
                  params: 'name, description (optional)',
                  desc: 'Creates the project with you as its owner and returns the invite code for your teammates.',
                },
              ].map((tool) => (
                <div
                  key={tool.name}
                  className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4 text-xs"
                >
                  <code className="font-mono text-sm font-medium text-zinc-100">{tool.name}</code>
                  <div className="mt-1 text-[11px] text-zinc-500">When: {tool.when}</div>
                  <div className="mt-2 rounded border border-white/[0.06] bg-[#111113] px-2 py-1 font-mono text-[10px] text-zinc-400">
                    {tool.params}
                  </div>
                  <p className="mt-2 leading-relaxed text-zinc-400">{tool.desc}</p>
                </div>
              ))}
            </div>
          </SpotlightCard>
        )}

        {activeSection === 'cli' && (
          <SpotlightCard className="p-6">
            <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
              <Terminal className="h-4 w-4 text-zinc-400" />
              `msm` CLI Command Reference
            </div>
            <div className="mt-4 space-y-2.5 text-xs">
              {[
                {
                  cmd: 'msm login [--server https://...] [--token msm_pat_...]',
                  desc: 'Signs in with your browser, or with a token you pass, and saves it to ~/.msm/config.json.',
                },
                {
                  cmd: 'msm whoami',
                  desc: 'Validates the configured server URL and displays the authenticated developer profile.',
                },
                {
                  cmd: 'msm status --repo .',
                  desc: 'Displays the detected Git repository name, active branch, and staged/unstaged changes locally.',
                },
                {
                  cmd: 'msm setup --ide antigravity|cursor|claude|codex|opencode|all --repo .',
                  desc: 'Signs you in if needed, creates the project if it is new, and writes the MCP config and agent rules for the selected IDE(s).',
                },
                {
                  cmd: 'msm watch --repo .',
                  desc: 'Starts the read-only file watcher and 3-second debounced heartbeat loop.',
                },
                {
                  cmd: 'msm mcp-serve --repo . [--no-watch]',
                  desc: 'Runs the JSON-RPC 2.0 MCP stdio server launched by IDEs (use --no-watch to disable background watching).',
                },
              ].map((item) => (
                <div
                  key={item.cmd}
                  className="rounded-lg border border-white/[0.07] bg-[#09090B] p-3.5"
                >
                  <code className="block font-mono text-xs text-zinc-100">{item.cmd}</code>
                  <p className="mt-1 text-zinc-400">{item.desc}</p>
                </div>
              ))}
            </div>
          </SpotlightCard>
        )}

        {activeSection === 'production' && (
          <SpotlightCard className="p-6">
            <div className="flex items-center gap-2 text-sm font-semibold text-zinc-100">
              <GitBranch className="h-4 w-4 text-zinc-400" />
              Azure DevOps &amp; Production Deployment
            </div>
            <div className="mt-4 space-y-4 text-xs leading-relaxed text-zinc-400">
              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
                <div className="font-medium text-zinc-100">1. Azure DevOps Service Hook (Real-Time Stream)</div>
                <p className="mt-1">
                  In Azure DevOps → <span className="text-zinc-300">Project Settings &gt; Service hooks</span>, send{' '}
                  <code className="font-mono text-zinc-300">Code pushed</code> and{' '}
                  <code className="font-mono text-zinc-300">Pull request created/updated</code> events to{' '}
                  <code className="font-mono text-zinc-200">{serverOrigin}/api/webhooks/azure-devops</code>.
                  Include the <code className="font-mono text-zinc-200">X-MSM-Webhook-Secret</code> header.
                </p>
              </div>

              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
                <div className="font-medium text-zinc-100">2. Docker Compose Production Stack</div>
                <pre className="mt-2 overflow-x-auto font-mono text-[11px] text-zinc-300">{`# Built-in PostgreSQL + Redis + Web + API:
docker compose -f docker-compose.prod.yml up -d --build

# External Managed PostgreSQL (e.g. RDS, Neon, Supabase):
docker compose -f docker-compose.external-db.yml up -d --build`}</pre>
              </div>

              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
                <div className="font-medium text-zinc-100">3. Health Endpoints (Liveness &amp; Readiness)</div>
                <ul className="mt-1.5 space-y-1 font-mono text-[11px] text-zinc-300">
                  <li>GET /health → Liveness check (InMemory / PostgreSQL mode)</li>
                  <li>GET /health/ready → Live PostgreSQL connectivity check (returns 503 if unavailable)</li>
                </ul>
              </div>
            </div>
          </SpotlightCard>
        )}
        </div>
      </div>
    </div>
  );
}
