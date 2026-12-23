import { useTheme } from '../../hooks/useTheme';
import { AGENTS } from '../AgentIcon';
import { BrandLogo } from '../BrandLogo';

/** Seconds between the four steps; the CSS loop (`msm-flow-*`) lasts four of them. */
const STEP_SECONDS = 3;

interface FlowStep {
  title: string;
  detail: string;
  /** Agent logo; the status dot is shown when it is missing. */
  agent?: string;
  tone: 'neutral' | 'conflict' | 'clear';
  x: number;
  y: number;
  /** Route of the signal, drawn in the direction it travels. */
  path: string;
}

// Two agents pick the same file, MSM warns them, and one moves to another task.
// The routes stay in the side gutters and above the headline, clear of the text.
const STEPS: FlowStep[] = [
  {
    title: 'Ann · Claude',
    detail: 'editing login.ts',
    agent: 'claude',
    tone: 'neutral',
    x: 132,
    y: 104,
    path: 'M 278 128 H 280 Q 292 128 292 116 V 62 Q 292 50 304 50 H 702',
  },
  {
    title: 'Ben · Cursor',
    detail: 'editing login.ts',
    agent: 'cursor',
    tone: 'neutral',
    x: 132,
    y: 264,
    path: 'M 278 288 H 280 Q 292 288 292 276 V 62 Q 292 50 304 50 H 702',
  },
  {
    title: 'Same file found',
    detail: 'login.ts: Ann, Ben',
    tone: 'conflict',
    x: 1162,
    y: 104,
    path: 'M 738 50 H 1136 Q 1148 50 1148 62 V 116 Q 1148 128 1160 128 H 1162',
  },
  {
    title: 'No overlap',
    detail: 'Ben moves to cart.ts',
    tone: 'clear',
    x: 1162,
    y: 264,
    path: 'M 738 50 H 1136 Q 1148 50 1148 62 V 276 Q 1148 288 1160 288 H 1162',
  },
];

/** Hero backdrop that plays how MSM works: agents report, MSM compares, the team is told. */
export function HeroFlowGraph() {
  const { isLight } = useTheme();
  const ink = (alpha: number) => (isLight ? `rgba(9,9,11,${alpha})` : `rgba(255,255,255,${alpha})`);
  const surface = isLight ? '#FFFFFF' : '#111113';
  const tones = {
    neutral: ink(0.6),
    conflict: isLight ? '#E11D48' : '#FB7185',
    clear: isLight ? '#059669' : '#34D399',
  };

  return (
    <svg viewBox="0 0 1440 620" fill="none" className="h-full w-full" preserveAspectRatio="xMidYMin slice">
      {STEPS.map((step) => (
        <path key={step.title} d={step.path} stroke={ink(0.1)} strokeWidth="1.25" />
      ))}
      {STEPS.map((step, index) => (
        <path
          key={step.title}
          d={step.path}
          pathLength={1}
          stroke={tones[step.tone]}
          strokeWidth="1.75"
          strokeLinecap="round"
          className="msm-flow-signal"
          style={{ animationDelay: `${index * STEP_SECONDS}s` }}
        />
      ))}

      {/* MSM hub */}
      <circle cx="720" cy="50" r="18" fill={surface} stroke={ink(0.18)} />
      <svg x="710" y="40" width="20" height="20" color={ink(0.85)}>
        <BrandLogo className="h-full w-full" />
      </svg>

      {/* The cards need the side gutters, which only wide screens have. */}
      <g className="hidden xl:block">
        {STEPS.map((step, index) => {
          const agent = AGENTS.find((a) => a.key === step.agent);
          return (
            <g
              key={step.title}
              className="msm-flow-card"
              style={{ animationDelay: `${index * STEP_SECONDS}s` }}
            >
              <rect
                x={step.x}
                y={step.y}
                width="146"
                height="48"
                rx="9"
                fill={surface}
                stroke={step.tone === 'neutral' ? ink(0.16) : tones[step.tone]}
                strokeOpacity={step.tone === 'neutral' ? 1 : 0.5}
              />
              {agent ? (
                <path
                  d={agent.path}
                  fill={ink(0.8)}
                  fillRule="evenodd"
                  transform={`translate(${step.x + 10} ${step.y + 9}) scale(0.54)`}
                />
              ) : (
                <circle cx={step.x + 15} cy={step.y + 16} r="3.5" fill={tones[step.tone]} />
              )}
              <text x={step.x + 29} y={step.y + 20} fontSize="11.5" fontWeight="600" fill={ink(0.9)}>
                {step.title}
              </text>
              <text
                x={step.x + 11}
                y={step.y + 37}
                fontSize="10"
                fontFamily="'JetBrains Mono', ui-monospace, monospace"
                fill={ink(0.6)}
              >
                {step.detail}
              </text>
            </g>
          );
        })}
      </g>
    </svg>
  );
}
