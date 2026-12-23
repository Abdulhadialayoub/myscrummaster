import { Moon, Sun } from 'lucide-react';
import { useTheme } from '../hooks/useTheme';

interface ThemeToggleButtonProps {
  showLabel?: boolean;
  className?: string;
}

export function ThemeToggleButton({ showLabel = false, className = '' }: ThemeToggleButtonProps) {
  const { isLight, toggleTheme } = useTheme();
  const label = isLight ? 'Dark Mode' : 'Light Mode';
  const title = isLight ? 'Switch to dark mode' : 'Switch to light mode';

  return (
    <button
      type="button"
      onClick={toggleTheme}
      title={title}
      aria-label={title}
      className={`inline-flex items-center justify-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-2.5 py-1.5 text-xs font-medium text-zinc-300 transition hover:border-white/[0.16] hover:bg-white/[0.07] hover:text-white ${className}`}
    >
      {isLight ? <Moon className="h-3.5 w-3.5 shrink-0" /> : <Sun className="h-3.5 w-3.5 shrink-0" />}
      {showLabel && <span>{label}</span>}
    </button>
  );
}
