import { useEffect, useRef } from 'react';
import gsap from 'gsap';

interface CountUpProps {
  value: number;
  className?: string;
  duration?: number;
}

export function CountUp({ value, className = '', duration = 0.55 }: CountUpProps) {
  const spanRef = useRef<HTMLSpanElement>(null);
  const previousRef = useRef<number>(0);

  useEffect(() => {
    const el = spanRef.current;
    if (!el) return;

    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      el.textContent = String(value);
      previousRef.current = value;
      return;
    }

    const counter = { current: previousRef.current };
    const ctx = gsap.context(() => {
      gsap.to(counter, {
        current: value,
        duration,
        ease: 'power2.out',
        onUpdate: () => {
          if (spanRef.current) {
            spanRef.current.textContent = String(Math.round(counter.current));
          }
        },
        onComplete: () => {
          previousRef.current = value;
        },
      });
    }, spanRef);

    return () => ctx.revert();
  }, [value, duration]);

  return (
    <span ref={spanRef} className={`tabular-nums ${className}`}>
      {value}
    </span>
  );
}
