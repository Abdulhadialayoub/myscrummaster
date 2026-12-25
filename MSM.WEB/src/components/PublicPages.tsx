import { DocsContent } from './DocsPage';
import { DownloadsAndSetupPanel } from './DownloadsAndSetupPanel';
import { HelpContent } from './HelpPage';
import { PublicLayout, type PublicPageKey } from './PublicLayout';
import { UpdateList } from './UpdateList';
import { UPDATES } from '../lib/updates';

export type ContentPageKey = Exclude<PublicPageKey, 'home'>;

interface PublicPagesProps {
  page: ContentPageKey;
  isAuthenticated: boolean;
  onNavigatePage: (page: PublicPageKey) => void;
  onEnterDashboard: () => void;
  onOpenAuth: () => void;
}

const PAGE_INTRO: Record<ContentPageKey, { title: string; description: string }> = {
  download: {
    title: 'Download & Setup',
    description: 'Download one Windows app. It helps you sign in, add your project, and connect your AI tools.',
  },
  docs: {
    title: 'Documentation & Architecture Guide',
    description:
      'Quickstart guide, 100% read-only Git privacy guarantee, AI agent tools, and CLI reference.',
  },
  updates: {
    title: 'What’s New',
    description: 'New features, improvements, and fixes, newest first.',
  },
  help: {
    title: 'Help Center & FAQ',
    description: 'Quick answers for setup, Git privacy, IDE MCP integration, and database verification.',
  },
};

/** The Download, Docs, What's New, and Help pages: one shared frame with different content. */
export function PublicPages({
  page,
  isAuthenticated,
  onNavigatePage,
  onEnterDashboard,
  onOpenAuth,
}: PublicPagesProps) {
  const intro = PAGE_INTRO[page];

  return (
    <PublicLayout
      activePage={page}
      isAuthenticated={isAuthenticated}
      onNavigatePage={onNavigatePage}
      onEnterDashboard={onEnterDashboard}
      onOpenAuth={onOpenAuth}
    >
      <div className="py-12 md:py-16">
        <div data-page-stagger="" className="mb-8 max-w-2xl">
          <h1 className="text-2xl font-semibold tracking-tight text-zinc-50 sm:text-3xl">{intro.title}</h1>
          <p className="mt-2 text-sm text-zinc-400">{intro.description}</p>
        </div>
        <div data-page-stagger="">
          {page === 'download' && (
            <DownloadsAndSetupPanel />
          )}
          {page === 'docs' && (
            <DocsContent
              onOpenDownloads={() => onNavigatePage('download')}
              onOpenHelp={() => onNavigatePage('help')}
            />
          )}
          {page === 'updates' && <UpdateList updates={UPDATES} />}
          {page === 'help' && (
            <HelpContent
              onOpenDownloads={() => onNavigatePage('download')}
              onOpenDocs={() => onNavigatePage('docs')}
            />
          )}
        </div>
      </div>
    </PublicLayout>
  );
}
