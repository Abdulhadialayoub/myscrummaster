import { useEffect, useRef } from 'react';
import gsap from 'gsap';

interface BlurTextProps {
  text: string;
  className?: string;
  delay?: number;
}

export function BlurText({ text, className = '', delay = 0 }: BlurTextProps) {
  const containerRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        '[data-blur-word]',
        { opacity: 0, y: 8, filter: 'blur(6px)' },
        {
          opacity: 1,
          y: 0,
          filter: 'blur(0px)',
          duration: 0.45,
          stagger: 0.06,
          delay,
          ease: 'power3.out',
          clearProps: 'filter,transform',
        }
      );
    }, container);

    return () => ctx.revert();
  }, [text, delay]);

  const words = text.split(' ');
  return (
    <span ref={containerRef} className={`inline-flex flex-wrap gap-x-[0.25em] ${className}`}>
      {words.map((word, index) => (
        <span key={`${word}-${index}`} data-blur-word="" className="inline-block">
          {word}
        </span>
      ))}
    </span>
  );
}
