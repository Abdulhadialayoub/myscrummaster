import { useTheme } from '../../hooks/useTheme';
import { HeroFlowGraph } from './HeroFlowGraph';

interface AuroraBackgroundProps {
  variant?: 'hero' | 'dashboard';
  showFlow?: boolean;
}

export function AuroraBackground({
  variant = 'hero',
  showFlow,
}: AuroraBackgroundProps) {
  const { isLight } = useTheme();
  const isHero = variant === 'hero';
  const renderFlow = showFlow ?? isHero;

  return (
    <>
      <div
        aria-hidden="true"
        className="msm-aurora-layer pointer-events-none fixed inset-0 z-0 overflow-hidden select-none"
      >
        {/* 1. Horizon Spotlight Beam */}
        <div
          className="msm-beam-drift msm-aurora-beam absolute -top-44 left-1/2 h-[540px] w-[1150px] -translate-x-1/2 rounded-full blur-3xl"
          style={{
            background: isLight
              ? isHero
                ? 'radial-gradient(ellipse 60% 55% at 50% 35%, rgba(9, 9, 11, 0.055), rgba(113, 113, 122, 0.025) 48%, transparent 75%)'
                : 'radial-gradient(ellipse 60% 55% at 50% 30%, rgba(9, 9, 11, 0.03), rgba(113, 113, 122, 0.015) 48%, transparent 75%)'
              : isHero
                ? 'radial-gradient(ellipse 60% 55% at 50% 35%, rgba(255, 255, 255, 0.11), rgba(161, 161, 170, 0.05) 48%, transparent 75%)'
                : 'radial-gradient(ellipse 60% 55% at 50% 30%, rgba(255, 255, 255, 0.055), rgba(161, 161, 170, 0.02) 48%, transparent 75%)',
          }}
        />

        {/* 2. Top Horizon Hairline Glow */}
        <div
          className="absolute inset-x-0 top-0 h-px"
          style={{
            background: isLight
              ? 'linear-gradient(90deg, transparent 5%, rgba(9, 9, 11, 0.14) 50%, transparent 95%)'
              : 'linear-gradient(90deg, transparent 5%, rgba(255, 255, 255, 0.16) 50%, transparent 95%)',
          }}
        />

        {/* 3. Precision 48px Architectural Grid */}
        <div
          className="msm-grid-bg absolute inset-0"
          style={{ opacity: isHero ? 1 : 0.45 }}
        />

        {/* 4. Soft Radial Vignette */}
        <div
          className="absolute inset-0"
          style={{
            background: isLight
              ? 'radial-gradient(ellipse 85% 80% at 50% 45%, transparent 45%, rgba(244, 244, 245, 0.85) 100%)'
              : 'radial-gradient(ellipse 85% 80% at 50% 45%, transparent 45%, rgba(9, 9, 11, 0.82) 100%)',
          }}
        />
      </div>

      {/* 5. Document-anchored hero story of how MSM works */}
      {isHero && renderFlow && (
        <div
          aria-hidden="true"
          className="msm-aurora-graph pointer-events-none absolute inset-x-0 top-14 z-0 hidden overflow-hidden select-none sm:block"
        >
          <div
            className="mx-auto h-[660px] max-w-[1680px]"
            style={{
              maskImage:
                'radial-gradient(ellipse 86% 78% at 50% 34%, #000 42%, transparent 98%)',
              WebkitMaskImage:
                'radial-gradient(ellipse 86% 78% at 50% 34%, #000 42%, transparent 98%)',
            }}
          >
            <HeroFlowGraph />
          </div>
        </div>
      )}
    </>
  );
}
