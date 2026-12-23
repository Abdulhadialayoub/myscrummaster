import { useCallback, useEffect, useState, type FormEvent } from 'react';
import QRCode from 'qrcode';
import {
  AlertTriangle,
  Check,
  Copy,
  Download,
  Eye,
  EyeOff,
  KeyRound,
  Lock,
  RefreshCw,
  ShieldCheck,
  ShieldOff,
} from 'lucide-react';
import { copyText } from '../lib/clipboard';
import { api, ApiError } from '../lib/api';
import type { TwoFactorSetupResponseDto, TwoFactorStatusDto } from '../lib/types';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface SecurityPanelProps {
  token: string;
  userEmail: string;
  section?: 'all' | 'twofactor' | 'password';
  onProfileUpdated: () => Promise<void> | void;
  onNotify?: (message: string, tone?: 'success' | 'error' | 'info') => void;
}

function formatDate(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  return Number.isNaN(d.getTime())
    ? '—'
    : d.toLocaleDateString('en-US', { day: '2-digit', month: 'short', year: 'numeric' });
}

export function SecurityPanel({
  token,
  userEmail,
  section = 'all',
  onProfileUpdated,
  onNotify,
}: SecurityPanelProps) {
  const [status, setStatus] = useState<TwoFactorStatusDto | null>(null);
  const [loadingStatus, setLoadingStatus] = useState(true);
  const [statusError, setStatusError] = useState<string | null>(null);

  // Setup state
  const [setupData, setSetupData] = useState<TwoFactorSetupResponseDto | null>(null);
  const [qrDataUrl, setQrDataUrl] = useState<string | null>(null);
  const [verifyCode, setVerifyCode] = useState('');
  const [copiedKey, setCopiedKey] = useState(false);

  // Recovery codes display state (shown right after enable or regenerate)
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null);
  const [copiedRecovery, setCopiedRecovery] = useState(false);

  // Manage enabled 2FA actions (Regenerate or Disable inline flows)
  const [activeFlow, setActiveFlow] = useState<'none' | 'regenerate' | 'disable'>('none');
  const [flowPassword, setFlowPassword] = useState('');
  const [showFlowPassword, setShowFlowPassword] = useState(false);
  const [flowCode, setFlowCode] = useState('');
  const [twoFactorError, setTwoFactorError] = useState<string | null>(null);
  const [busyTwoFactor, setBusyTwoFactor] = useState(false);

  // Change password form state
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [showCurrentPass, setShowCurrentPass] = useState(false);
  const [showNewPass, setShowNewPass] = useState(false);
  const [showConfirmPass, setShowConfirmPass] = useState(false);
  const [passwordError, setPasswordError] = useState<string | null>(null);
  const [busyPassword, setBusyPassword] = useState(false);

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

  const showTwoFactor = section === 'all' || section === 'twofactor';
  const showPassword = section === 'all' || section === 'password';

  useEffect(() => {
    if (showTwoFactor) {
      void loadStatus();
    } else {
      setLoadingStatus(false);
    }
  }, [loadStatus, showTwoFactor]);

  async function handleStartSetup() {
    setTwoFactorError(null);
    setBusyTwoFactor(true);
    try {
      const data = await api.setupTwoFactor(token);
      const dataUrl = await QRCode.toDataURL(data.otpAuthUri, {
        width: 196,
        margin: 2,
        color: { dark: '#09090B', light: '#FFFFFF' },
      });
      setSetupData(data);
      setQrDataUrl(dataUrl);
      setVerifyCode('');
    } catch (err) {
      setTwoFactorError(err instanceof ApiError ? err.message : 'Failed to start 2FA setup.');
    } finally {
      setBusyTwoFactor(false);
    }
  }

  async function handleEnableTwoFactor(e: FormEvent) {
    e.preventDefault();
    setTwoFactorError(null);
    setBusyTwoFactor(true);
    try {
      const res = await api.enableTwoFactor(token, verifyCode.trim());
      setRecoveryCodes(res.recoveryCodes);
      setSetupData(null);
      setQrDataUrl(null);
      setVerifyCode('');
      await Promise.all([loadStatus(), Promise.resolve(onProfileUpdated())]);
      onNotify?.('Two-factor authentication (2FA) enabled.', 'success');
    } catch (err) {
      setTwoFactorError(err instanceof ApiError ? err.message : 'Failed to enable 2FA.');
    } finally {
      setBusyTwoFactor(false);
    }
  }

  async function handleManageTwoFactor(e: FormEvent) {
    e.preventDefault();
    if (activeFlow === 'none') return;

    setTwoFactorError(null);
    setBusyTwoFactor(true);
    try {
      if (activeFlow === 'regenerate') {
        const res = await api.regenerateRecoveryCodes(token, flowPassword, flowCode.trim());
        setRecoveryCodes(res.recoveryCodes);
        setActiveFlow('none');
        setFlowPassword('');
        setFlowCode('');
        await loadStatus();
        onNotify?.('Recovery codes regenerated. Previous codes are now invalid.', 'success');
      } else if (activeFlow === 'disable') {
        await api.disableTwoFactor(token, flowPassword, flowCode.trim());
        setActiveFlow('none');
        setFlowPassword('');
        setFlowCode('');
        setRecoveryCodes(null);
        await Promise.all([loadStatus(), Promise.resolve(onProfileUpdated())]);
        onNotify?.('Two-factor authentication (2FA) disabled.', 'info');
      }
    } catch (err) {
      setTwoFactorError(err instanceof ApiError ? err.message : 'Action could not be completed.');
    } finally {
      setBusyTwoFactor(false);
    }
  }

  async function handleCopyText(text: string, type: 'key' | 'recovery') {
    try {
      await copyText(text);
      if (type === 'key') {
        setCopiedKey(true);
        window.setTimeout(() => setCopiedKey(false), 1800);
      } else {
        setCopiedRecovery(true);
        window.setTimeout(() => setCopiedRecovery(false), 1800);
      }
      onNotify?.('Copied to clipboard.', 'success');
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  function handleDownloadRecoveryCodes() {
    if (!recoveryCodes || recoveryCodes.length === 0) return;
    const content = [
      'MyScrumMaster Project Brain — 2FA Recovery Codes',
      `Account: ${userEmail}`,
      `Generated: ${new Date().toISOString()}`,
      '',
      ...recoveryCodes.map((c, idx) => `${idx + 1}. ${c}`),
      '',
      'Note: Each recovery code can only be used once.',
    ].join('\n');

    const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = 'msm-2fa-recovery-codes.txt';
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  }

  async function handleChangePassword(e: FormEvent) {
    e.preventDefault();
    setPasswordError(null);
    if (newPassword !== confirmNewPassword) {
      setPasswordError('New password and confirmation do not match.');
      return;
    }

    setBusyPassword(true);
    try {
      await api.changePassword(token, currentPassword, newPassword);
      setCurrentPassword('');
      setNewPassword('');
      setConfirmNewPassword('');
      onNotify?.('Account password updated.', 'success');
    } catch (err) {
      setPasswordError(err instanceof ApiError ? err.message : 'Failed to update password.');
    } finally {
      setBusyPassword(false);
    }
  }

  return (
    <div className={section === 'all' ? 'grid gap-5 xl:grid-cols-12' : 'space-y-5'}>
      {/* Two-Factor Authentication */}
      {showTwoFactor && (
      <SpotlightCard className={section === 'all' ? 'p-6 xl:col-span-7' : 'p-6'}>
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
            {/* Newly issued recovery codes banner */}
            {recoveryCodes && (
              <div className="rounded-xl border border-emerald-500/25 bg-emerald-500/[0.06] p-4">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div>
                    <div className="text-xs font-semibold text-emerald-300">
                      Your One-Time Recovery Codes
                    </div>
                    <p className="mt-0.5 text-[11px] text-zinc-400">
                      Use these codes to sign in if you lose access to your phone. For security, they
                      are shown only once.
                    </p>
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <button
                      type="button"
                      onClick={() => void handleCopyText(recoveryCodes.join('\n'), 'recovery')}
                      className="inline-flex items-center gap-1 rounded-md border border-white/[0.12] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-200 hover:border-white/[0.2]"
                    >
                      {copiedRecovery ? <Check className="h-3 w-3 text-emerald-400" /> : <Copy className="h-3 w-3" />}
                      {copiedRecovery ? 'Copied' : 'Copy All'}
                    </button>
                    <button
                      type="button"
                      onClick={handleDownloadRecoveryCodes}
                      className="inline-flex items-center gap-1 rounded-md border border-white/[0.12] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-200 hover:border-white/[0.2]"
                    >
                      <Download className="h-3 w-3" />
                      Download .txt
                    </button>
                  </div>
                </div>

                <div className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
                  {recoveryCodes.map((code) => (
                    <div
                      key={code}
                      className="rounded-lg border border-white/[0.08] bg-[#09090B] px-2.5 py-1.5 text-center font-mono text-xs text-zinc-100"
                    >
                      {code}
                    </div>
                  ))}
                </div>

                <button
                  type="button"
                  onClick={() => setRecoveryCodes(null)}
                  className="mt-3 text-[11px] font-medium text-emerald-300 underline-offset-2 hover:underline"
                >
                  Got it, I have saved these codes securely
                </button>
              </div>
            )}

            {/* Disabled -> Not started */}
            {!status?.enabled && !setupData && (
              <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
                <p className="text-xs leading-relaxed text-zinc-400">
                  Protect your account by scanning a QR code with Google Authenticator, Microsoft
                  Authenticator, or any compatible TOTP app.
                </p>
                <button
                  type="button"
                  disabled={busyTwoFactor}
                  onClick={() => void handleStartSetup()}
                  className="mt-4 inline-flex items-center gap-2 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
                >
                  <ShieldCheck className="h-3.5 w-3.5" />
                  {busyTwoFactor ? 'Preparing...' : 'Set Up 2FA'}
                </button>
              </div>
            )}

            {/* Disabled -> Setup QR + Verification */}
            {!status?.enabled && setupData && (
              <form
                onSubmit={handleEnableTwoFactor}
                className="space-y-4 rounded-xl border border-white/[0.08] bg-[#09090B] p-4"
              >
                <div className="flex flex-col gap-5 sm:flex-row sm:items-center">
                  {qrDataUrl && (
                    <div className="shrink-0 self-start rounded-xl border border-white/[0.12] bg-white p-2.5">
                      <img
                        src={qrDataUrl}
                        alt="Authenticator QR Code"
                        className="h-40 w-40"
                      />
                    </div>
                  )}

                  <div className="min-w-0 flex-1 space-y-3">
                    <div>
                      <div className="text-xs font-medium text-zinc-100">
                        1. Scan the QR Code with Your Authenticator App
                      </div>
                      <p className="mt-1 text-[11px] leading-relaxed text-zinc-400">
                        Can&apos;t scan the QR code? Enter this setup key manually into your app:
                      </p>
                    </div>

                    <div className="flex items-center gap-2 rounded-lg border border-white/[0.08] bg-[#111113] px-3 py-2">
                      <code className="min-w-0 flex-1 truncate font-mono text-xs text-zinc-200">
                        {setupData.manualKey}
                      </code>
                      <button
                        type="button"
                        onClick={() => void handleCopyText(setupData.manualKey, 'key')}
                        className="inline-flex shrink-0 items-center gap-1 rounded border border-white/[0.10] bg-[#09090B] px-2 py-1 text-[11px] text-zinc-300 hover:text-white"
                      >
                        {copiedKey ? <Check className="h-3 w-3 text-emerald-400" /> : <Copy className="h-3 w-3" />}
                        {copiedKey ? 'Copied' : 'Copy'}
                      </button>
                    </div>

                    <div>
                      <label className="mb-1.5 block text-xs font-medium text-zinc-300">
                        2. Enter the 6-Digit Code from Your App
                      </label>
                      <input
                        type="text"
                        required
                        inputMode="numeric"
                        maxLength={6}
                        pattern="[0-9]{6}"
                        value={verifyCode}
                        onChange={(e) => setVerifyCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
                        placeholder="000000"
                        className="w-full rounded-lg border border-white/[0.08] bg-[#111113] px-3 py-2 font-mono text-sm tracking-[0.25em] text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none sm:max-w-[200px]"
                      />
                    </div>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2 border-t border-white/[0.06] pt-3">
                  <button
                    type="submit"
                    disabled={busyTwoFactor || verifyCode.length !== 6}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
                  >
                    <ShieldCheck className="h-3.5 w-3.5" />
                    {busyTwoFactor ? 'Verifying...' : 'Enable 2FA'}
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setSetupData(null);
                      setQrDataUrl(null);
                      setTwoFactorError(null);
                    }}
                    className="rounded-lg border border-white/[0.08] px-3 py-2 text-xs text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200"
                  >
                    Cancel
                  </button>
                </div>
              </form>
            )}

            {/* Enabled State */}
            {status?.enabled && (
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
                      onClick={() => {
                        setActiveFlow('regenerate');
                        setFlowPassword('');
                        setFlowCode('');
                        setTwoFactorError(null);
                      }}
                      className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.18] hover:bg-white/[0.07]"
                    >
                      <RefreshCw className="h-3.5 w-3.5 text-zinc-400" />
                      Regenerate Recovery Codes
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        setActiveFlow('disable');
                        setFlowPassword('');
                        setFlowCode('');
                        setTwoFactorError(null);
                      }}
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
                        disabled={busyTwoFactor}
                        className={`rounded-lg px-3.5 py-2 text-xs font-medium transition disabled:opacity-50 ${
                          activeFlow === 'disable'
                            ? 'border border-red-500/35 bg-red-500/20 text-red-200 hover:bg-red-500/30'
                            : 'bg-zinc-100 text-zinc-950 hover:bg-white'
                        }`}
                      >
                        {busyTwoFactor
                          ? 'Processing...'
                          : activeFlow === 'regenerate'
                            ? 'Regenerate Codes'
                            : 'Confirm Disable'}
                      </button>
                      <button
                        type="button"
                        onClick={() => {
                          setActiveFlow('none');
                          setTwoFactorError(null);
                        }}
                        className="rounded-lg border border-white/[0.08] px-3 py-2 text-xs text-zinc-400 hover:text-zinc-200"
                      >
                        Cancel
                      </button>
                    </div>
                  </form>
                )}
              </div>
            )}

            {twoFactorError && (
              <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
                {twoFactorError}
              </div>
            )}
          </div>
        )}
      </SpotlightCard>
      )}

      {/* Change Password */}
      {showPassword && (
      <SpotlightCard className={section === 'all' ? 'p-6 xl:col-span-5' : 'p-6'}>
        <div className="flex items-start gap-3">
          <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
            <KeyRound className="h-4 w-4 text-zinc-300" />
          </div>
          <div>
            <h2 className="text-sm font-semibold text-zinc-100">Change Password</h2>
            <p className="mt-0.5 text-xs text-zinc-400">
              Use a strong, unique password to keep your account secure.
            </p>
          </div>
        </div>

        <form onSubmit={handleChangePassword} className="mt-5 space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">Current Password</label>
            <div className="relative">
              <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
              <input
                type={showCurrentPass ? 'text' : 'password'}
                required
                value={currentPassword}
                onChange={(e) => setCurrentPassword(e.target.value)}
                placeholder="••••••••"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => setShowCurrentPass((prev) => !prev)}
                aria-label={showCurrentPass ? 'Hide password' : 'Show password'}
                className="absolute top-1.5 right-2 p-1 text-zinc-500 hover:text-zinc-200"
              >
                {showCurrentPass ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
              </button>
            </div>
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              New Password (min. 8 characters)
            </label>
            <div className="relative">
              <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
              <input
                type={showNewPass ? 'text' : 'password'}
                required
                minLength={8}
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                placeholder="••••••••"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => setShowNewPass((prev) => !prev)}
                aria-label={showNewPass ? 'Hide password' : 'Show password'}
                className="absolute top-1.5 right-2 p-1 text-zinc-500 hover:text-zinc-200"
              >
                {showNewPass ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
              </button>
            </div>
          </div>

          <div>
            <label className="mb-1.5 block text-xs font-medium text-zinc-300">
              Confirm New Password
            </label>
            <div className="relative">
              <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
              <input
                type={showConfirmPass ? 'text' : 'password'}
                required
                minLength={8}
                value={confirmNewPassword}
                onChange={(e) => setConfirmNewPassword(e.target.value)}
                placeholder="••••••••"
                className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => setShowConfirmPass((prev) => !prev)}
                aria-label={showConfirmPass ? 'Hide password' : 'Show password'}
                className="absolute top-1.5 right-2 p-1 text-zinc-500 hover:text-zinc-200"
              >
                {showConfirmPass ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
              </button>
            </div>
          </div>

          {passwordError && (
            <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
              {passwordError}
            </div>
          )}

          <button
            type="submit"
            disabled={busyPassword}
            className="w-full rounded-lg bg-zinc-100 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
          >
            {busyPassword ? 'Updating...' : 'Update Password'}
          </button>
        </form>
      </SpotlightCard>
      )}
    </div>
  );
}
