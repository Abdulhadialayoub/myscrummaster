import { useEffect, useState } from 'react';
import { RefreshCw, WifiOff } from 'lucide-react';
import type { HubState } from '../../lib/types';

/** Stays on screen while live updates do not arrive. The app connects again by itself. */
export function ConnectionNotice({ hubState }: { hubState: HubState }) {
  const [online, setOnline] = useState(navigator.onLine);

  useEffect(() => {
    const update = () => setOnline(navigator.onLine);
    window.addEventListener('online', update);
    window.addEventListener('offline', update);
    return () => {
      window.removeEventListener('online', update);
      window.removeEventListener('offline', update);
    };
  }, []);

  if (online && (hubState === 'connected' || hubState === 'connecting')) return null;

  const Icon = online ? RefreshCw : WifiOff;
  return (
    <div className="msm-notice pointer-events-none fixed inset-x-4 bottom-5 z-40 flex justify-center">
      <div
        role="status"
        className="flex items-center gap-3 rounded-xl border border-amber-500/30 bg-[#111113] px-4 py-3 text-xs shadow-2xl"
      >
        <Icon className={`h-4 w-4 shrink-0 text-amber-400 ${online ? 'animate-spin motion-reduce:animate-none' : ''}`} />
        <div>
          <div className="font-medium text-zinc-100">{online ? 'Connecting to the server again...' : 'You are offline'}</div>
          <div className="mt-0.5 text-zinc-400">You see the last loaded data. Live updates are paused.</div>
        </div>
      </div>
    </div>
  );
}
