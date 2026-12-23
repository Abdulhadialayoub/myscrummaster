import { useTheme } from '../../hooks/useTheme';

interface AuroraBackgroundProps {
  variant?: 'hero' | 'dashboard';
  showGitGraph?: boolean;
}

interface HeroDiffBadge {
  nodeX: number;
  x: number;
  y: number;
  width: number;
  added: string;
  removed: string;
  greenBlocks: number;
  redBlocks: number;
  tickFromY: number;
  tickToY: number;
  delay: string;
  accent?: boolean;
}

const HERO_DIFF_BADGES: HeroDiffBadge[] = [
  {
    nodeX: 250,
    x: 202,
    y: 48,
    width: 96,
    added: '+84',
    removed: '-12',
    greenBlocks: 3,
    redBlocks: 1,
    tickFromY: 70,
    tickToY: 82,
    delay: '-0.8s',
  },
  {
    nodeX: 110,
    x: 66,
    y: 168,
    width: 88,
    added: '+26',
    removed: '-4',
    greenBlocks: 3,
    redBlocks: 1,
    tickFromY: 168,
    tickToY: 156,
    delay: '-3.1s',
  },
  {
    nodeX: 215,
    x: 164,
    y: 298,
    width: 102,
    added: '+142',
    removed: '-38',
    greenBlocks: 2,
    redBlocks: 2,
    tickFromY: 298,
    tickToY: 286,
    delay: '-5.2s',
  },
  {
    nodeX: 1165,
    x: 1120,
    y: 52,
    width: 90,
    added: '+53',
    removed: '-9',
    greenBlocks: 3,
    redBlocks: 1,
    tickFromY: 74,
    tickToY: 86,
    delay: '-2.0s',
  },
  {
    nodeX: 1300,
    x: 1248,
    y: 104,
    width: 104,
    added: '+118',
    removed: '-21',
    greenBlocks: 3,
    redBlocks: 1,
    tickFromY: 126,
    tickToY: 138,
    delay: '-4.2s',
    accent: true,
  },
  {
    nodeX: 1190,
    x: 1146,
    y: 300,
    width: 88,
    added: '+19',
    removed: '-7',
    greenBlocks: 2,
    redBlocks: 2,
    tickFromY: 300,
    tickToY: 288,
    delay: '-6.0s',
  },
];

