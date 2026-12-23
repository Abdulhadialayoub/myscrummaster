import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { errorReply, mockApi, user } from '../../test/helpers';
import { TwoFactorCard } from './TwoFactorCard';

// jsdom has no canvas to draw the QR code on.
vi.mock('qrcode', () => ({ default: { toDataURL: async () => 'data:image/png;base64,' } }));

const password = crypto.randomUUID();
const click = async (name: string) => userEvent.click(await screen.findByRole('button', { name }));

function renderCard(enabled: boolean, routes: Parameters<typeof mockApi>[0]) {
  const status = { enabled, remainingRecoveryCodes: 8 };
  const calls = mockApi({ 'GET /api/auth/2fa/status': () => status, ...routes });
  const onProfileUpdated = vi.fn(async () => undefined);
  render(<TwoFactorCard token="session" userEmail={user.email} onProfileUpdated={onProfileUpdated} />);
  return { calls, status, onProfileUpdated };
}

async function fillForm(code: string) {
  await userEvent.type(screen.getByPlaceholderText('••••••••'), password);
  await userEvent.type(screen.getByPlaceholderText(/^000000/), code);
}

describe('TwoFactorCard', () => {
  it('turns 2FA on and shows the recovery codes', async () => {
    const { status, onProfileUpdated } = renderCard(false, {
      'POST /api/auth/2fa/setup': { manualKey: 'SETUP KEY', otpAuthUri: 'otpauth://test' },
      'POST /api/auth/2fa/enable': () => {
        status.enabled = true;
        return { enabled: true, recoveryCodes: ['CODE-ONE1', 'CODE-TWO2'] };
      },
    });
    await click('Set Up 2FA');
    await userEvent.type(await screen.findByPlaceholderText('000000'), '123456');
    await click('Enable 2FA');

    expect(await screen.findByText('CODE-ONE1')).toBeTruthy();
    expect(screen.getByText('Enabled')).toBeTruthy();
    expect(onProfileUpdated).toHaveBeenCalled();

    await click('Got it, I have saved these codes securely');
    expect(screen.queryByText('CODE-ONE1')).toBeNull();
  });

  it('shows the new codes after regenerating them', async () => {
    const { calls } = renderCard(true, {
      'POST /api/auth/2fa/recovery-codes': { enabled: true, recoveryCodes: ['NEWC-ODE1'] },
    });
    await click('Regenerate Recovery Codes');
    await fillForm('123456');
    await click('Regenerate Codes');
    expect(await screen.findByText('NEWC-ODE1')).toBeTruthy();
    expect(calls.find((c) => c.route.endsWith('recovery-codes'))?.body).toEqual({
      currentPassword: password,
      code: '123456',
    });
  });

  it('stays on when the password is wrong', async () => {
    renderCard(true, {
      'POST /api/auth/2fa/disable': () => errorReply(400, { errorCode: 'AUTH_CURRENT_PASSWORD_INVALID' }),
    });
    await click('Disable 2FA');
    await fillForm('123456');
    await click('Confirm Disable');
    expect(await screen.findByText('Your current password is incorrect.')).toBeTruthy();
    expect(screen.getByText('Enabled')).toBeTruthy();
  });
});
