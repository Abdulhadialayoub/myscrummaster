import { useState, type FormEvent } from 'react';
import QRCode from 'qrcode';
import { Check, Copy, ShieldCheck } from 'lucide-react';
import { api, ApiError } from '../../lib/api';
import { copyText } from '../../lib/clipboard';
import type { NotifyFn, TwoFactorSetupResponseDto } from '../../lib/types';

interface TwoFactorSetupProps {
  token: string;
  /** Receives the new recovery codes and reloads the 2FA status. */
  onEnabled: (recoveryCodes: string[]) => Promise<void>;
  onNotify?: NotifyFn;
}

export function TwoFactorSetup({ token, onEnabled, onNotify }: TwoFactorSetupProps) {
  const [setupData, setSetupData] = useState<TwoFactorSetupResponseDto | null>(null);
  const [qrDataUrl, setQrDataUrl] = useState<string | null>(null);
  const [verifyCode, setVerifyCode] = useState('');
  const [copiedKey, setCopiedKey] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleStartSetup() {
    setError(null);
    setBusy(true);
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
      setError(err instanceof ApiError ? err.message : 'Failed to start 2FA setup.');
    } finally {
      setBusy(false);
    }
  }

  async function handleEnableTwoFactor(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const res = await api.enableTwoFactor(token, verifyCode.trim());
      setSetupData(null);
      setQrDataUrl(null);
      setVerifyCode('');
      await onEnabled(res.recoveryCodes);
      onNotify?.('Two-factor authentication (2FA) enabled.', 'success');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Failed to enable 2FA.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCopyKey(key: string) {
    try {
      await copyText(key);
      setCopiedKey(true);
      window.setTimeout(() => setCopiedKey(false), 1800);
      onNotify?.('Copied to clipboard.', 'success');
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  return (
    <>
      {!setupData && (
        <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-4">
          <p className="text-xs leading-relaxed text-zinc-400">
            Protect your account by scanning a QR code with Google Authenticator, Microsoft
            Authenticator, or any compatible TOTP app.
          </p>
          <button
            type="button"
            disabled={busy}
            onClick={() => void handleStartSetup()}
            className="mt-4 inline-flex items-center gap-2 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
          >
            <ShieldCheck className="h-3.5 w-3.5" />
            {busy ? 'Preparing...' : 'Set Up 2FA'}
          </button>
        </div>
      )}

      {setupData && (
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
                  onClick={() => void handleCopyKey(setupData.manualKey)}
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
              disabled={busy || verifyCode.length !== 6}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-4 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
            >
              <ShieldCheck className="h-3.5 w-3.5" />
              {busy ? 'Verifying...' : 'Enable 2FA'}
            </button>
            <button
              type="button"
              onClick={() => {
                setSetupData(null);
                setQrDataUrl(null);
                setError(null);
              }}
              className="rounded-lg border border-white/[0.08] px-3 py-2 text-xs text-zinc-400 hover:border-white/[0.15] hover:text-zinc-200"
            >
              Cancel
            </button>
          </div>
        </form>
      )}

      {error && (
        <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
          {error}
        </div>
      )}
    </>
  );
}
