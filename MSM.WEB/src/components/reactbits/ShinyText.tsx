interface ShinyTextProps {
  text: string;
  disabled?: boolean;
  className?: string;
}

export function ShinyText({ text, disabled = false, className = '' }: ShinyTextProps) {
  return (
    <span className={`${disabled ? 'text-slate-400' : 'msm-shiny-text'} ${className}`}>
      {text}
    </span>
  );
}
