import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { errorReply, mockApi, user } from '../test/helpers';
import { AuthView } from './AuthView';

const password = crypto.randomUUID();
const session = { accessToken: 'session', expiresAtUtc: '2030-01-01T00:00:00Z', user };

async function signIn() {
  const onAuthenticated = vi.fn();
  render(<AuthView onAuthenticated={onAuthenticated} />);
  await userEvent.type(screen.getByPlaceholderText('developer@company.com'), user.email);
  await userEvent.type(screen.getByPlaceholderText('••••••••'), password);
  await userEvent.click(screen.getByRole('button', { name: 'Sign In to Dashboard' }));
  return onAuthenticated;
}

describe('AuthView', () => {
  it('signs in with email and password', async () => {
    const calls = mockApi({ 'POST /api/auth/login': session });
    const onAuthenticated = await signIn();
    expect(calls[0].body).toEqual({ email: user.email, password });
    expect(onAuthenticated).toHaveBeenCalledWith(session);
  });

  it('shows a wrong password and lets the user try again', async () => {
    mockApi({ 'POST /api/auth/login': () => errorReply(401, { errorCode: 'AUTH_INVALID_CREDENTIALS' }) });
    const onAuthenticated = await signIn();
    expect(await screen.findByText('Invalid email or password.')).toBeTruthy();
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Sign In to Dashboard' }).disabled).toBe(false);
    expect(onAuthenticated).not.toHaveBeenCalled();
  });

  it('asks for the second factor before signing in', async () => {
    const calls = mockApi({
      'POST /api/auth/login': { ...session, requiresTwoFactor: true, twoFactorChallengeToken: 'challenge' },
      'POST /api/auth/2fa/verify-login': session,
    });
    const onAuthenticated = await signIn();
    const code = await screen.findByPlaceholderText('000000');
    expect(onAuthenticated).not.toHaveBeenCalled();

    await userEvent.type(code, '123456');
    await userEvent.click(screen.getByRole('button', { name: 'Verify & Sign In' }));
    expect(calls[1].body).toEqual({ challengeToken: 'challenge', code: '123456' });
    expect(onAuthenticated).toHaveBeenCalledWith(session);
  });
});
