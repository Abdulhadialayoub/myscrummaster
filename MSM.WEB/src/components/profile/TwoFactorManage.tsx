import { useState, type FormEvent } from 'react';
import { AlertTriangle, Eye, EyeOff, RefreshCw, ShieldOff } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { formatDate } from '../../lib/format';
import type { NotifyFn, TwoFactorStatusDto } from '../../lib/types';

interface TwoFactorManageProps {
  token: string;
  status: TwoFactorStatusDto;
  /** Receives the new recovery codes and reloads the 2FA status. */
  onRegenerated: (recoveryCodes: string[]) => Promise<void>;
  onDisabled: () => Promise<void>;
  onNotify?: NotifyFn;
}

export function TwoFactorManage({
  token,
  status,
  onRegenerated,
  onDisabled,
  onNotify,
}: TwoFactorManageProps) {
  const [activeFlow, setActiveFlow] = useState<'none' | 'regenerate' | 'disable'>('none');
  const [flowPassword, setFlowPassword] = useState('');
  const [showFlowPassword, setShowFlowPassword] = useState(false);
  const [flowCode, setFlowCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  function openFlow(flow: 'regenerate' | 'disable') {
    setActiveFlow(flow);
    setFlowPassword('');
    setFlowCode('');
    setError(null);
  }

  async function handleManageTwoFactor(e: FormEvent) {
    e.preventDefault();
    if (activeFlow === 'none') return;

    setError(null);
    setBusy(true);
    try {
      if (activeFlow === 'regenerate') {
        const res = await api.regenerateRecoveryCodes(token, flowPassword, flowCode.trim());
        setActiveFlow('none');
        setFlowPassword('');
        setFlowCode('');
        await onRegenerated(res.recoveryCodes);
        onNotify?.('Recovery codes regenerated. Previous codes are now invalid.', 'success');
      } else if (activeFlow === 'disable') {
        await api.disableTwoFactor(token, flowPassword, flowCode.trim());
        setActiveFlow('none');
        setFlowPassword('');
        setFlowCode('');
        await onDisabled();
        onNotify?.('Two-factor authentication (2FA) disabled.', 'info');
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Action could not be completed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5 text-xs">
            <div className="text-[11px] text-zinc-500">Enabled On</div>
            <div className="mt-1 font-medium text-zinc-100">
              {formatDate(status.enabledAtUtc)}
            </div>
          </div>
          <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5 text-xs">
            <div className="text-[11px] text-zinc-500">Remaining Recovery Codes</div>
            <div className="mt-1 flex items-center gap-2 font-medium text-zinc-100">
              <span className="tabular-nums">{status.remainingRecoveryCodes} / 8 codes</span>
              {status.remainingRecoveryCodes <= 2 && (
                <span className="inline-flex items-center gap-1 text-[11px] text-amber-400">
                  <AlertTriangle className="h-3 w-3" /> Running low
                </span>
              )}
            </div>
          </div>
        </div>

        {activeFlow === 'none' ? (
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={() => openFlow('regenerate')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
            >
              <RefreshCw className="h-3.5 w-3.5 text-zinc-400" />
              Regenerate Recovery Codes
            </button>
            <button
              type="button"
              onClick={() => openFlow('disable')}
              className="inline-flex items-center gap-1.5 rounded-lg border border-red-500/25 bg-red-500/[0.07] px-3.5 py-2 text-xs font-medium text-red-300 transition hover:bg-red-500/[0.14]"
            >
              <ShieldOff className="h-3.5 w-3.5" />
              Disable 2FA
            </button>
          </div>
        ) : (
          <form
            onSubmit={handleManageTwoFactor}
            className="space-y-3 rounded-xl border border-white/[0.08] bg-[#09090B] p-4"
          >
            <div className="text-xs font-semibold text-zinc-100">
              {activeFlow === 'regenerate'
                ? 'Regenerate Recovery Codes'
                : 'Disable 2FA Protection (Confirm)'}
            </div>
            <p className="text-[11px] text-zinc-400">
              {activeFlow === 'regenerate'
                ? 'Generating 8 new recovery codes will immediately invalidate all previous codes.'
                : 'Enter your current password and verification code to disable two-factor authentication.'}
            </p>

            <div className="grid gap-3 sm:grid-cols-2">
              <div>
                <label className="mb-1 block text-[11px] font-medium text-zinc-400">
                  Current Password
                </label>
                <div className="relative">
                  <input
                    type={showFlowPassword ? 'text' : 'password'}
                    required
                    value={flowPassword}
                    onChange={(e) => setFlowPassword(e.target.value)}
                    placeholder="••••••••"
                    className="w-full rounded-lg border border-white/[0.08] bg-[#111113] py-2 pr-9 pl-3 text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
                  />
                  <button
                    type="button"
                    onClick={() => setShowFlowPassword((prev) => !prev)}
                    aria-label={showFlowPassword ? 'Hide password' : 'Show password'}
                    className="absolute top-1.5 right-2 p-1 text-zinc-500 hover:text-zinc-200"
                  >
                    {showFlowPassword ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
                  </button>
                </div>
              </div>

              <div>
                <label className="mb-1 block text-[11px] font-medium text-zinc-400">
                  {activeFlow === 'regenerate'
                    ? '6-Digit Authenticator Code'
                    : 'Authenticator / Recovery Code'}
                </label>
                <input
                  type="text"
                  required
                  value={flowCode}
                  onChange={(e) => setFlowCode(e.target.value.toUpperCase())}
                  placeholder={activeFlow === 'regenerate' ? '000000' : '000000 / XXXX-XXXX'}
                  className="w-full rounded-lg border border-white/[0.08] bg-[#111113] px-3 py-2 font-mono text-xs text-zinc-100 focus:border-zinc-500 focus:outline-none"
                />
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2 pt-1">
              <button
                type="submit"
                disabled={busy}
                className={`rounded-lg px-3.5 py-2 text-xs font-medium transition disabled:opacity-50 ${
                  activeFlow === 'disable'
                    ? 'border border-red-500/35 bg-red-500/20 text-red-200 hover:bg-red-500/30'
                    : 'bg-zinc-100 text-zinc-950 hover:bg-white'
                }`}
              >
                {busy
                  ? 'Processing...'
                  : activeFlow === 'regenerate'
                    ? 'Regenerate Codes'
                    : 'Confirm Disable'}
              </button>
              <button
                type="button"
                onClick={() => {
                  setActiveFlow('none');
                  setError(null);
                }}
                className="rounded-lg border border-white/[0.08] px-3 py-2 text-xs text-zinc-400 hover:text-zinc-200"
              >
                Cancel
              </button>
            </div>
          </form>
        )}
      </div>

      {error && (
        <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
          {error}
        </div>
      )}
    </>
  );
}
