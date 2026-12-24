import { fireEvent, render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { DocsContent } from './DocsPage';

test('shows the setup command for every supported agent', () => {
  render(<DocsContent />);
  for (const agent of ['antigravity', 'cursor', 'claude', 'codex', 'opencode']) {
    expect(screen.getByText(`msm setup --ide ${agent}`)).toBeTruthy();
  }
});

test('the Project Map guide lets readers move a sample task', () => {
  render(<DocsContent />);
  fireEvent.click(screen.getByRole('button', { name: 'Project Map & Diagrams' }));
  const done = screen.getByRole('button', { name: 'Done' });
  expect(done.getAttribute('aria-pressed')).toBe('false');
  fireEvent.click(done);
  expect(done.getAttribute('aria-pressed')).toBe('true');
  expect(screen.getByText('What the Project Map Shows')).toBeTruthy();
});
