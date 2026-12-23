import { AlertTriangle, LogOut, RefreshCw } from 'lucide-react';

export function SessionSkeleton() {
  return (
    <div
      aria-busy="true"
      aria-label="Verifying session"
      className="flex min-h-screen bg-[#09090B] text-zinc-100"
    >
      <aside className="hidden w-60 shrink-0 border-r border-white/[0.07] bg-[#0C0C0E] p-4 lg:block">
        <div className="animate-pulse space-y-6">
          <div className="flex items-center gap-2.5">
            <div className="h-8 w-8 rounded-lg bg-white/[0.07]" />
            <div className="space-y-1.5">
              <div className="h-3.5 w-24 rounded bg-white/[0.08]" />
              <div className="h-2.5 w-16 rounded bg-white/[0.05]" />
            </div>
          </div>
          <div className="h-9 rounded-lg bg-white/[0.05]" />
          <div className="space-y-2">
            {[0, 1, 2, 3, 4, 5].map((i) => (
              <div key={i} className="h-8 rounded-lg bg-white/[0.04]" />
            ))}
          </div>
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="border-b border-white/[0.06] px-5 py-4 sm:px-8">
          <div className="flex animate-pulse items-center justify-between">
            <div className="space-y-1.5">
              <div className="h-4 w-36 rounded bg-white/[0.08]" />
              <div className="h-3 w-52 rounded bg-white/[0.05]" />
            </div>
            <div className="h-8 w-24 rounded-lg bg-white/[0.06]" />
          </div>
        </header>

        <main className="flex-1 space-y-5 px-5 py-6 sm:px-8">
          <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
            {[0, 1, 2, 3].map((i) => (
              <div key={i} className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-4">
                <div className="h-3 w-24 rounded bg-white/[0.07]" />
                <div className="mt-3 h-7 w-12 rounded bg-white/[0.09]" />
              </div>
            ))}
          </div>
          <div className="grid gap-5 xl:grid-cols-12">
            <div className="h-56 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] xl:col-span-8" />
            <div className="h-56 animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] xl:col-span-4" />
          </div>
        </main>
      </div>
    </div>
  );
}

interface SessionErrorProps {
  message: string;
  onRetry: () => void;
  onSignOut: () => void;
}

export function SessionError({ message, onRetry, onSignOut }: SessionErrorProps) {
  return (
    <div className="flex min-h-screen items-center justify-center bg-[#09090B] px-4 text-zinc-100">
      <div className="w-full max-w-md rounded-xl border border-white/[0.08] bg-[#111113] p-6 text-center">
        <AlertTriangle className="mx-auto mb-3 h-7 w-7 text-amber-400" />
        <h1 className="text-base font-semibold text-zinc-100">Unable to connect to the server</h1>
        <p className="mt-2 text-sm text-zinc-400">{message}</p>
        <div className="mt-5 flex items-center justify-center gap-2.5">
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
    </div>
  );
}
