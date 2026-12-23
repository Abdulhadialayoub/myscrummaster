import { ShieldAlert, Smartphone } from 'lucide-react';
import { SpotlightCard } from '../reactbits/SpotlightCard';

export function TwoFactorGuideCard() {
  return (
    <SpotlightCard className="p-6 xl:col-span-5">
      <div className="flex items-start gap-3">
        <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-white/[0.08] bg-[#09090B] text-zinc-200">
          <Smartphone className="h-4 w-4 text-zinc-300" />
        </div>
        <div>
          <h3 className="text-sm font-semibold text-zinc-100">2FA &amp; Recovery Guide</h3>
          <p className="mt-0.5 text-xs text-zinc-400">
            Everything you need to know about two-factor authentication.
          </p>
        </div>
      </div>

      <div className="mt-5 space-y-3 text-xs">
        <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
          <div className="font-medium text-zinc-100">Supported Apps</div>
          <p className="mt-1 leading-relaxed text-zinc-400">
            Fully compatible with standard TOTP (6-digit / 30-second) apps such as Google
            Authenticator, Microsoft Authenticator, 1Password, or Authy.
          </p>
        </div>

        <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
          <div className="font-medium text-zinc-100">8 Recovery Codes</div>
          <p className="mt-1 leading-relaxed text-zinc-400">
            When you enable 2FA, you receive 8 one-time{' '}
            <code className="font-mono text-zinc-200">XXXX-XXXX</code> recovery codes. Use
            them to sign in if you lose access to your device.
          </p>
        </div>

        <div className="rounded-xl border border-white/[0.07] bg-[#09090B] p-3.5">
          <div className="flex items-center gap-1.5 font-medium text-zinc-100">
            <ShieldAlert className="h-3.5 w-3.5 text-amber-400" />
            <span>CLI &amp; MCP Unaffected</span>
          </div>
          <p className="mt-1 leading-relaxed text-zinc-400">
            Two-factor authentication only protects web dashboard logins. Local{' '}
            <code className="font-mono text-zinc-200">msm watch</code> and IDE MCP
            connections continue working seamlessly via PAT (
            <code className="font-mono text-zinc-200">msm_pat_...</code>).
          </p>
        </div>
      </div>
    </SpotlightCard>
  );
}