export function AuroraBackground({
  variant = 'hero',
  showGitGraph,
}: AuroraBackgroundProps) {
  const { isLight } = useTheme();
  const isHero = variant === 'hero';
  const renderGitGraph = showGitGraph ?? isHero;

  const trackPrimary = isLight ? 'rgba(9,9,11,0.12)' : 'rgba(255,255,255,0.08)';
  const trackSecondary = isLight ? 'rgba(9,9,11,0.10)' : 'rgba(255,255,255,0.065)';
  const trackDashed = isLight ? 'rgba(9,9,11,0.09)' : 'rgba(255,255,255,0.06)';
  const pulseWhite = isLight ? 'rgba(9,9,11,0.34)' : 'rgba(255,255,255,0.36)';
  const pulseSoft = isLight ? 'rgba(9,9,11,0.24)' : 'rgba(255,255,255,0.28)';
  const pulseEmerald = isLight ? 'rgba(5,150,105,0.55)' : 'rgba(52,211,153,0.45)';
  const pulseRose = isLight ? 'rgba(225,29,72,0.34)' : 'rgba(251,113,133,0.30)';
  const nodeFill = isLight ? '#F4F4F5' : '#09090B';
  const nodeStroke = isLight ? 'rgba(9,9,11,0.32)' : 'rgba(255,255,255,0.28)';
  const nodeStrokeSoft = isLight ? 'rgba(9,9,11,0.22)' : 'rgba(255,255,255,0.20)';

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

      {/* 5. Document-anchored Hero Git Branch & Diff Graph */}
      {isHero && renderGitGraph && (
        <div
          aria-hidden="true"
          className="msm-aurora-graph pointer-events-none absolute inset-x-0 top-14 z-0 overflow-hidden select-none"
        >
          <div
            className="mx-auto h-[660px] max-w-[1680px] opacity-55 sm:opacity-100"
            style={{
              maskImage:
                'radial-gradient(ellipse 86% 78% at 50% 34%, #000 42%, transparent 98%)',
              WebkitMaskImage:
                'radial-gradient(ellipse 86% 78% at 50% 34%, #000 42%, transparent 98%)',
            }}
          >
            <svg
              viewBox="0 0 1440 620"
              fill="none"
              xmlns="http://www.w3.org/2000/svg"
              className="h-full w-full"
              preserveAspectRatio="xMidYMin slice"
            >
              {/* Base static Git branch tracks */}
              <path
                d="M -20 150 H 250 C 310 150 320 220 385 220 H 520"
                stroke={trackPrimary}
                strokeWidth="1.25"
              />
              <path
                d="M 110 150 C 175 150 185 88 250 88 H 430"
                stroke={trackSecondary}
                strokeWidth="1.25"
              />
              <path
                d="M 70 150 C 135 150 145 280 215 280 H 410"
                stroke={trackDashed}
                strokeWidth="1.25"
                strokeDasharray="4 6"
              />

              <path
                d="M 920 220 H 1055 C 1120 220 1130 145 1195 145 H 1460"
                stroke={trackPrimary}
                strokeWidth="1.25"
              />
              <path
                d="M 1010 92 H 1165 C 1225 92 1245 145 1300 145"
                stroke={trackSecondary}
                strokeWidth="1.25"
              />
              <path
                d="M 1030 282 H 1190 C 1255 282 1270 145 1335 145"
                stroke={trackDashed}
                strokeWidth="1.25"
                strokeDasharray="4 6"
              />

              {/* Flowing animated commit signals */}
              <path
                d="M -20 150 H 250 C 310 150 320 220 385 220 H 520"
                stroke={pulseWhite}
                strokeWidth="1.5"
                strokeLinecap="round"
                className="msm-git-pulse"
              />
              <path
                d="M 110 150 C 175 150 185 88 250 88 H 430"
                stroke={pulseSoft}
                strokeWidth="1.4"
                strokeLinecap="round"
                className="msm-git-pulse-slow"
                style={{ animationDelay: '-2.5s' }}
              />
              <path
                d="M 920 220 H 1055 C 1120 220 1130 145 1195 145 H 1460"
                stroke={pulseWhite}
                strokeWidth="1.5"
                strokeLinecap="round"
                className="msm-git-pulse"
                style={{ animationDelay: '-4s' }}
              />
              <path
                d="M 1010 92 H 1165 C 1225 92 1245 145 1300 145"
                stroke={pulseEmerald}
                strokeWidth="1.4"
                strokeLinecap="round"
                className="msm-git-pulse-slow"
                style={{ animationDelay: '-1.5s' }}
              />
              <path
                d="M 70 150 C 135 150 145 280 215 280 H 410"
                stroke={pulseRose}
                strokeWidth="1.35"
                strokeLinecap="round"
                className="msm-git-pulse-slow"
                style={{ animationDelay: '-5.8s' }}
              />
              <path
                d="M 1030 282 H 1190 C 1255 282 1270 145 1335 145"
                stroke={pulseSoft}
                strokeWidth="1.35"
                strokeLinecap="round"
                className="msm-git-pulse-slow"
                style={{ animationDelay: '-3.4s' }}
              />

              {/* Subtle commit & merge nodes */}
              <circle cx="110" cy="150" r="3" fill={nodeFill} stroke={nodeStroke} strokeWidth="1.5" />
              <circle cx="250" cy="88" r="3" fill={nodeFill} stroke={nodeStroke} strokeWidth="1.5" />
              <circle cx="215" cy="280" r="2.8" fill={nodeFill} stroke={nodeStrokeSoft} strokeWidth="1.4" />
              <circle
                cx="385"
                cy="220"
                r="3.5"
                fill={isLight ? 'rgba(9,9,11,0.28)' : 'rgba(255,255,255,0.26)'}
                className="msm-git-node"
              />

              <circle cx="1055" cy="220" r="3.2" fill={nodeFill} stroke={nodeStroke} strokeWidth="1.5" />
              <circle cx="1165" cy="92" r="3" fill={nodeFill} stroke={nodeStroke} strokeWidth="1.5" />
              <circle cx="1190" cy="282" r="2.8" fill={nodeFill} stroke={nodeStrokeSoft} strokeWidth="1.4" />
              <circle
                cx="1300"
                cy="145"
                r="3.8"
                fill={isLight ? 'rgba(5,150,105,0.75)' : 'rgba(52,211,153,0.65)'}
                className="msm-git-node"
              />

              {/* Subtle Git diff line-count badges (+added / -removed) on outer flanks */}
              <g className="hidden md:block">
                {HERO_DIFF_BADGES.map((badge) => {
                  const blocksStartX = badge.x + badge.width - 26;
                  return (
                    <g
                      key={`${badge.nodeX}-${badge.y}`}
                      className="msm-diff-badge"
                      style={{ animationDelay: badge.delay }}
                    >
                      <line
                        x1={badge.nodeX}
                        y1={badge.tickFromY}
                        x2={badge.nodeX}
                        y2={badge.tickToY}
                        stroke={isLight ? 'rgba(9,9,11,0.16)' : 'rgba(255,255,255,0.12)'}
                        strokeWidth="1"
                      />
                      <rect
                        x={badge.x}
                        y={badge.y}
                        width={badge.width}
                        height="22"
                        rx="6"
                        fill={isLight ? 'rgba(255,255,255,0.92)' : 'rgba(17,17,19,0.78)'}
                        stroke={
                          badge.accent
                            ? isLight
                              ? 'rgba(5,150,105,0.34)'
                              : 'rgba(52,211,153,0.26)'
                            : isLight
                              ? 'rgba(9,9,11,0.12)'
                              : 'rgba(255,255,255,0.09)'
                        }
                        strokeWidth="1"
                      />
                      <text
                        x={badge.x + 8}
                        y={badge.y + 14.5}
                        fontSize="10.5"
                        fontFamily="'JetBrains Mono', ui-monospace, monospace"
                        fontWeight="500"
                      >
                        <tspan fill={isLight ? '#047857' : 'rgba(52,211,153,0.88)'}>
                          {badge.added}
                        </tspan>
                        <tspan fill={isLight ? 'rgba(113,113,122,0.55)' : 'rgba(161,161,170,0.45)'}>
                          {' '}
                        </tspan>
                        <tspan fill={isLight ? '#be123c' : 'rgba(251,113,133,0.82)'}>
                          {badge.removed}
                        </tspan>
                      </text>
                      {[0, 1, 2, 3].map((idx) => {
                        const isGreen = idx < badge.greenBlocks;
                        const isRed = !isGreen && idx < badge.greenBlocks + badge.redBlocks;
                        const blockFill = isGreen
                          ? isLight
                            ? 'rgba(5,150,105,0.78)'
                            : 'rgba(52,211,153,0.72)'
                          : isRed
                            ? isLight
                              ? 'rgba(225,29,72,0.72)'
                              : 'rgba(251,113,133,0.68)'
                            : isLight
                              ? 'rgba(9,9,11,0.12)'
                              : 'rgba(255,255,255,0.12)';
                        return (
                          <rect
                            key={idx}
                            x={blocksStartX + idx * 5}
                            y={badge.y + 9}
                            width="3.5"
                            height="3.5"
                            rx="0.8"
                            fill={blockFill}
                          />
                        );
                      })}
                    </g>
                  );
                })}
              </g>
            </svg>
          </div>
        </div>
      )}
    </>
  );
}
