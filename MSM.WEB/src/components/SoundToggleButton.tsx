import { Volume2, VolumeX } from 'lucide-react';
import { useSoundSettings } from '../hooks/useSoundSettings';

interface SoundToggleButtonProps {
  className?: string;
}

export function SoundToggleButton({ className = '' }: SoundToggleButtonProps) {
  const { soundEnabled, toggleSound } = useSoundSettings();
  const title = soundEnabled ? 'Mute notification sounds' : 'Unmute notification sounds';

  return (
    <button
      type="button"
      onClick={toggleSound}
      title={title}
      aria-label={title}
      className={`inline-flex items-center justify-center rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-xs font-medium transition hover:border-white/[0.16] hover:bg-white/[0.07] ${
        soundEnabled ? 'text-zinc-300 hover:text-white' : 'text-zinc-500 hover:text-zinc-200'
      } ${className}`}
    >
      {soundEnabled ? <Volume2 className="h-3.5 w-3.5 shrink-0" /> : <VolumeX className="h-3.5 w-3.5 shrink-0" />}
    </button>
  );
}
