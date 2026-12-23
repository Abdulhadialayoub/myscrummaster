import { loadEnv, type Plugin } from 'vite';
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { SITE_PAGES, type SitePage } from './src/lib/siteContent';
import { renderLlmsTxt, renderPageHtml, renderRobotsTxt, renderSitemap } from './src/lib/siteFiles';

/** Writes one readable HTML file per public page, plus robots.txt, llms.txt, and sitemap.xml. */
function siteFiles(): Plugin {
  // Vercel sets this during its builds. Elsewhere the public address is unknown, so absolute links are left out.
  const host = loadEnv('production', '.', 'VERCEL_').VERCEL_PROJECT_PRODUCTION_URL;
  const siteUrl = host ? `https://${host}` : '';
  return {
    name: 'msm-site-files',
    apply: 'build',
    enforce: 'post',
    generateBundle(_, bundle) {
      const index = bundle['index.html'];
      if (index?.type !== 'asset') return this.error('index.html is missing from the build.');
      const indexHtml = String(index.source);
      for (const page of Object.keys(SITE_PAGES) as SitePage[]) {
        const html = renderPageHtml(indexHtml, page, siteUrl);
        if (page === 'home') index.source = html;
        else this.emitFile({ type: 'asset', fileName: `${page}/index.html`, source: html });
      }
      this.emitFile({ type: 'asset', fileName: 'robots.txt', source: renderRobotsTxt(siteUrl) });
      this.emitFile({ type: 'asset', fileName: 'llms.txt', source: renderLlmsTxt(siteUrl) });
      if (siteUrl) this.emitFile({ type: 'asset', fileName: 'sitemap.xml', source: renderSitemap(siteUrl) });
    },
  };
}

export default defineConfig({
  plugins: [react(), tailwindcss(), siteFiles()],
  test: {
    environment: 'jsdom',
    setupFiles: './src/test/setup.ts',
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5126',
        changeOrigin: true,
      },
      '/health': {
        target: 'http://localhost:5126',
        changeOrigin: true,
      },
      '/hubs': {
        target: 'http://localhost:5126',
        ws: true,
        changeOrigin: true,
      },
      '/downloads': {
        target: 'http://localhost:5126',
        changeOrigin: true,
      },
      '/install.ps1': {
        target: 'http://localhost:5126',
        changeOrigin: true,
      },
    },
  },
});
