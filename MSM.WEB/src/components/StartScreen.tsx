import { useEffect, useState } from 'react';
import { LogOut, RefreshCw } from 'lucide-react';

/** After this long without an answer, the text says what the app waits for. */
const SLOW_MS = 4000;

interface StartScreenProps {
  /** Why the app could not open; without it, the app is still opening. */
  error?: string | null;
  onRetry?: () => void;
  onSignOut?: () => void;
}

/** Shown while the app opens. The logo draws itself; when the server cannot be reached, it stops and turns amber. */
export function StartScreen({ error, onRetry, onSignOut }: StartScreenProps) {
  const [slow, setSlow] = useState(false);

  useEffect(() => {
    if (error) return;
    const timer = window.setTimeout(() => setSlow(true), SLOW_MS);
    return () => window.clearTimeout(timer);
  }, [error]);

  return (
    <div className="flex min-h-screen flex-col items-center justify-center bg-[#09090B] px-6 text-center text-zinc-100">
      <svg viewBox="0 0 24 24" fill="none" aria-hidden="true" className="h-24 w-24 overflow-visible">
        {/* The same shapes as BrandLogo, as two paths so that both branches draw at once. */}
        {['M4.5 19V6.5L9 11.5', 'M19.5 19V6.5L15 11.5'].map((path) => (
          <path
            key={path}
            d={path}
            pathLength={1}
            stroke="currentColor"
            strokeWidth="2.5"
            strokeLinecap="round"
            strokeLinejoin="round"
            className="msm-start-branch"
          />
        ))}
        {!error && <circle cx="12" cy="16" r="2.5" fill="#34D399" className="msm-start-ring" />}
        <circle cx="12" cy="16" r="2.5" fill={error ? '#FBBF24' : '#34D399'} className="msm-start-hub" />
      </svg>

      {error ? (
        <div role="alert" className="msm-fade-up mt-8 max-w-md">
          <h1 className="text-base font-semibold">{navigator.onLine ? 'Unable to connect to the server' : 'You are offline'}</h1>
          <p className="mt-2 text-sm leading-relaxed text-zinc-400">
            {navigator.onLine ? error : 'Check your internet connection. You stay signed in, and the app opens again when you are back.'}
          </p>
          <div className="mt-6 flex items-center justify-center gap-2.5">
            <button
              type="button"
              onClick={onRetry}
              className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Try Again
            </button>
            <button
              type="button"
              onClick={onSignOut}
              className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.1] px-3.5 py-2 text-xs font-medium text-zinc-300 transition hover:border-white/[0.2] hover:text-white"
            >
              <LogOut className="h-3.5 w-3.5" />
              Sign Out
            </button>
          </div>
        </div>
      ) : (
        <div role="status" className="mt-8">
          <div className="text-lg font-semibold tracking-tight">MyScrumMaster</div>
          <div key={String(slow)} className="msm-fade-up mt-1.5 text-sm text-zinc-400">
            {slow ? 'Still connecting to your server...' : 'Opening your workspace...'}
          </div>
        </div>
      )}
    </div>
  );
}
