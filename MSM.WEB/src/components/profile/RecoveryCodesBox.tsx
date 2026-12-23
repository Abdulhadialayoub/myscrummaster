import { useState } from 'react';
import { Check, Copy, Download } from 'lucide-react';
import { copyText } from '../../lib/clipboard';
import type { NotifyFn } from '../../lib/types';

interface RecoveryCodesBoxProps {
  codes: string[];
  userEmail: string;
  onDismiss: () => void;
  onNotify?: NotifyFn;
}

/** Shown once, right after the codes were created. */
export function RecoveryCodesBox({ codes, userEmail, onDismiss, onNotify }: RecoveryCodesBoxProps) {
  const [copied, setCopied] = useState(false);

  async function handleCopy() {
    try {
      await copyText(codes.join('\n'));
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
      onNotify?.('Copied to clipboard.', 'success');
    } catch {
      onNotify?.('Failed to copy to clipboard.', 'error');
    }
  }

  function handleDownload() {
    const content = [
      'MyScrumMaster Project Brain — 2FA Recovery Codes',
      `Account: ${userEmail}`,
      `Generated: ${new Date().toISOString()}`,
      '',
      ...codes.map((c, idx) => `${idx + 1}. ${c}`),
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

  return (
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
            onClick={() => void handleCopy()}
            className="inline-flex items-center gap-1 rounded-md border border-white/[0.12] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-200 hover:border-white/[0.2]"
          >
            {copied ? <Check className="h-3 w-3 text-emerald-400" /> : <Copy className="h-3 w-3" />}
            {copied ? 'Copied' : 'Copy All'}
          </button>
          <button
            type="button"
            onClick={handleDownload}
            className="inline-flex items-center gap-1 rounded-md border border-white/[0.12] bg-[#09090B] px-2.5 py-1 text-[11px] text-zinc-200 hover:border-white/[0.2]"
          >
            <Download className="h-3 w-3" />
            Download .txt
          </button>
        </div>
      </div>

      <div className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
        {codes.map((code) => (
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
        onClick={onDismiss}
        className="mt-3 text-[11px] font-medium text-emerald-300 underline-offset-2 hover:underline"
      >
        Got it, I have saved these codes securely
      </button>
    </div>
  );
}
