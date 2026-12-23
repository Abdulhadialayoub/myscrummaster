import { fireEvent, render, screen, within } from '@testing-library/react';
import { expect, test } from 'vitest';
import { planItem } from '../test/helpers';
import { MindMapPage } from './MindMapPage';

test('the project in the middle opens the whole plan, and a task there opens its details', async () => {
  const items = [
    planItem({ title: 'Order API', milestone: 'M1', section: 'Backend', description: 'Create and cancel orders' }),
    planItem({ title: 'Cart page', milestone: 'M1', section: 'Frontend' }),
  ];
  const noop = () => {};
  render(
    <MindMapPage
      projectName="Shop"
      items={items}
      developers={[]}
      loading={false}
      error={null}
      onRetry={noop}
      onBack={noop}
      onOpenPlan={noop}
    />
  );

  fireEvent.click(screen.getByTitle('Read the whole plan'));
  const plan = await screen.findByRole('dialog');
  expect(within(plan).getByText('Create and cancel orders')).toBeTruthy();
  expect(within(plan).getByText('Cart page')).toBeTruthy();

  fireEvent.click(within(plan).getByText('Order API'));
  expect(await screen.findByRole('button', { name: 'Edit in Project Plan' })).toBeTruthy();
});
