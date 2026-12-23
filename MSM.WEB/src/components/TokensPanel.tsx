import { useEffect, useRef, useState, type FormEvent } from 'react';
import gsap from 'gsap';
import {
  ArrowRight,
  Check,
  Clock,
  Copy,
  KeyRound,
  Plus,
  ShieldCheck,
  Trash2,
  X,
} from 'lucide-react';
import { copyText as writeToClipboard } from '../lib/clipboard';
import { api, ApiError } from '../lib/api';
import type { CreatedPatResponseDto, PatSummaryDto } from '../lib/types';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface TokensPanelProps {
  token: string;
  tokens: PatSummaryDto[];
  loadingList?: boolean;
  onRefresh: () => void;
  onOpenDownloads?: () => void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

const EXPIRY_PRESETS = [
  { days: 30, label: '30 days' },
  { days: 90, label: '90 days' },
  { days: 180, label: '180 days' },
  { days: 365, label: '365 days' },
];

function getExpiryBadge(expiresAtUtc: string): { label: string; className: string } {
  const diffDays = Math.ceil((new Date(expiresAtUtc).getTime() - Date.now()) / (1000 * 60 * 60 * 24));
  if (diffDays <= 0) {
    return {
      label: 'Expired',
      className: 'border-red-500/25 bg-red-500/[0.08] text-red-400',
    };
  }
  if (diffDays <= 7) {
    return {
      label: `${diffDays} ${diffDays === 1 ? 'day' : 'days'} left`,
      className: 'border-amber-500/25 bg-amber-500/[0.08] text-amber-400',
    };
  }
  return {
    label: `${diffDays} ${diffDays === 1 ? 'day' : 'days'} left`,
    className: 'border-white/[0.08] bg-[#09090B] text-zinc-400',
  };
}

export function TokensPanel({
  token,
  tokens,
  loadingList = false,
  onRefresh,
  onOpenDownloads,
  onNotify,
}: TokensPanelProps) {
  const [name, setName] = useState('Work Laptop CLI');
  const [expiryDays, setExpiryDays] = useState(90);
  const [createdToken, setCreatedToken] = useState<CreatedPatResponseDto | null>(null);
  const [copiedField, setCopiedField] = useState<string | null>(null);
  const [confirmRevokeId, setConfirmRevokeId] = useState<string | null>(null);
  const [revokingId, setRevokingId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const createdBannerRef = useRef<HTMLDivElement>(null);

  const activeTokens = tokens.filter((t) => !t.isRevoked);

  useEffect(() => {
    const el = createdBannerRef.current;
    if (!el || !createdToken) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        el,
        { opacity: 0, y: 10, scale: 0.99 },
        { opacity: 1, y: 0, scale: 1, duration: 0.35, ease: 'power2.out', clearProps: 'transform' }
      );
    }, createdBannerRef);

    return () => ctx.revert();
  }, [createdToken]);

  async function handleCreate(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const created = await api.createToken(token, name, expiryDays);
      setCreatedToken(created);
      onNotify?.('New personal access token (PAT) created.', 'success');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to create token.');
    } finally {
      setLoading(false);
    }
  }

  async function handleRevoke(id: string) {
    setError(null);
    setRevokingId(id);
    try {
      await api.revokeToken(token, id);
      setConfirmRevokeId(null);
      onNotify?.('Token permanently revoked.', 'info');
      onRefresh();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to revoke token.');
    } finally {
      setRevokingId(null);
    }
  }

  async function copyText(key: string, value: string) {
    try {
      await writeToClipboard(value);
      setCopiedField(key);
      onNotify?.('Copied to clipboard.', 'success');
      setTimeout(() => setCopiedField(null), 2000);
    } catch {
      onNotify?.('Clipboard copy was blocked by the browser.', 'error');
    }
  }

  const serverOrigin =
    window.location.port === '5173' ? 'http://localhost:5126' : window.location.origin;

  return (
    <div className="grid gap-5 xl:grid-cols-12">
      {/* Left Column: Create PAT + Created Banner */}
      <div className="min-w-0 space-y-5 xl:col-span-5">
        <SpotlightCard className="p-5">
          <form onSubmit={handleCreate}>
            <div className="mb-4 flex items-center justify-between gap-2">
              <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
                <KeyRound className="h-4 w-4 text-zinc-400" />
                New Personal Access Token (PAT)
              </div>
              {onOpenDownloads && (
                <button
                  type="button"
                  onClick={onOpenDownloads}
                  className="inline-flex items-center gap-1 text-xs text-zinc-400 transition hover:text-zinc-100"
                >
                  Download CLI <ArrowRight className="h-3 w-3" />
                </button>
              )}
            </div>

            <div className="space-y-4">
              <div>
                <label className="mb-1.5 block text-xs text-zinc-400">Token Name</label>
                <input
                  type="text"
                  required
                  minLength={2}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  placeholder="e.g., Work Laptop CLI"
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                />
              </div>

              <div>
                <label className="mb-1.5 block text-xs text-zinc-400">Expiration</label>
                <div className="grid grid-cols-4 gap-2">
                  {EXPIRY_PRESETS.map((preset) => {
                    const selected = expiryDays === preset.days;
                    return (
                      <button
                        key={preset.days}
                        type="button"
                        onClick={() => setExpiryDays(preset.days)}
                        className={`rounded-lg border px-2 py-2 text-xs font-medium transition ${
                          selected
                            ? 'border-white/25 bg-white/[0.09] text-white'
                            : 'border-white/[0.08] bg-[#09090B] text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200'
                        }`}
                      >
                        {preset.label}
                      </button>
                    );
                  })}
                </div>
              </div>
            </div>

            {error && (
              <div className="mt-3 rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
                {error}
              </div>
            )}

            <button
              type="submit"
              disabled={loading}
              className="mt-4 inline-flex w-full items-center justify-center gap-1.5 rounded-lg bg-zinc-100 px-4 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
            >
              <Plus className="h-3.5 w-3.5" />
              {loading ? 'Generating...' : 'Generate Token'}
            </button>

            <div className="mt-3 flex items-center gap-2 text-[11px] text-zinc-500">
              <ShieldCheck className="h-3.5 w-3.5 shrink-0 text-zinc-500" />
              <span>Tokens are stored only as SHA-256 hashes on the server; plain text is never saved.</span>
            </div>
          </form>
        </SpotlightCard>

        {createdToken && (
          <div ref={createdBannerRef}>
            <SpotlightCard className="border-emerald-500/25 bg-emerald-500/[0.05] p-5">
              <div className="space-y-3">
                <div className="flex items-start justify-between gap-2">
                  <div className="text-xs font-semibold text-emerald-400">
                    Token Created — Copy It Now (Won&apos;t Be Shown Again)
                  </div>
                  <button
                    type="button"
                    onClick={() => setCreatedToken(null)}
                    aria-label="Dismiss token banner"
                    className="rounded p-0.5 text-zinc-400 transition hover:text-zinc-100"
                  >
                    <X className="h-3.5 w-3.5" />
                  </button>
                </div>

                <div className="flex items-center justify-between gap-2 rounded-lg border border-emerald-500/25 bg-[#09090B] p-3 font-mono text-xs text-zinc-100">
                  <span className="truncate">{createdToken.plainTextToken}</span>
                  <button
                    type="button"
                    onClick={() => void copyText('pat', createdToken.plainTextToken)}
                    className="inline-flex shrink-0 items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.05] px-2.5 py-1 text-zinc-200 hover:bg-white/[0.10]"
                  >
                    {copiedField === 'pat' ? (
                      <Check className="h-3.5 w-3.5 text-emerald-400" />
                    ) : (
                      <Copy className="h-3.5 w-3.5" />
                    )}
                    Copy
                  </button>
                </div>

                <div className="text-xs text-zinc-400">CLI Login Command:</div>
                <div className="flex items-center justify-between gap-2 rounded-lg border border-white/[0.08] bg-[#09090B] p-3 font-mono text-xs text-zinc-200">
                  <span className="truncate">
                    msm login --server {serverOrigin} --token {createdToken.plainTextToken}
                  </span>
                  <button
                    type="button"
                    onClick={() =>
                      void copyText(
                        'cmd',
                        `msm login --server ${serverOrigin} --token ${createdToken.plainTextToken}`
                      )
                    }
                    className="inline-flex shrink-0 items-center gap-1 rounded-md border border-white/[0.08] bg-white/[0.04] px-2.5 py-1 text-zinc-300 hover:bg-white/[0.08] hover:text-white"
                  >
                    {copiedField === 'cmd' ? (
                      <Check className="h-3.5 w-3.5 text-emerald-400" />
                    ) : (
                      <Copy className="h-3.5 w-3.5" />
                    )}
                    Copy
                  </button>
                </div>
              </div>
            </SpotlightCard>
          </div>
        )}
      </div>

      {/* Right Column: Active PAT Cards */}
      <div className="min-w-0 space-y-4 xl:col-span-7">
        <div className="overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
          <div className="flex items-center justify-between gap-3 border-b border-white/[0.06] px-5 py-3.5">
            <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
              <KeyRound className="h-4 w-4 text-zinc-400" />
              Active Access Tokens
            </div>
            <span className="tabular-nums rounded-md border border-white/[0.08] bg-[#09090B] px-2.5 py-0.5 text-[11px] text-zinc-300">
              {activeTokens.length} active
            </span>
          </div>

          {loadingList && tokens.length === 0 ? (
            <div className="divide-y divide-white/[0.06]" aria-busy="true" aria-label="Loading access tokens">
              {[0, 1].map((i) => (
                <div key={i} className="flex animate-pulse items-center justify-between gap-4 px-5 py-4">
                  <div className="flex items-center gap-3">
                    <div className="h-8 w-8 rounded-lg bg-white/[0.06]" />
                    <div className="space-y-1.5">
                      <div className="h-3.5 w-32 rounded bg-white/[0.08]" />
                      <div className="h-2.5 w-44 rounded bg-white/[0.05]" />
                    </div>
                  </div>
                  <div className="flex items-center gap-2">
                    <div className="h-5 w-20 rounded-full bg-white/[0.06]" />
                    <div className="h-5 w-14 rounded-full bg-white/[0.06]" />
                  </div>
                </div>
              ))}
            </div>
          ) : activeTokens.length === 0 ? (
            <div className="p-10 text-center">
              <div className="mx-auto mb-3 flex h-10 w-10 items-center justify-center rounded-xl border border-white/[0.08] bg-[#09090B] text-zinc-500">
                <KeyRound className="h-4 w-4" />
              </div>
              <div className="text-sm font-medium text-zinc-200">No active access tokens</div>
              <p className="mt-1 text-xs text-zinc-500">
                Generate a new PAT on the left to connect the CLI (`msm login`) and AI agent MCP server.
              </p>
            </div>
          ) : (
            <div className="divide-y divide-white/[0.06]">
              {activeTokens.map((t) => {
                const expiry = getExpiryBadge(t.expiresAtUtc);
                return (
                  <div
                    key={t.id}
                    className="flex flex-wrap items-center justify-between gap-4 px-5 py-4 text-xs transition hover:bg-white/[0.02]"
                  >
                    <div className="flex min-w-0 items-start gap-3">
                      <div className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-300">
                        <KeyRound className="h-3.5 w-3.5" />
                      </div>

                      <div className="min-w-0 space-y-1.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="truncate text-sm font-medium text-zinc-100">{t.name}</span>
                          <code className="rounded border border-white/[0.08] bg-[#09090B] px-1.5 py-0.5 font-mono text-[11px] text-zinc-300">
                            {t.tokenPrefix}...
                          </code>
                        </div>

                        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] text-zinc-500">
                          <span>
                            Created: {new Date(t.createdAtUtc).toLocaleDateString('en-US')}
                          </span>
                          <span className="inline-flex items-center gap-1">
                            <Clock className="h-3 w-3" />
                            Last used:{' '}
                            <span className="text-zinc-300">
                              {t.lastUsedAtUtc
                                ? new Date(t.lastUsedAtUtc).toLocaleString('en-US')
                                : 'Never used'}
                            </span>
                          </span>
                        </div>
                      </div>
                    </div>

                    <div className="flex flex-wrap items-center gap-2">
                      <span
                        title={`Expires: ${new Date(t.expiresAtUtc).toLocaleDateString('en-US')}`}
                        className={`rounded-full border px-2.5 py-0.5 text-[11px] font-medium ${expiry.className}`}
                      >
                        {expiry.label}
                      </span>

                      <span className="inline-flex items-center gap-1.5 rounded-full border border-emerald-500/20 bg-emerald-500/10 px-2.5 py-0.5 text-[11px] font-medium text-emerald-400">
                        <span className="h-1.5 w-1.5 rounded-full bg-emerald-400" />
                        Active
                      </span>

                      {confirmRevokeId === t.id ? (
                        <div className="inline-flex items-center gap-1.5">
                          <button
                            type="button"
                            disabled={revokingId === t.id}
                            onClick={() => void handleRevoke(t.id)}
                            className="rounded-md border border-red-500/30 bg-red-500/15 px-2.5 py-1 text-[11px] font-medium text-red-300 transition hover:bg-red-500/25 disabled:opacity-50"
                          >
                            {revokingId === t.id ? 'Revoking...' : 'Confirm'}
                          </button>
                          <button
                            type="button"
                            disabled={revokingId === t.id}
                            onClick={() => setConfirmRevokeId(null)}
                            className="rounded-md border border-white/[0.08] bg-white/[0.03] px-2 py-1 text-[11px] text-zinc-400 transition hover:text-zinc-100"
                          >
                            Cancel
                          </button>
                        </div>
                      ) : (
                        <button
                          type="button"
                          onClick={() => setConfirmRevokeId(t.id)}
                          className="inline-flex items-center gap-1 rounded-md border border-white/[0.07] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-400 transition hover:border-red-500/30 hover:bg-red-500/10 hover:text-red-400"
                        >
                          <Trash2 className="h-3 w-3" />
                          Revoke
                        </button>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
