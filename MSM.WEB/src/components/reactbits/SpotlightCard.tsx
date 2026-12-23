import { useRef, type HTMLAttributes, type MouseEvent, type ReactNode } from 'react';

interface SpotlightCardProps extends HTMLAttributes<HTMLDivElement> {
  children: ReactNode;
  spotlightColor?: string;
}

export function SpotlightCard({
  children,
  className = '',
  spotlightColor = 'var(--msm-spotlight)',
  ...rest
}: SpotlightCardProps) {
  const cardRef = useRef<HTMLDivElement>(null);
  const overlayRef = useRef<HTMLDivElement>(null);

  function handleMouseMove(e: MouseEvent<HTMLDivElement>) {
    const el = cardRef.current;
    const overlay = overlayRef.current;
    if (!el || !overlay) return;
    const rect = el.getBoundingClientRect();
    overlay.style.setProperty('--mx', `${e.clientX - rect.left}px`);
    overlay.style.setProperty('--my', `${e.clientY - rect.top}px`);
  }

  return (
    <div
      ref={cardRef}
      onMouseMove={handleMouseMove}
      className={`group msm-spotlight-card relative overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113] transition-colors hover:border-white/[0.15] ${className}`}
      {...rest}
    >
      <div
        ref={overlayRef}
        aria-hidden="true"
        className="pointer-events-none absolute -inset-px opacity-0 transition-opacity duration-300 group-hover:opacity-100"
        style={{
          background: `radial-gradient(380px circle at var(--mx, 50%) var(--my, 50%), ${spotlightColor}, transparent 65%)`,
        }}
      />
      <div className="relative z-10">{children}</div>
    </div>
  );
}
