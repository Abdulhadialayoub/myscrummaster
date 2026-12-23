interface BrandLogoProps {
  className?: string;
}

/**
 * Geometric Git branch-merge sync emblem representing parallel developers & AI agents
 * converging cleanly on a shared Project Brain without collision.
 */
export function BrandLogo({ className = 'h-4 w-4' }: BrandLogoProps) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className={className}
      aria-hidden="true"
    >
      {/* Left main trunk */}
      <path
        d="M7 5.5V18.5"
        stroke="currentColor"
        strokeWidth="1.75"
        strokeLinecap="round"
      />
      {/* Feature branch curving cleanly back into sync hub */}
      <path
        d="M17 7.5C17 11.5 12.5 11.5 12 12C11.5 12.5 7 12.5 7 16.5"
        stroke="currentColor"
        strokeWidth="1.75"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      {/* Origin & target commit nodes */}
      <circle cx="7" cy="5.5" r="2" fill="currentColor" />
      <circle cx="7" cy="18.5" r="2" fill="currentColor" />
      <circle cx="17" cy="6.5" r="2" stroke="currentColor" strokeWidth="1.75" />
      {/* Active central coordination node */}
      <circle cx="12" cy="12" r="2.1" fill="#34D399" />
    </svg>
  );
}
