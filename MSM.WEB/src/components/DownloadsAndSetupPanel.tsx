import { useEffect, useState } from 'react';
import { AppWindow, Check, Copy, Cpu, Download, Terminal } from 'lucide-react';
import { copyText as writeToClipboard } from '../lib/clipboard';
import { api } from '../lib/api';
import type { DownloadInfoDto } from '../lib/types';
import { AGENTS, AgentIcon } from './AgentIcon';
import { SpotlightCard } from './reactbits/SpotlightCard';
import { serverOrigin } from '../lib/serverUrl';

type IdeKey = 'antigravity' | 'cursor' | 'claude' | 'codex' | 'opencode' | 'all';
type OutputTab = 'quick' | 'steps' | 'config';

function formatBytesToMb(bytes: number): string {
  if (!bytes) return '—';
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function DownloadsAndSetupPanel() {
  const [downloadInfo, setDownloadInfo] = useState<DownloadInfoDto | null>(null);
  const [copiedField, setCopiedField] = useState<string | null>(null);

  const [selectedIde, setSelectedIde] = useState<IdeKey>('antigravity');
  const [outputTab, setOutputTab] = useState<OutputTab>('quick');
  const [repoPath, setRepoPath] = useState('C:/path/to/repo');
  const [msmExePath, setMsmExePath] = useState('msm');

  const [copyError, setCopyError] = useState<string | null>(null);

  useEffect(() => {
    api
      .getDownloadsInfo()
      .then(setDownloadInfo)
      .catch(() => undefined);
  }, []);

  async function copyText(key: string, value: string) {
    setCopyError(null);
    try {
      await writeToClipboard(value);
      setCopiedField(key);
      setTimeout(() => setCopiedField(null), 1800);
    } catch {
      setCopyError('Failed to copy to clipboard. Please check browser clipboard permissions.');
    }
  }

  const normalizedExe = msmExePath.trim() || 'msm';
  const normalizedRepo = repoPath.trim() || '.';

  const installCmd = `irm ${serverOrigin}/install.ps1 | iex`;

  const ideConfigs: Record<
    IdeKey,
    {
      label: string;
      configPath: string;
      rulesPath: string;
      setupCmd: string;
      extraNote: string;
      snippet: string;
    }
  > = {
    antigravity: {
      label: 'Antigravity',
      configPath: '.agents/mcp_config.json',
      rulesPath: '.agents/rules/msm.md & AGENTS.md',
      setupCmd: `${normalizedExe} setup --ide antigravity --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'Restart the Antigravity window after setup.',
      snippet: JSON.stringify(
        {
          mcpServers: {
            'msm': {
              command: normalizedExe,
              args: ['mcp-serve', '--repo', normalizedRepo],
            },
          },
        },
        null,
        2
      ),
    },
    cursor: {
      label: 'Cursor',
      configPath: '.cursor/mcp.json',
      rulesPath: '.cursor/rules/msm.mdc',
      setupCmd: `${normalizedExe} setup --ide cursor --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'msm will appear green and active under Cursor Settings → MCP.',
      snippet: JSON.stringify(
        {
          mcpServers: {
            'msm': {
              command: normalizedExe,
              args: ['mcp-serve', '--repo', normalizedRepo],
            },
          },
        },
        null,
        2
      ),
    },
    claude: {
      label: 'Claude',
      configPath: '.mcp.json',
      rulesPath: 'CLAUDE.md',
      setupCmd: `${normalizedExe} setup --ide claude --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'Claude Code asks you to approve the msm server the first time it starts in the project.',
      snippet: JSON.stringify(
        {
          mcpServers: {
            'msm': {
              command: normalizedExe,
              args: ['mcp-serve', '--repo', normalizedRepo],
            },
          },
        },
        null,
        2
      ),
    },
    codex: {
      label: 'Codex',
      configPath: '.codex/config.toml',
      rulesPath: 'AGENTS.md',
      setupCmd: `${normalizedExe} setup --ide codex --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'Codex loads project settings only in projects you marked as trusted.',
      snippet: `# .codex/config.toml
[mcp_servers.msm]
command = ${JSON.stringify(normalizedExe)}
args = ["mcp-serve", "--repo", ${JSON.stringify(normalizedRepo)}]`,
    },
    opencode: {
      label: 'OpenCode',
      configPath: 'opencode.json',
      rulesPath: 'AGENTS.md',
      setupCmd: `${normalizedExe} setup --ide opencode --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'Uses the OpenCode 2.x format (mcp.servers).',
      snippet: JSON.stringify(
        {
          mcp: {
            servers: {
              msm: {
                type: 'local',
                command: [normalizedExe, 'mcp-serve', '--repo', normalizedRepo],
              },
            },
          },
        },
        null,
        2
      ),
    },
    all: {
      label: 'All',
      configPath: 'Antigravity · Cursor · Claude · Codex · OpenCode',
      rulesPath: '.agents/rules + .cursor/rules + AGENTS.md + CLAUDE.md',
      setupCmd: `${normalizedExe} setup --ide all --repo "${normalizedRepo}" --server ${serverOrigin}`,
      extraNote: 'Shows every change and asks before writing. The snippet shown here fits Antigravity, Cursor, and Claude.',
      snippet: JSON.stringify(
        {
          mcpServers: {
            'msm': {
              command: normalizedExe,
              args: ['mcp-serve', '--repo', normalizedRepo],
            },
          },
        },
        null,
        2
      ),
    },
  };

  const activeIde = ideConfigs[selectedIde];

  const allInOneScript = [
    `# MyScrumMaster — ${activeIde.label} Setup (PowerShell)`,
    `# 1. Download msm.exe + msm-tray.exe and add to PATH:`,
    installCmd,
    '',
    `# 2. Sign in with your browser, connect the project and set up ${activeIde.label}:`,
    activeIde.setupCmd,
  ].join('\n');

  const steps = [
    {
      num: '01',
      title: 'Install CLI & Tray',
      desc: 'Downloads msm.exe and msm-tray.exe to %LOCALAPPDATA%\\MSM\\bin and adds it to PATH.',
      cmd: installCmd,
      key: 'step1',
    },
    {
      num: '02',
      title: `Connect Your Project to ${activeIde.label}`,
      desc: `Opens your browser to sign in, creates the project if it is new, and writes ${activeIde.configPath} and ${activeIde.rulesPath}. Shows every change and asks first.`,
      cmd: activeIde.setupCmd,
      key: 'step2',
    },
  ];

  const primaryCopyPayload =
    outputTab === 'quick'
      ? allInOneScript
      : outputTab === 'config'
        ? activeIde.snippet
        : `${installCmd}\n${activeIde.setupCmd}`;

  const primaryCopyLabel =
    outputTab === 'quick'
      ? 'Copy Full Setup'
      : outputTab === 'config'
        ? 'Copy Config'
        : 'Copy 2 Steps';

  return (
    <div className="space-y-6">
      {/* 2-Column Direct Downloads */}
      <div className="grid gap-4 lg:grid-cols-2">
        <SpotlightCard className="flex flex-col justify-between p-5">
          <div>
            <div className="flex items-start justify-between gap-3">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                  <AppWindow className="h-4 w-4" />
                </div>
                <div>
                  <h2 className="text-sm font-semibold text-zinc-100">Windows System Tray (`msm-tray.exe`)</h2>
                  <p className="text-xs text-zinc-500">The app to open: live status and conflict alerts</p>
                </div>
              </div>
              <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-400">
                {downloadInfo?.trayAvailable ? formatBytesToMb(downloadInfo.traySizeBytes) : 'win-x64'}
              </span>
            </div>

            <ul className="mt-3 space-y-1.5 text-xs text-zinc-400">
              <li className="flex items-center gap-2">
                <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
                Sign in with your browser, watch several repositories, and connect AI tools without commands.
              </li>
              <li className="flex items-center gap-2">
                <span className="h-1.5 w-1.5 rounded-full bg-red-400" />
                Notifies you live when someone edits the same file as you.
              </li>
              <li className="flex items-center gap-2">
                <span className="h-1.5 w-1.5 rounded-full bg-zinc-500" />
                Tells you what your team did, at once or every 10 minutes. Click the icon to see your open tasks and current conflicts.
              </li>
            </ul>
            <p className="mt-3 text-xs leading-relaxed text-zinc-400">
              Server address to enter when it asks:{' '}
              <code className="font-mono break-all text-zinc-200 select-all">{serverOrigin}</code>. The one-line
              installer fills it in for you.
            </p>
          </div>

          <div className="mt-5">
            <a
              href={`${serverOrigin}/downloads/msm-tray-win-x64.exe`}
              download="msm-tray.exe"
              className="inline-flex w-full items-center justify-center gap-2 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <Download className="h-3.5 w-3.5" />
              Download msm-tray.exe
            </a>
          </div>
        </SpotlightCard>

        <SpotlightCard className="flex flex-col justify-between p-5">
          <div>
            <div className="flex items-start justify-between gap-3">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
                  <Terminal className="h-4 w-4" />
                </div>
                <div>
                  <h2 className="text-sm font-semibold text-zinc-100">MSM CLI (`msm.exe`)</h2>
                  <p className="text-xs text-zinc-500">For the terminal and your AI tools, no window</p>
                </div>
              </div>
              <span className="rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 font-mono text-[11px] text-zinc-400">
                {downloadInfo?.cliAvailable ? formatBytesToMb(downloadInfo.cliSizeBytes) : 'win-x64'}
              </span>
            </div>

            <p className="mt-3 text-xs leading-relaxed text-zinc-400">
              Runs standalone even on machines without the .NET SDK installed. Sends only local{' '}
              <code className="font-mono text-zinc-300">.git/HEAD</code> and{' '}
              <code className="font-mono text-zinc-300">git diff --numstat</code> metadata to the
              server and gives the MSM tools (MCP) to your AI agent.
            </p>
          </div>

          <div className="mt-5">
            <a
              href={`${serverOrigin}/downloads/msm-win-x64.exe`}
              download="msm.exe"
              className="inline-flex w-full items-center justify-center gap-2 rounded-lg border border-white/[0.10] bg-white/[0.03] px-4 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
            >
              <Download className="h-3.5 w-3.5" />
              Download msm.exe
            </a>
          </div>
        </SpotlightCard>
      </div>

      {/* Compact 2-Column IDE Setup Center */}
      <SpotlightCard className="p-5">
        <div className="mb-5 flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.06] pb-4">
          <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
            <Cpu className="h-4 w-4 text-zinc-400" />
            IDE &amp; AI Agent Setup Center (MCP)
          </div>

          <div className="flex flex-wrap rounded-lg border border-white/[0.08] bg-[#09090B] p-1">
            {(Object.keys(ideConfigs) as IdeKey[]).map((key) => {
              const agent = AGENTS.find((a) => a.key === key);
              return (
                <button
                  key={key}
                  type="button"
                  onClick={() => setSelectedIde(key)}
                  className={`inline-flex items-center gap-1.5 rounded-md px-3 py-1 text-xs font-medium transition ${
                    selectedIde === key
                      ? 'bg-white/[0.10] text-white'
                      : 'text-zinc-400 hover:text-zinc-200'
                  }`}
                >
                  {agent && <AgentIcon path={agent.path} className="h-3.5 w-3.5" />}
                  {ideConfigs[key].label}
                </button>
              );
            })}
          </div>
        </div>

        <div className="grid gap-5 lg:grid-cols-12">
          {/* Left Column: Inputs, Auth-Aware PAT Section & Paths */}
          <div className="min-w-0 space-y-3 lg:col-span-5">
            <div className="grid gap-3 sm:grid-cols-2">
              <div>
                <label className="mb-1 block text-xs text-zinc-400">Project Repo Path</label>
                <input
                  type="text"
                  value={repoPath}
                  onChange={(e) => setRepoPath(e.target.value)}
                  placeholder="C:/path/to/repo"
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-xs text-zinc-200 focus:border-zinc-500 focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs text-zinc-400">msm Command</label>
                <input
                  type="text"
                  value={msmExePath}
                  onChange={(e) => setMsmExePath(e.target.value)}
                  placeholder="msm"
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-xs text-zinc-200 focus:border-zinc-500 focus:outline-none"
                />
              </div>
            </div>

            <p className="text-[11px] leading-relaxed text-zinc-500">
              The repository can be only on your computer; it does not need GitHub or another host. MSM uses its folder
              name.
            </p>
            {copyError && (
              <p role="alert" className="text-[11px] text-red-400">
                {copyError}
              </p>
            )}

            <div className="space-y-2 rounded-lg border border-white/[0.07] bg-[#09090B] p-3 text-xs">
              <div>
                <span className="text-zinc-500">MCP Config File:</span>
                <div className="mt-0.5 font-mono text-[11px] text-zinc-200">{activeIde.configPath}</div>
              </div>
              <div>
                <span className="text-zinc-500">Auto-Generated Rule File:</span>
                <div className="mt-0.5 font-mono text-[11px] text-zinc-200">{activeIde.rulesPath}</div>
              </div>
              <div className="border-t border-white/[0.06] pt-2 text-[11px] text-zinc-500">
                {activeIde.extraNote}
              </div>
            </div>
          </div>

          {/* Right Column: Unified Output Panel with Mode Switcher */}
          <div className="flex min-w-0 flex-col rounded-xl border border-white/[0.08] bg-[#09090B] p-4 lg:col-span-7">
            <div className="mb-3 flex flex-wrap items-center justify-between gap-2 border-b border-white/[0.06] pb-3">
              <div className="flex flex-wrap rounded-lg border border-white/[0.08] bg-[#111113] p-0.5">
                {(
                  [
                    { key: 'quick', label: 'One-Shot (PS1)' },
                    { key: 'steps', label: 'Guided 2 Steps' },
                    { key: 'config', label: 'MCP JSON / TOML' },
                  ] as const
                ).map((t) => (
                  <button
                    key={t.key}
                    type="button"
                    onClick={() => setOutputTab(t.key)}
                    className={`rounded-md px-2.5 py-1 text-[11px] font-medium transition ${
                      outputTab === t.key
                        ? 'bg-white/[0.10] text-white'
                        : 'text-zinc-400 hover:text-zinc-200'
                    }`}
                  >
                    {t.label}
                  </button>
                ))}
              </div>

              <button
                type="button"
                onClick={() => void copyText('primary-copy', primaryCopyPayload)}
                className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                {copiedField === 'primary-copy' ? (
                  <Check className="h-3.5 w-3.5 text-emerald-600" />
                ) : (
                  <Copy className="h-3.5 w-3.5" />
                )}
                {copiedField === 'primary-copy' ? 'Copied' : primaryCopyLabel}
              </button>
            </div>

            {outputTab === 'quick' && (
              <pre className="flex-1 overflow-x-auto font-mono text-xs leading-relaxed text-zinc-200">
                {allInOneScript}
              </pre>
            )}

            {outputTab === 'steps' && (
              <div className="space-y-2.5">
                {steps.map((s) => (
                  <div
                    key={s.key}
                    className="rounded-lg border border-white/[0.07] bg-[#111113] p-3 text-xs"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <span className="mr-1.5 font-mono text-[10px] text-zinc-500">{s.num}</span>
                        <span className="font-medium text-zinc-100">{s.title}</span>
                        <p className="mt-0.5 text-[11px] text-zinc-400">{s.desc}</p>
                      </div>
                      <button
                        type="button"
                        onClick={() => void copyText(s.key, s.cmd)}
                        className="inline-flex shrink-0 items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.04] px-2 py-1 text-[11px] text-zinc-300 hover:bg-white/[0.08] hover:text-white"
                      >
                        {copiedField === s.key ? (
                          <Check className="h-3 w-3 text-emerald-400" />
                        ) : (
                          <Copy className="h-3 w-3" />
                        )}
                        {copiedField === s.key ? 'Copied' : 'Copy'}
                      </button>
                    </div>
                    <code className="mt-2 block overflow-x-auto rounded border border-white/[0.06] bg-[#09090B] px-2.5 py-1.5 font-mono text-[11px] text-zinc-200">
                      {s.cmd}
                    </code>
                  </div>
                ))}
              </div>
            )}

            {outputTab === 'config' && (
              <pre className="flex-1 overflow-x-auto font-mono text-xs leading-relaxed text-zinc-200">
                {activeIde.snippet}
              </pre>
            )}
          </div>
        </div>
      </SpotlightCard>
    </div>
  );
}
