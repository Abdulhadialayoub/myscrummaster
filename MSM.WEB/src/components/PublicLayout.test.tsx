import { render } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { PublicLayout } from './PublicLayout';

vi.mock('../lib/serverUrl', () => ({ serverOrigin: 'https://api.example.com' }));

it('downloads the programs from the API when the website is hosted elsewhere', () => {
  const { container } = render(
    <PublicLayout activePage="home" isAuthenticated={false} onNavigatePage={vi.fn()} onEnterDashboard={vi.fn()} onOpenAuth={vi.fn()}>
      <p>Page</p>
    </PublicLayout>
  );
  const links = [...container.querySelectorAll('a[download]')].map((a) => a.getAttribute('href'));
  expect(links.length).toBeGreaterThan(0);
  expect(links.every((href) => href?.startsWith('https://api.example.com/downloads/'))).toBe(true);
});
