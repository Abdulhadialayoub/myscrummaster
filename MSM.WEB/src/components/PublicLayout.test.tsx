import { fireEvent, render, screen } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { PublicLayout } from './PublicLayout';
import { copyText } from '../lib/clipboard';

vi.mock('../lib/serverUrl', () => ({ serverOrigin: 'https://api.example.com' }));
vi.mock('../lib/clipboard', () => ({ copyText: vi.fn() }));

const page = (
  <PublicLayout activePage="home" isAuthenticated={false} onNavigatePage={vi.fn()} onEnterDashboard={vi.fn()} onOpenAuth={vi.fn()}>
    <p>Page</p>
  </PublicLayout>
);

it('downloads the programs from the API when the website is hosted elsewhere', () => {
  const { container } = render(page);
  const links = [...container.querySelectorAll('a[download]')].map((a) => a.getAttribute('href'));
  expect(links.length).toBeGreaterThan(0);
  expect(links.every((href) => href?.startsWith('https://api.example.com/downloads/'))).toBe(true);
});

it('copies the install command instead of opening the script as text', async () => {
  render(page);
  fireEvent.click(screen.getByRole('button', { name: /copy install command/i }));
  await screen.findByText(/paste it into powershell/i);
  expect(copyText).toHaveBeenCalledWith('irm https://api.example.com/install.ps1 | iex');
});
