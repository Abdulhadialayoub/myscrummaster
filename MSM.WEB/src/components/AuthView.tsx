import { useEffect, useRef, useState, type FormEvent } from 'react';
import gsap from 'gsap';
import {
  ArrowLeft,
  CheckCircle2,
  Eye,
  EyeOff,
  KeyRound,
  Lock,
  Mail,
  ShieldCheck,
  User,
} from 'lucide-react';
import { api, ApiError } from '../lib/api';
import type { AuthResponseDto } from '../lib/types';
import { BrandLogo } from './BrandLogo';
import { ThemeToggleButton } from './ThemeToggleButton';
import { AuroraBackground } from './reactbits/AuroraBackground';
import { BlurText } from './reactbits/BlurText';
import { ShinyText } from './reactbits/ShinyText';
import { SpotlightCard } from './reactbits/SpotlightCard';

export type AuthScreenMode = 'login' | 'register' | 'forgot' | 'reset';

interface AuthViewProps {
  initialMode?: AuthScreenMode;
  onModePathChange?: (mode: AuthScreenMode) => void;
  onAuthenticated: (auth: AuthResponseDto) => void;
  onBackToLanding?: () => void;
}

export function AuthView({
  initialMode = 'login',
  onModePathChange,
  onAuthenticated,
  onBackToLanding,
}: AuthViewProps) {
  const [mode, setMode] = useState<AuthScreenMode | 'twofactor'>(initialMode);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [showConfirmPassword, setShowConfirmPassword] = useState(false);
  const [displayName, setDisplayName] = useState('');

  // Forgot / Reset password state
  const [resetCode, setResetCode] = useState('');
  const [devPreviewCode, setDevPreviewCode] = useState<string | null>(null);
  const [infoMessage, setInfoMessage] = useState<string | null>(null);

  // Two-factor login challenge state
  const [challengeToken, setChallengeToken] = useState<string | null>(null);
  const [twoFactorCode, setTwoFactorCode] = useState('');
  const [useRecoveryCode, setUseRecoveryCode] = useState(false);

  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const cardWrapperRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    setMode(initialMode);
  }, [initialMode]);

  useEffect(() => {
    const el = cardWrapperRef.current;
    if (!el) return;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const ctx = gsap.context(() => {
      gsap.fromTo(
        el,
        { opacity: 0, y: 14, scale: 0.99 },
        { opacity: 1, y: 0, scale: 1, duration: 0.45, ease: 'power3.out', clearProps: 'transform' }
      );
    }, cardWrapperRef);

    return () => ctx.revert();
  }, []);

  function switchScreenMode(next: AuthScreenMode) {
    setMode(next);
    setError(null);
    if (next !== 'login') {
      setInfoMessage(null);
    }
    if (next !== 'reset') {
      setDevPreviewCode(null);
    }
    setChallengeToken(null);
    setTwoFactorCode('');
    setUseRecoveryCode(false);
    onModePathChange?.(next);
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setInfoMessage(null);
    setLoading(true);
    try {
      if (mode === 'login') {
        const auth = await api.login(email, password);
        if (auth.requiresTwoFactor && auth.twoFactorChallengeToken) {
          setChallengeToken(auth.twoFactorChallengeToken);
          setTwoFactorCode('');
          setUseRecoveryCode(false);
          setMode('twofactor');
          return;
        }
        onAuthenticated(auth);
        return;
      }

      if (mode === 'register') {
        const auth = await api.register(email, password, displayName);
        onAuthenticated(auth);
        return;
      }

      if (mode === 'twofactor') {
        if (!challengeToken) {
          switchScreenMode('login');
          return;
        }
        const auth = await api.verifyTwoFactorLogin(challengeToken, twoFactorCode.trim());
        onAuthenticated(auth);
        return;
      }

      if (mode === 'forgot') {
        const res = await api.forgotPassword(email);
        setDevPreviewCode(res.devPreviewCode ?? null);
        setInfoMessage(res.message);
        setResetCode('');
        setPassword('');
        setConfirmPassword('');
        setMode('reset');
        onModePathChange?.('reset');
        return;
      }

      if (mode === 'reset') {
        if (password !== confirmPassword) {
          setError('New password and confirmation do not match.');
          return;
        }
        await api.resetPassword(email, resetCode.trim(), password);
        setPassword('');
        setConfirmPassword('');
        setResetCode('');
        setDevPreviewCode(null);
        setMode('login');
        onModePathChange?.('login');
        setInfoMessage('Your password has been updated. You can now sign in with your new password.');
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'A connection error occurred.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="relative flex min-h-screen items-center justify-center px-4 py-8">
      <AuroraBackground variant="hero" />

      <div ref={cardWrapperRef} className="relative z-10 w-full max-w-md">
        <div className="mb-3 flex items-center justify-between gap-2">
          {onBackToLanding ? (
            <button
              type="button"
              onClick={onBackToLanding}
              className="inline-flex items-center gap-1.5 text-xs font-medium text-zinc-400 transition hover:text-zinc-100"
            >
              <ArrowLeft className="h-3.5 w-3.5" />
              Back to Home
            </button>
          ) : (
            <span />
          )}
          <ThemeToggleButton />
        </div>

        <SpotlightCard className="rounded-2xl p-8 shadow-2xl">
          <div className="mb-6 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl border border-white/[0.12] bg-white/[0.04] text-zinc-100">
              <BrandLogo className="h-5 w-5" />
            </div>
            <div>
              <h1 className="text-base font-semibold tracking-tight text-zinc-100">
                <BlurText text="MyScrumMaster" />
              </h1>
              <p className="text-xs">
                <ShinyText text="AI Team Project Brain" />
              </p>
            </div>
          </div>

          {(mode === 'login' || mode === 'register') && (
            <div className="mb-6 grid grid-cols-2 rounded-lg border border-white/[0.08] bg-[#09090B] p-1">
              <button
                type="button"
                onClick={() => switchScreenMode('login')}
                className={`rounded-md py-1.5 text-xs font-medium transition ${
                  mode === 'login'
                    ? 'bg-white/[0.10] text-white'
                    : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                Sign In
              </button>
              <button
                type="button"
                onClick={() => {
                  setEmail('');
                  setPassword('');
                  switchScreenMode('register');
                }}
                className={`rounded-md py-1.5 text-xs font-medium transition ${
                  mode === 'register'
                    ? 'bg-white/[0.10] text-white'
                    : 'text-zinc-400 hover:text-zinc-200'
                }`}
              >
                Sign Up
              </button>
            </div>
          )}

          {mode === 'twofactor' && (
            <div className="mb-5 rounded-xl border border-white/[0.08] bg-[#09090B] p-4">
              <div className="flex items-center gap-2 text-sm font-medium text-zinc-100">
                <ShieldCheck className="h-4 w-4 text-emerald-400" />
                <span>Two-Factor Authentication (2FA)</span>
              </div>
              <p className="mt-1 text-xs leading-relaxed text-zinc-400">
                Enter{' '}
                {useRecoveryCode
                  ? 'your one-time recovery code (XXXX-XXXX)'
                  : 'the 6-digit verification code from your authenticator app'}{' '}
                for <span className="font-mono text-zinc-200">{email}</span>.
              </p>
            </div>
          )}

          {(mode === 'forgot' || mode === 'reset') && (
            <div className="mb-5">
              <h2 className="text-sm font-semibold text-zinc-100">
                {mode === 'forgot' ? 'Forgot Password' : 'Set New Password'}
              </h2>
              <p className="mt-1 text-xs leading-relaxed text-zinc-400">
                {mode === 'forgot'
                  ? 'Enter your registered email address and we will send a 6-digit verification code to reset your password.'
                  : 'Enter the 6-digit verification code sent to your email along with your new password.'}
              </p>
            </div>
          )}

          {infoMessage && (
            <div className="mb-4 flex items-start gap-2 rounded-lg border border-emerald-500/25 bg-emerald-500/[0.08] px-3 py-2.5 text-xs text-emerald-300">
              <CheckCircle2 className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-400" />
              <span>{infoMessage}</span>
            </div>
          )}

          {mode === 'reset' && devPreviewCode && (
            <div className="mb-4 rounded-lg border border-amber-500/25 bg-amber-500/[0.07] px-3 py-2.5 text-xs text-amber-200">
              <div className="font-medium text-amber-300">Development Mode Verification Code</div>
              <div className="mt-1 flex items-center justify-between gap-2">
                <span>
                  Test code (SMTP not configured):{' '}
                  <code className="font-mono text-sm font-semibold tracking-widest text-white">
                    {devPreviewCode}
                  </code>
                </span>
                <button
                  type="button"
                  onClick={() => setResetCode(devPreviewCode)}
                  className="shrink-0 rounded-md border border-amber-400/30 bg-amber-500/15 px-2.5 py-1 text-[11px] font-medium text-amber-100 transition hover:bg-amber-500/25"
                >
                  Apply Code
                </button>
              </div>
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-4">
            {mode === 'register' && (
              <div>
                <label className="mb-1.5 block text-xs font-medium text-zinc-300">Full Name</label>
                <div className="relative">
                  <User className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                  <input
                    type="text"
                    value={displayName}
                    onChange={(e) => setDisplayName(e.target.value)}
                    placeholder="e.g. Alex Rivera"
                    className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-3 pl-9 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                  />
                </div>
              </div>
            )}

            {mode !== 'twofactor' && (
              <div>
                <label className="mb-1.5 block text-xs font-medium text-zinc-300">Email</label>
                <div className="relative">
                  <Mail className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                  <input
                    type="email"
                    required
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="developer@company.com"
                    className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-3 pl-9 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                  />
                </div>
              </div>
            )}

            {(mode === 'login' || mode === 'register') && (
              <div>
                <div className="mb-1.5 flex items-center justify-between gap-2">
                  <label className="block text-xs font-medium text-zinc-300">Password</label>
                  {mode === 'login' && (
                    <button
                      type="button"
                      onClick={() => switchScreenMode('forgot')}
                      className="text-[11px] font-medium text-zinc-400 transition hover:text-zinc-100"
                    >
                      Forgot password?
                    </button>
                  )}
                </div>
                <div className="relative">
                  <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                  <input
                    type={showPassword ? 'text' : 'password'}
                    required
                    minLength={mode === 'register' ? 8 : 1}
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="••••••••"
                    className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword((prev) => !prev)}
                    aria-label={showPassword ? 'Hide password' : 'Show password'}
                    className="absolute top-1.5 right-2 rounded-md p-1 text-zinc-500 transition hover:text-zinc-200"
                  >
                    {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                  </button>
                </div>
              </div>
            )}

            {mode === 'reset' && (
              <>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-zinc-300">
                    6-Digit Verification Code
                  </label>
                  <div className="relative">
                    <KeyRound className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                    <input
                      type="text"
                      inputMode="numeric"
                      required
                      maxLength={6}
                      pattern="[0-9]{6}"
                      value={resetCode}
                      onChange={(e) => setResetCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
                      placeholder="123456"
                      className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-3 pl-9 font-mono text-sm tracking-[0.25em] text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                    />
                  </div>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs font-medium text-zinc-300">
                    New Password (at least 8 characters)
                  </label>
                  <div className="relative">
                    <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                    <input
                      type={showPassword ? 'text' : 'password'}
                      required
                      minLength={8}
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                      placeholder="••••••••"
                      className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                    />
                    <button
                      type="button"
                      onClick={() => setShowPassword((prev) => !prev)}
                      aria-label={showPassword ? 'Hide password' : 'Show password'}
                      className="absolute top-1.5 right-2 rounded-md p-1 text-zinc-500 transition hover:text-zinc-200"
                    >
                      {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                    </button>
                  </div>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs font-medium text-zinc-300">
                    Confirm New Password
                  </label>
                  <div className="relative">
                    <Lock className="pointer-events-none absolute top-2.5 left-3 h-4 w-4 text-zinc-500" />
                    <input
                      type={showConfirmPassword ? 'text' : 'password'}
                      required
                      minLength={8}
                      value={confirmPassword}
                      onChange={(e) => setConfirmPassword(e.target.value)}
                      placeholder="••••••••"
                      className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] py-2 pr-10 pl-9 text-sm text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                    />
                    <button
                      type="button"
                      onClick={() => setShowConfirmPassword((prev) => !prev)}
                      aria-label={showConfirmPassword ? 'Hide password' : 'Show password'}
                      className="absolute top-1.5 right-2 rounded-md p-1 text-zinc-500 transition hover:text-zinc-200"
                    >
                      {showConfirmPassword ? (
                        <EyeOff className="h-4 w-4" />
                      ) : (
                        <Eye className="h-4 w-4" />
                      )}
                    </button>
                  </div>
                </div>
              </>
            )}

            {mode === 'twofactor' && (
              <div>
                <div className="mb-1.5 flex items-center justify-between gap-2">
                  <label className="block text-xs font-medium text-zinc-300">
                    {useRecoveryCode ? 'Recovery Code' : 'Authenticator Code'}
                  </label>
                  <button
                    type="button"
                    onClick={() => {
                      setUseRecoveryCode((prev) => !prev);
                      setTwoFactorCode('');
                      setError(null);
                    }}
                    className="text-[11px] font-medium text-zinc-400 transition hover:text-zinc-100"
                  >
                    {useRecoveryCode ? 'Use 6-digit code' : 'Use recovery code'}
                  </button>
                </div>
                <input
                  type="text"
                  autoFocus
                  required
                  inputMode={useRecoveryCode ? 'text' : 'numeric'}
                  maxLength={useRecoveryCode ? 16 : 6}
                  value={twoFactorCode}
                  onChange={(e) => {
                    const raw = e.target.value;
                    setTwoFactorCode(useRecoveryCode ? raw.toUpperCase() : raw.replace(/\D/g, '').slice(0, 6));
                  }}
                  placeholder={useRecoveryCode ? 'XXXX-XXXX' : '000000'}
                  className="w-full rounded-lg border border-white/[0.08] bg-[#09090B] px-3 py-2.5 text-center font-mono text-base tracking-[0.28em] text-zinc-100 placeholder-zinc-600 focus:border-zinc-500 focus:outline-none"
                />
              </div>
            )}

            {error && (
              <div className="rounded-lg border border-red-500/25 bg-red-500/[0.08] px-3 py-2 text-xs text-red-400">
                {error}
              </div>
            )}

            <button
              type="submit"
              disabled={loading}
              className="w-full rounded-lg bg-zinc-100 py-2.5 text-sm font-medium text-zinc-950 transition hover:bg-white disabled:opacity-50"
            >
              {loading
                ? 'Processing...'
                : mode === 'login'
                  ? 'Sign In to Dashboard'
                  : mode === 'register'
                    ? 'Create Account'
                    : mode === 'twofactor'
                      ? 'Verify & Sign In'
                      : mode === 'forgot'
                        ? 'Send Reset Code'
                        : 'Update Password'}
            </button>
          </form>

          {(mode === 'forgot' || mode === 'reset' || mode === 'twofactor') && (
            <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-white/[0.06] pt-4 text-xs">
              <button
                type="button"
                onClick={() => switchScreenMode('login')}
                className="inline-flex items-center gap-1.5 text-zinc-400 transition hover:text-zinc-100"
              >
                <ArrowLeft className="h-3.5 w-3.5" />
                Back to sign in
              </button>

              {mode === 'reset' && (
                <button
                  type="button"
                  onClick={() => switchScreenMode('forgot')}
                  className="text-zinc-400 transition hover:text-zinc-100"
                >
                  Request a new code
                </button>
              )}
            </div>
          )}

          {(mode === 'login' || mode === 'register') && (
            <div className="mt-5 rounded-lg border border-white/[0.06] bg-[#09090B] px-3 py-2.5 text-[11px] text-zinc-500">
              <div>
                The first registered account automatically receives the <span className="text-zinc-300">Admin</span> role.
                {Boolean((import.meta as { env?: { DEV?: boolean } }).env?.DEV) && (
                  <>
                    {' '}
                    Dev test account: <code className="font-mono text-zinc-300">admin@msm.local</code> /{' '}
                    <code className="font-mono text-zinc-300">REDACTED</code>
                  </>
                )}
              </div>
              {Boolean((import.meta as { env?: { DEV?: boolean } }).env?.DEV) && mode === 'login' && (
                <button
                  type="button"
                  onClick={() => {
                    setEmail('admin@msm.local');
                    setPassword('REDACTED');
                    setError(null);
                  }}
                  className="mt-2 inline-flex items-center rounded-md border border-white/[0.08] bg-white/[0.03] px-2.5 py-1 text-[11px] font-medium text-zinc-300 transition hover:border-white/[0.15] hover:bg-white/[0.07] hover:text-white"
                >
                  Fill demo credentials
                </button>
              )}
            </div>
          )}
        </SpotlightCard>
      </div>
    </div>
  );
}
