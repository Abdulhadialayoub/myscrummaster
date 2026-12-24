import { SpotlightCard } from '../reactbits/SpotlightCard';
import type { GuideBlock } from './guides';

export function GuideCards({ blocks }: { blocks: GuideBlock[] }) {
  return blocks.map((block) => {
    const List = block.ordered ? 'ol' : 'ul';
    return (
      <SpotlightCard key={block.title} className="p-6">
        <h3 className="text-sm font-semibold text-zinc-100">{block.title}</h3>
        <p className="mt-1.5 text-xs leading-relaxed text-zinc-400">{block.text}</p>
        <List className="mt-4 grid gap-3 sm:grid-cols-2">
          {block.points.map((point, index) => (
            <li key={point.name} className="min-w-0 rounded-xl border border-white/[0.07] bg-[#09090B] p-4 text-xs">
              <div className="font-medium break-words text-zinc-200">
                {block.ordered && <span className="mr-2 font-mono text-zinc-500">{index + 1}</span>}
                {point.name}
              </div>
              <p className="mt-1.5 leading-relaxed text-zinc-400">{point.text}</p>
            </li>
          ))}
        </List>
      </SpotlightCard>
    );
  });
}
