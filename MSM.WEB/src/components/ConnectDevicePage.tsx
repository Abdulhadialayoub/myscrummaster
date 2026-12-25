import { useState } from 'react';
import { MonitorSmartphone } from 'lucide-react';
import { api, ApiError } from '../lib/api';
import { callbackUrl, type ConnectRequest } from '../lib/connectRequest';
import type { UserProfileDto } from '../lib/types';
import { BrandLogo } from './BrandLogo';

interface ConnectDevicePageProps {
  request: ConnectRequest;
  token: string;
  user: UserProfileDto;
  onSwitchAccount: () => void;
}

/** Asks before msm or the tray app on this computer gets an access token. */
export function ConnectDevicePage({ request, token, user, onSwitchAccount }: ConnectDevicePageProps) {
  const [connecting, setConnecting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function approve() {
    setConnecting(true);
    setError(null);
    try {
      const { code } = await api.approveDevice(token, request.challenge, request.device);
      window.location.assign(callbackUrl(request, { code }));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Unable to reach the server. Please try again.');
      setConnecting(false);
    }
  }

  return (
    <main className="relative z-10 flex min-h-screen items-center justify-center px-4 py-10 text-zinc-100">
      <div className="w-full max-w-md rounded-xl border border-white/[0.08] bg-[#111113] p-6">
        <BrandLogo />
        <h1 className="mt-6 text-lg font-semibold">Connect MyScrumMaster?</h1>
        <div className="mt-4 flex items-center gap-3 rounded-lg border border-white/[0.08] bg-[#09090B] p-4 text-xs">
          <MonitorSmartphone className="h-5 w-5 shrink-0 text-zinc-400" />
          <div className="min-w-0">
            <div className="font-medium break-words text-zinc-100">{request.device}</div>
            <div className="mt-0.5 break-words text-zinc-400">
              will use your account <span className="font-medium text-zinc-100">{user.email}</span>
            </div>
          </div>
        </div>
        <p className="mt-4 text-xs leading-relaxed text-zinc-400">
          Approve only if you just pressed “Sign in with browser” in the tray app or ran msm in a terminal. You can remove
          its access later under Tokens (PAT).
        </p>
        <p className="mt-2 text-xs leading-relaxed text-zinc-400">
          Keep the app or terminal open. If your browser cannot reach 127.0.0.1 after you approve, the app was closed or
          stopped waiting: start the sign-in there again.
        </p>
        {error && (
          <p role="alert" className="mt-4 text-xs text-red-400">
            {error}
          </p>
        )}
        <div className="mt-6 flex gap-2.5">
          <button
            type="button"
            disabled={connecting}
            onClick={() => void approve()}
            className="flex-1 rounded-lg bg-zinc-100 px-4 py-2.5 text-xs font-medium text-zinc-950 transition hover:bg-white disabled:opacity-60"
          >
            {connecting ? 'Connecting...' : 'Approve'}
          </button>
          <button
            type="button"
            disabled={connecting}
            onClick={() => window.location.assign(callbackUrl(request, { error: 'cancelled' }))}
            className="flex-1 rounded-lg border border-white/[0.1] px-4 py-2.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.2] hover:text-white disabled:opacity-60"
          >
            Cancel
          </button>
        </div>
        <button
          type="button"
          onClick={onSwitchAccount}
          className="mt-4 w-full text-center text-xs text-zinc-400 underline-offset-4 transition hover:text-zinc-200 hover:underline"
        >
          Use another account
        </button>
      </div>
    </main>
  );
}
