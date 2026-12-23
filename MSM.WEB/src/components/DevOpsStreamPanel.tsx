import { useEffect, useRef, useState, type FormEvent } from 'react';
import gsap from 'gsap';
import {
  ArrowRight,
  ExternalLink,
  Eye,
  EyeOff,
  GitCommitHorizontal,
  GitPullRequest,
  Link2,
  RefreshCw,
} from 'lucide-react';
import { api, ApiError } from '../lib/api';
import { toSafeHttpUrl, type AzureDevOpsConfigSummaryDto, type ContextItemDto } from '../lib/types';
import { SlideOverDrawer } from './reactbits/SlideOverDrawer';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface DevOpsStreamPanelProps {
  token: string;
  projectId: string | null;
  repositoryName: string;
  events: ContextItemDto[];
  loading?: boolean;
  onRefresh: () => void;
}

export function DevOpsStreamPanel({
  token,
  projectId,
  repositoryName,
  events,
  loading = false,
  onRefresh,
}: DevOpsStreamPanelProps) {
  const listRef = useRef<HTMLDivElement>(null);
  const [config, setConfig] = useState<AzureDevOpsConfigSummaryDto | null>(null);
  const [configDrawerOpen, setConfigDrawerOpen] = useState(false);
  const [selectedEvent, setSelectedEvent] = useState<ContextItemDto | null>(null);

  const [orgUrl, setOrgUrl] = useState('https://dev.azure.com/organization');
  const [azProject, setAzProject] = useState('');
  const [azRepo, setAzRepo] = useState(repositoryName);
  const [pat, setPat] = useState('');
  const [showPat, setShowPat] = useState(false);

  const [busy, setBusy] = useState(false);
  const [syncMessage, setSyncMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!config?.repositoryName) {
      setAzRepo(repositoryName);
    }
  }, [repositoryName, config?.repositoryName]);

  useEffect(() => {
    setOrgUrl('https://dev.azure.com/organization');
    setAzProject('');
    setAzRepo(repositoryName);
    setPat('');
    setShowPat(false);
    setSyncMessage(null);
    setError(null);
    setSelectedEvent(null);
    setConfigDrawerOpen(false);
    setConfig(null);

    if (!projectId) {
      return;
    }

    let cancelled = false;
    api
      .getProjectDetail(token, projectId)
      .then((detail) => {
        if (!cancelled && detail.azureDevOpsConfig) {
          setConfig(detail.azureDevOpsConfig);
          if (detail.azureDevOpsConfig.organizationUrl)
            setOrgUrl(detail.azureDevOpsConfig.organizationUrl);
          if (detail.azureDevOpsConfig.projectName)
            setAzProject(detail.azureDevOpsConfig.projectName);
          if (detail.azureDevOpsConfig.repositoryName)
            setAzRepo(detail.azureDevOpsConfig.repositoryName);
        } else if (!cancelled) {
          setConfig(null);
          setAzRepo(repositoryName);
        }
      })
      .catch((err) => {
        if (!cancelled) {
          setError(
            err instanceof ApiError
              ? err.message
              : 'Failed to load Azure DevOps configuration.'
          );
        }
      });

    return () => {
      cancelled = true;
    };
  }, [token, projectId, repositoryName]);

  useEffect(() => {
    const container = listRef.current;
    if (!container || events.length === 0) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        '[data-gsap="devops-item"]',
        { opacity: 0, y: 8 },
        {
          opacity: 1,
          y: 0,
          duration: 0.3,
          stagger: 0.04,
          ease: 'power2.out',
          clearProps: 'transform',
        }
      );
    }, container);

    return () => ctx.revert();
  }, [events.length]);

  async function handleSaveConfig(e: FormEvent) {
    e.preventDefault();
    if (!projectId) return;
    setError(null);
    setSyncMessage(null);
    setBusy(true);
    try {
      const saved = await api.configureAzureDevOps(token, projectId, {
        organizationUrl: orgUrl,
        projectName: azProject,
        repositoryName: azRepo,
        personalAccessToken: pat || undefined,
      });
      setConfig(saved);
      setPat('');
      setShowPat(false);
      setConfigDrawerOpen(false);
      setSyncMessage('Azure DevOps connection saved.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to save connection.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSyncNow() {
    if (!projectId) return;
    setError(null);
    setSyncMessage(null);
    setBusy(true);
    try {
      const res = await api.syncAzureDevOps(token, projectId);
      setSyncMessage(res.message);
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Synchronization failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="space-y-5">
      {/* Azure DevOps Connection & Sync Bar */}
      <SpotlightCard className="p-4">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
              <span>Azure DevOps Integration</span>
              <span
                className={`inline-flex items-center gap-1.5 rounded-full border px-2 py-0.5 text-[10px] font-medium ${
                  config?.isConfigured
                    ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-400'
                    : 'border-white/[0.08] bg-[#09090B] text-zinc-400'
                }`}
              >
                <span
                  className={`h-1.5 w-1.5 rounded-full ${
                    config?.isConfigured ? 'bg-emerald-400' : 'bg-zinc-600'
                  }`}
                />
                {config?.isConfigured ? 'Connected' : 'Not Configured'}
              </span>
            </div>
            <p className="mt-1 text-xs text-zinc-400">
              {config?.isConfigured
                ? `${config.organizationUrl}/${config.projectName} (${config.repositoryName})`
                : 'Receive real-time events via webhook or enter a read-only PAT to pull commit and PR history.'}
            </p>
          </div>

          {projectId && (
            <div className="flex flex-wrap items-center gap-2">
              <button
                type="button"
                onClick={() => {
                  setError(null);
                  setConfigDrawerOpen(true);
                }}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
              >
                <Link2 className="h-3.5 w-3.5 text-zinc-400" />
                Connect Azure DevOps
              </button>
              <button
                type="button"
                disabled={busy || !config?.isConfigured}
                onClick={() => void handleSyncNow()}
                className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-1.5 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-40"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${busy ? 'animate-spin' : ''}`} />
                Sync Now
              </button>
            </div>
          )}
        </div>
      </SpotlightCard>

      {error && !configDrawerOpen && (
        <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-4 py-2.5 text-xs text-red-400">
          {error}
        </div>
      )}
      {syncMessage && (
        <div className="rounded-lg border border-emerald-500/25 bg-emerald-500/[0.08] px-4 py-2.5 text-xs text-emerald-400">
          {syncMessage}
        </div>
      )}

      <SpotlightCard className="p-5">
        <div className="mb-4 flex items-center justify-between">
          <div>
            <h2 className="text-sm font-medium text-zinc-100">Azure DevOps Live Stream</h2>
            <p className="text-xs text-zinc-500">
              Incoming push and Pull Request events for{' '}
              <code className="font-mono text-zinc-300">{repositoryName}</code>
            </p>
          </div>
          <span className="tabular-nums rounded-md border border-white/[0.08] bg-[#09090B] px-2.5 py-1 text-xs text-zinc-400">
            {events.length} {events.length === 1 ? 'event' : 'events'}
          </span>
        </div>

        {loading && events.length === 0 ? (
          <div className="space-y-2.5" aria-busy="true" aria-label="Loading DevOps events">
            {[0, 1, 2, 3].map((i) => (
              <div
                key={i}
                className="flex animate-pulse items-start gap-3 rounded-lg border border-white/[0.07] bg-[#09090B] p-3.5"
              >
                <div className="h-8 w-8 shrink-0 rounded-lg bg-white/[0.06]" />
                <div className="min-w-0 flex-1 space-y-2">
                  <div className="flex justify-between gap-2">
                    <div className="h-3.5 w-1/2 rounded bg-white/[0.08]" />
                    <div className="h-3 w-24 rounded bg-white/[0.05]" />
                  </div>
                  <div className="h-2.5 w-3/4 rounded bg-white/[0.05]" />
                </div>
              </div>
            ))}
          </div>
        ) : events.length === 0 ? (
          <div className="rounded-lg border border-dashed border-white/[0.08] p-8 text-center text-xs text-zinc-500">
            No Azure DevOps push or PR events recorded yet.
          </div>
        ) : (
          <div ref={listRef} className="space-y-2.5">
            {events.map((ev, idx) => {
              const isPr = ev.sourceType.toLowerCase().includes('pullrequest');
              return (
                <button
                  key={`${ev.occurredAtUtc}:${ev.title}:${idx}`}
                  type="button"
                  data-gsap="devops-item"
                  onClick={() => setSelectedEvent(ev)}
                  className="flex w-full items-start gap-3 rounded-lg border border-white/[0.07] bg-[#09090B] p-3.5 text-left transition hover:border-white/[0.15]"
                >
                  <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#111113] text-zinc-300">
                    {isPr ? (
                      <GitPullRequest className="h-4 w-4" />
                    ) : (
                      <GitCommitHorizontal className="h-4 w-4" />
                    )}
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="text-xs font-medium text-zinc-100">{ev.title}</span>
                      <span className="text-[11px] text-zinc-500">
                        {new Date(ev.occurredAtUtc).toLocaleString('en-US')}
                      </span>
                    </div>
                    <p className="mt-1 text-xs text-zinc-400">{ev.summary}</p>
                    <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-[11px] text-zinc-500">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="rounded border border-white/[0.07] bg-[#111113] px-2 py-0.5 text-zinc-300">
                          {ev.sourceType}
                        </span>
                        {ev.branch && (
                          <span className="rounded border border-white/[0.07] bg-[#111113] px-2 py-0.5 font-mono text-zinc-300">
                            {ev.branch}
                          </span>
                        )}
                        {ev.authorEmail && <span>{ev.authorEmail}</span>}
                      </div>
                      <span className="inline-flex items-center gap-1 text-zinc-300">
                        Details <ArrowRight className="h-3 w-3" />
                      </span>
                    </div>
                  </div>
                </button>
              );
            })}
          </div>
        )}
      </SpotlightCard>

      {/* Drawer: Azure DevOps Config */}
      <SlideOverDrawer
        open={configDrawerOpen}
        title="Azure DevOps Connection"
        subtitle="Connect to pull read-only commit and PR history from your project's Azure Repos."
        onClose={() => setConfigDrawerOpen(false)}
      >
        <form onSubmit={handleSaveConfig} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Organization URL</label>
            <input
              type="url"
              required
              value={orgUrl}
              onChange={(e) => setOrgUrl(e.target.value)}
              placeholder="https://dev.azure.com/company"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Azure DevOps Project</label>
            <input
              type="text"
              required
              value={azProject}
              onChange={(e) => setAzProject(e.target.value)}
              placeholder="MyScrumMaster"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Repository Name</label>
            <input
              type="text"
              required
              value={azRepo}
              onChange={(e) => setAzRepo(e.target.value)}
              placeholder="e.g. ecommerce-api"
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 font-mono text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Azure DevOps PAT (Code: Read) {config?.hasPat ? '· Saved PAT on file (enter to replace)' : ''}
            </label>
            <div className="relative">
              <input
                type={showPat ? 'text' : 'password'}
                required={!config?.hasPat}
                value={pat}
                onChange={(e) => setPat(e.target.value)}
                placeholder="••••••••••••••••"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-9 pl-3 font-mono text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => setShowPat((prev) => !prev)}
                aria-label={showPat ? 'Hide PAT' : 'Show PAT'}
                className="absolute top-1.5 right-2 rounded-md p-1 text-zinc-500 transition hover:text-zinc-200"
              >
                {showPat ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
              </button>
            </div>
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
            {busy ? 'Saving...' : 'Save Connection'}
          </button>
        </form>
      </SlideOverDrawer>

      {/* Drawer: Event Detail */}
      <SlideOverDrawer
        open={selectedEvent !== null}
        title={selectedEvent?.title ?? ''}
        subtitle={selectedEvent ? `${selectedEvent.sourceType} · ${selectedEvent.branch ?? 'main'}` : undefined}
        onClose={() => setSelectedEvent(null)}
      >
        {selectedEvent && (
          <div className="space-y-4 text-xs">
            <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div className="text-zinc-500">Summary</div>
              <p className="mt-1.5 leading-relaxed text-zinc-200">{selectedEvent.summary}</p>
            </div>

            <div className="space-y-1.5 rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
              <div>
                <span className="text-zinc-500">Author:</span>{' '}
                <span className="text-zinc-200">{selectedEvent.authorEmail || 'Unknown'}</span>
              </div>
              {selectedEvent.branch && (
                <div>
                  <span className="text-zinc-500">Branch:</span>{' '}
                  <code className="font-mono text-zinc-200">{selectedEvent.branch}</code>
                </div>
              )}
              <div>
                <span className="text-zinc-500">Date:</span>{' '}
                <span className="text-zinc-300">
                  {new Date(selectedEvent.occurredAtUtc).toLocaleString('en-US')}
                </span>
              </div>
            </div>

            {selectedEvent.relatedFiles.length > 0 && (
              <div>
                <div className="mb-2 font-medium text-zinc-300">Related Files</div>
                <div className="flex flex-wrap gap-1.5">
                  {selectedEvent.relatedFiles.map((f) => (
                    <code
                      key={f}
                      className="rounded border border-white/[0.07] bg-[#09090B] px-2 py-1 font-mono text-[11px] text-zinc-300"
                    >
                      {f}
                    </code>
                  ))}
                </div>
              </div>
            )}

            {toSafeHttpUrl(selectedEvent.externalUrl) && (
              <a
                href={toSafeHttpUrl(selectedEvent.externalUrl)!}
                target="_blank"
                rel="noreferrer"
                className="inline-flex w-full items-center justify-center gap-2 rounded-lg bg-zinc-100 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white"
              >
                <ExternalLink className="h-4 w-4" />
                View Diff / PR in Azure DevOps
              </a>
            )}
          </div>
        )}
      </SlideOverDrawer>
    </div>
  );
}
