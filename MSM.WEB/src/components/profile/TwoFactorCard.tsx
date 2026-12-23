import { useCallback, useEffect, useState } from 'react';
import { ShieldCheck } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import type { NotifyFn, TwoFactorStatusDto } from '../../lib/types';
import { SpotlightCard } from '../reactbits/SpotlightCard';
import { RecoveryCodesBox } from './RecoveryCodesBox';
import { TwoFactorManage } from './TwoFactorManage';
import { TwoFactorSetup } from './TwoFactorSetup';

interface TwoFactorCardProps {
  token: string;
  userEmail: string;
  onProfileUpdated: () => Promise<void>;
  onNotify?: NotifyFn;
}

export function TwoFactorCard({ token, userEmail, onProfileUpdated, onNotify }: TwoFactorCardProps) {
  const [status, setStatus] = useState<TwoFactorStatusDto | null>(null);
  const [loadingStatus, setLoadingStatus] = useState(true);
  const [statusError, setStatusError] = useState<string | null>(null);
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null);

  const loadStatus = useCallback(async () => {
    setLoadingStatus(true);
    setStatusError(null);
    try {
      const res = await api.getTwoFactorStatus(token);
      setStatus(res);
    } catch (err) {
      setStatusError(err instanceof ApiError ? err.message : 'Failed to load 2FA status.');
    } finally {
      setLoadingStatus(false);
    }
  }, [token]);

  useEffect(() => {
    void loadStatus();
  }, [loadStatus]);

  /** 2FA was turned on (with new codes) or off (null). */
  async function handleToggled(codes: string[] | null) {
    setRecoveryCodes(codes);
    await Promise.all([loadStatus(), onProfileUpdated()]);
  }

  return (
    <SpotlightCard className="p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-start gap-3">
          <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
            <ShieldCheck className="h-4 w-4 text-emerald-400" />
          </div>
          <div>
            <h2 className="text-sm font-semibold text-zinc-100">
              Two-Factor Authentication (Authenticator / TOTP)
            </h2>
            <p className="mt-0.5 text-xs text-zinc-400">
              Requires a 6-digit one-time verification code in addition to your password at sign-in.
            </p>
          </div>
        </div>

        {!loadingStatus && status && (
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] font-medium ${
              status.enabled
                ? 'border-emerald-500/25 bg-emerald-500/10 text-emerald-300'
                : 'border-white/[0.08] bg-[#09090B] text-zinc-400'
            }`}
          >
            <span
              className={`h-1.5 w-1.5 rounded-full ${
                status.enabled ? 'bg-emerald-400' : 'bg-zinc-600'
              }`}
            />
            {status.enabled ? 'Enabled' : 'Disabled'}
          </span>
        )}
      </div>

      {loadingStatus ? (
        <div className="mt-5 animate-pulse space-y-3" aria-busy="true">
          <div className="h-16 rounded-xl bg-white/[0.04]" />
          <div className="h-10 w-44 rounded-lg bg-white/[0.06]" />
        </div>
      ) : statusError ? (
        <div className="mt-5 flex items-center justify-between gap-3 rounded-xl border border-red-500/25 bg-red-500/[0.07] px-4 py-3 text-xs text-red-300">
          <span>{statusError}</span>
          <button
            type="button"
            onClick={() => void loadStatus()}
            className="rounded-md border border-red-500/30 bg-red-500/10 px-2.5 py-1 font-medium text-red-200 hover:bg-red-500/20"
          >
            Retry
          </button>
        </div>
      ) : (
        <div className="mt-5 space-y-5">
          {recoveryCodes && (
            <RecoveryCodesBox
              codes={recoveryCodes}
              userEmail={userEmail}
              onDismiss={() => setRecoveryCodes(null)}
              onNotify={onNotify}
            />
          )}

          {status?.enabled ? (
            <TwoFactorManage
              token={token}
              status={status}
              onRegenerated={async (codes) => {
                setRecoveryCodes(codes);
                await loadStatus();
              }}
              onDisabled={() => handleToggled(null)}
              onNotify={onNotify}
            />
          ) : (
            <TwoFactorSetup token={token} onEnabled={handleToggled} onNotify={onNotify} />
          )}
        </div>
      )}
    </SpotlightCard>
  );
}
