import { FAQ_ITEMS, SITE_PAGES, type SitePage } from './siteContent';

const escapeHtml = (text: string) =>
  text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function structuredData(page: SitePage, siteUrl: string) {
  if (page === 'help') {
    return {
      '@context': 'https://schema.org',
      '@type': 'FAQPage',
      mainEntity: FAQ_ITEMS.map((item) => ({
        '@type': 'Question',
        name: item.question,
        acceptedAnswer: { '@type': 'Answer', text: item.answer },
      })),
    };
  }
  return {
    '@context': 'https://schema.org',
    '@type': 'SoftwareApplication',
    name: 'MyScrumMaster',
    alternateName: 'MSM',
    applicationCategory: 'DeveloperApplication',
    operatingSystem: 'Windows, Web',
    description: SITE_PAGES.home.description,
    ...(siteUrl && { url: `${siteUrl}/` }),
  };
}

/** Adds a page's title, description, and readable text to the built index.html, for readers that do not run JavaScript. */
export function renderPageHtml(indexHtml: string, page: SitePage, siteUrl: string): string {
  const { path, title, description, points } = SITE_PAGES[page];
  const head = [
    `<title>${escapeHtml(title)}</title>`,
    `<meta name="description" content="${escapeHtml(description)}" />`,
    `<meta property="og:type" content="website" />`,
    `<meta property="og:site_name" content="MyScrumMaster" />`,
    `<meta property="og:title" content="${escapeHtml(title)}" />`,
    `<meta property="og:description" content="${escapeHtml(description)}" />`,
    ...(siteUrl
      ? [`<link rel="canonical" href="${siteUrl}${path}" />`, `<meta property="og:url" content="${siteUrl}${path}" />`]
      : []),
    `<script type="application/ld+json">${JSON.stringify(structuredData(page, siteUrl)).replace(/</g, '\\u003c')}</script>`,
  ].join('\n    ');

  const details =
    page === 'help'
      ? FAQ_ITEMS.map((item) => `<h2>${escapeHtml(item.question)}</h2><p>${escapeHtml(item.answer)}</p>`).join('')
      : `<ul>${points.map((point) => `<li>${escapeHtml(point)}</li>`).join('')}</ul>`;
  const links = Object.values(SITE_PAGES)
    .map((other) => `<a href="${other.path}">${escapeHtml(other.title)}</a>`)
    .join(' ');
  const body = `<main id="static-page"><h1>${escapeHtml(title)}</h1><p>${escapeHtml(description)}</p>${details}<nav>${links}</nav></main>`;

  return indexHtml
    .replace(/<title>.*?<\/title>/s, () => head)
    .replace('<div id="root"></div>', () => `<div id="root">${body}</div>`);
}

export function renderLlmsTxt(siteUrl: string): string {
  const { description, points } = SITE_PAGES.home;
  return [
    '# MyScrumMaster (MSM)',
    `> ${description}`,
    points.map((point) => `- ${point}`).join('\n'),
    '## Pages',
    Object.values(SITE_PAGES).map((page) => `- [${page.title}](${siteUrl}${page.path}): ${page.description}`).join('\n'),
    '## Questions and answers',
    ...FAQ_ITEMS.map((item) => `### ${item.question}\n\n${item.answer}`),
  ].join('\n\n') + '\n';
}

export function renderRobotsTxt(siteUrl: string): string {
  return `User-agent: *\nAllow: /\nDisallow: /app\n${siteUrl && `\nSitemap: ${siteUrl}/sitemap.xml\n`}`;
}

export function renderSitemap(siteUrl: string): string {
  const urls = Object.values(SITE_PAGES).map((page) => `  <url><loc>${siteUrl}${page.path}</loc></url>`);
  return `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls.join('\n')}\n</urlset>\n`;
}
