import type { ReactNode } from 'react';
import { DocsContent } from './DocsPage';
import { DownloadsAndSetupPanel } from './DownloadsAndSetupPanel';
import { HelpContent } from './HelpPage';
import { PublicLayout, type PublicPageKey } from './PublicLayout';

export type ContentPageKey = Exclude<PublicPageKey, 'home'>;

interface PublicPagesProps {
  page: ContentPageKey;
  isAuthenticated: boolean;
  authToken: string | null;
  onNavigatePage: (page: PublicPageKey) => void;
  onEnterDashboard: () => void;
  onOpenAuth: () => void;
  onOpenTokens: () => void;
  onTokenCreated: () => void;
}

const PAGE_INTRO: Record<ContentPageKey, { title: string; description: ReactNode }> = {
  download: {
    title: 'CLI, Windows System Tray & IDE Setup',
    description: (
      <>
        Install <code className="font-mono text-zinc-200">msm.exe</code>{' '}
        and the system tray companion <code className="font-mono text-zinc-200">msm-tray.exe</code> in a single command—no .NET SDK required.
      </>
    ),
  },
  docs: {
    title: 'Documentation & Architecture Guide',
    description:
      'Quickstart guide, 100% read-only Git privacy guarantee, 8 MCP tools, and CLI reference.',
  },
  help: {
    title: 'Help Center & FAQ',
    description: 'Quick answers for setup, Git privacy, IDE MCP integration, and database verification.',
  },
};

/** The Download, Docs, and Help pages: one shared frame with different content. */
export function PublicPages({
  page,
  isAuthenticated,
  authToken,
  onNavigatePage,
  onEnterDashboard,
  onOpenAuth,
  onOpenTokens,
  onTokenCreated,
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
            <DownloadsAndSetupPanel
              isAuthenticated={isAuthenticated}
              authToken={authToken}
              onOpenAuth={onOpenAuth}
              onOpenTokens={isAuthenticated ? onOpenTokens : undefined}
              onTokenCreated={isAuthenticated ? onTokenCreated : undefined}
            />
          )}
          {page === 'docs' && (
            <DocsContent
              onOpenDownloads={() => onNavigatePage('download')}
              onOpenHelp={() => onNavigatePage('help')}
            />
          )}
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
