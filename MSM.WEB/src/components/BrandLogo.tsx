interface BrandLogoProps {
  className?: string;
}

/**
 * An "M" made of two branches (two developers) that meet at the shared MSM hub.
 * Keep `public/favicon.svg`, `StartScreen.tsx`, `MSM.TRAY/Theme.cs`, and `MSM.CLI/Concrete/BrowserSignIn.cs` in step with these shapes.
 */
export function BrandLogo({ className = 'h-4 w-4' }: BrandLogoProps) {
  return (
    <svg viewBox="0 0 24 24" fill="none" className={className} aria-hidden="true">
      <path
        d="M4.5 19V6.5L9 11.5M19.5 19V6.5L15 11.5"
        stroke="currentColor"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      <circle cx="12" cy="16" r="2.5" fill="#34D399" />
    </svg>
  );
}
