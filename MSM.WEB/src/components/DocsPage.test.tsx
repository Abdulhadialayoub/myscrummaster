import { render, screen } from '@testing-library/react';
import { expect, test } from 'vitest';
import { DocsContent } from './DocsPage';

test('shows the setup command for every supported agent', () => {
  render(<DocsContent />);
  for (const agent of ['antigravity', 'cursor', 'claude', 'codex', 'opencode']) {
    expect(screen.getByText(`msm setup --ide ${agent}`)).toBeTruthy();
  }
});
