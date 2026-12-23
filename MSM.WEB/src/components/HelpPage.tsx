import { useState } from 'react';
import { BookOpen, Download, HelpCircle, Search } from 'lucide-react';
import { SpotlightCard } from './reactbits/SpotlightCard';
import { FAQ_ITEMS, type HelpCategory } from '../lib/siteContent';

const CATEGORIES: HelpCategory[] = [
  'All',
  'Setup & CLI',
  'Git & Privacy',
  'AI Agents & MCP',
  'Team & Projects',
  'Server & DB',
];

interface HelpContentProps {
  onOpenDownloads?: () => void;
  onOpenDocs?: () => void;
}

export function HelpContent({ onOpenDownloads, onOpenDocs }: HelpContentProps) {
  const [category, setCategory] = useState<HelpCategory>('All');
  const [query, setQuery] = useState('');

  const normalizedQuery = query.trim().toLowerCase();
  const filtered = FAQ_ITEMS.filter((item) => {
    const matchesCat = category === 'All' || item.category === category;
    const matchesQuery =
      !normalizedQuery ||
      item.question.toLowerCase().includes(normalizedQuery) ||
      item.answer.toLowerCase().includes(normalizedQuery) ||
      (item.tip?.toLowerCase().includes(normalizedQuery) ?? false);
    return matchesCat && matchesQuery;
  });

  return (
    <div className="space-y-6">
      {/* Filter & Search Bar */}
      <SpotlightCard className="p-4">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex flex-wrap gap-1.5">
            {CATEGORIES.map((cat) => {
              const active = category === cat;
              return (
                <button
                  key={cat}
                  type="button"
                  onClick={() => setCategory(cat)}
                  className={`rounded-lg px-3 py-1.5 text-xs font-medium transition ${
                    active
                      ? 'bg-white/[0.10] text-white'
                      : 'border border-white/[0.06] bg-[#09090B] text-zinc-400 hover:border-white/[0.14] hover:text-zinc-200'
                  }`}
                >
                  {cat}
                </button>
              );
            })}
          </div>

          <div className="relative w-full lg:w-72">
            <Search className="pointer-events-none absolute top-2.5 left-3 h-3.5 w-3.5 text-zinc-500" />
            <input
              type="text"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Search questions or commands..."
              className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-1.5 pr-3 pl-8 text-xs text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
            />
          </div>
        </div>
      </SpotlightCard>

      {/* FAQ Grid */}
      {filtered.length === 0 ? (
        <SpotlightCard className="p-8 text-center">
          <HelpCircle className="mx-auto mb-2 h-7 w-7 text-zinc-600" />
          <div className="text-sm font-medium text-zinc-200">No matching help articles found</div>
          <p className="mt-1 text-xs text-zinc-500">Clear your search query to browse all categories.</p>
        </SpotlightCard>
      ) : (
        <div key={category} className="msm-fade-up grid gap-4 md:grid-cols-2">
          {filtered.map((item) => (
            <SpotlightCard key={item.question} className="flex flex-col justify-between p-5">
              <div>
                <span className="inline-block rounded-md border border-white/[0.08] bg-[#09090B] px-2 py-0.5 text-[10px] font-medium text-zinc-400">
                  {item.category}
                </span>
                <h3 className="mt-2.5 text-sm font-medium leading-snug text-zinc-100">
                  {item.question}
                </h3>
                <p className="mt-2 text-xs leading-relaxed text-zinc-400">{item.answer}</p>
              </div>

              {item.tip && (
                <div className="mt-4 rounded-lg border border-white/[0.07] bg-[#09090B] px-3 py-2 font-mono text-[11px] text-zinc-300">
                  {item.tip}
                </div>
              )}
            </SpotlightCard>
          ))}
        </div>
      )}

      {/* Quick Cross-Navigation */}
      {(onOpenDownloads || onOpenDocs) && (
        <SpotlightCard className="p-5">
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div>
              <div className="text-sm font-medium text-zinc-100">More Resources</div>
              <p className="mt-0.5 text-xs text-zinc-400">
                Jump straight to installers or the detailed MCP &amp; CLI reference.
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-2.5">
              {onOpenDownloads && (
                <button
                  type="button"
                  onClick={onOpenDownloads}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.10] bg-white/[0.03] px-3.5 py-2 text-xs font-medium text-zinc-200 transition hover:border-white/[0.16] hover:bg-white/[0.07]"
                >
                  <Download className="h-3.5 w-3.5" />
                  Download &amp; Setup
                </button>
              )}
              {onOpenDocs && (
                <button
                  type="button"
                  onClick={onOpenDocs}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-zinc-100 px-3.5 py-2 text-xs font-medium text-zinc-950 transition hover:bg-white"
                >
                  <BookOpen className="h-3.5 w-3.5" />
                  Open Documentation
                </button>
              )}
            </div>
          </div>
        </SpotlightCard>
      )}
    </div>
  );
}
