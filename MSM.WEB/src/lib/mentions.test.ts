import { expect, it } from 'vitest';
import { projectDetail } from '../test/helpers';
import { mentionLabel } from './mentions';

it('writes the email when two members share a name', () => {
  const [owner, ann] = projectDetail().members;
  const twin = { ...owner, id: 'm3', email: 'twin@example.test', displayName: 'ann dev' };
  expect(mentionLabel(ann, [owner, ann])).toBe('Ann Dev');
  expect(mentionLabel(ann, [owner, ann, twin])).toBe('ann@example.test');
});
