import { expect, it } from 'vitest';
import { FAQ_ITEMS, SITE_PAGES } from './siteContent';
import { renderLlmsTxt, renderPageHtml, renderRobotsTxt, renderSitemap } from './siteFiles';

const INDEX = '<head><title>Old</title></head><body><div id="root"></div></body>';
const SITE = 'https://www.example.com';

it('puts readable text and valid structured data in the page itself', () => {
  const page = new DOMParser().parseFromString(renderPageHtml(INDEX, 'help', SITE), 'text/html');
  expect(page.title).toBe(SITE_PAGES.help.title);
  expect(page.querySelector('link[rel="canonical"]')?.getAttribute('href')).toBe(`${SITE}/help`);
  expect(page.querySelectorAll('#root h2')).toHaveLength(FAQ_ITEMS.length);
  const data = JSON.parse(page.querySelector('script[type="application/ld+json"]')!.textContent!);
  expect(data.mainEntity[0].acceptedAnswer.text).toBe(FAQ_ITEMS[0].answer);
});

it('leaves out absolute addresses when the site address is unknown', () => {
  expect(renderPageHtml(INDEX, 'home', '')).not.toContain('canonical');
  expect(renderRobotsTxt('')).not.toContain('Sitemap');
});

it('lists every public page for crawlers and AI assistants', () => {
  for (const { path } of Object.values(SITE_PAGES)) {
    expect(renderSitemap(SITE)).toContain(`<loc>${SITE}${path}</loc>`);
    expect(renderLlmsTxt(SITE)).toContain(`(${SITE}${path})`);
  }
});
