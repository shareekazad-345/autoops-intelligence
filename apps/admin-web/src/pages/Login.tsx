
import { useState, type FormEvent } from "react";

import {
  CarFront,
  Mail,
  LockKeyhole,
  Eye,
  EyeOff,
  LogIn,
  LoaderCircle,
} from "lucide-react";

import {
  login,
  type AuthUser,
} from "../services/auth";

type FormErrors = {
  email?: string;
  password?: string;
};

type LoginProps = {
  onLogin: (user: AuthUser) => void;
};

export default function Login({ onLogin }: LoginProps) {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [rememberMe, setRememberMe] = useState(false);

  const [errors, setErrors] = useState<FormErrors>({});
  const [feedback, setFeedback] = useState<string | null>(null);
  const [feedbackIsError, setFeedbackIsError] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // ========================================
  // REAL BACKEND AUTHENTICATION
  // ========================================

  async function handleSubmit(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (isSubmitting) return;

    const nextErrors: FormErrors = {};

    const emailPattern =
      /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

    if (!email.trim()) {
      nextErrors.email = "Email address is required.";
    } else if (!emailPattern.test(email.trim())) {
      nextErrors.email = "Enter a valid email address.";
    }

    if (!password) {
      nextErrors.password = "Password is required.";
    }

    setErrors(nextErrors);
    setFeedback(null);

    if (Object.keys(nextErrors).length > 0) {
      return;
    }

    setIsSubmitting(true);

    try {
      // Calls the real ASP.NET Core login API.
      // The auth service obtains a CSRF token
      // before sending the login request.
      const authenticatedUser = await login({
        email: email.trim(),
        password,
        rememberMe,
      });

      // Clear password from the React input.
      setPassword("");

      // Notify App.tsx that login succeeded.
      onLogin(authenticatedUser);

    } catch (error) {
      setFeedbackIsError(true);

      setFeedback(
        error instanceof Error
          ? error.message
          : "Sign in failed. Please try again."
      );
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <main
      className="relative isolate flex min-h-screen items-center justify-center overflow-hidden px-5 py-10 text-white sm:px-6"
      style={{
        background: `
          radial-gradient(
            ellipse at 0% 0%,
            rgba(0, 180, 220, 0.16),
            transparent 38%
          ),
          radial-gradient(
            ellipse at 100% 100%,
            rgba(0, 180, 220, 0.14),
            transparent 40%
          ),
          #071422
        `,
      }}
    >
      {/* Decorative background arcs */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute -left-48 -top-[540px] h-[690px] w-[690px] rounded-full border-[3px] border-cyan-400/50 shadow-[0_0_55px_rgba(34,211,238,0.18)]"
      />

      <div
        aria-hidden="true"
        className="pointer-events-none absolute -bottom-[500px] -right-48 h-[670px] w-[670px] rounded-full border-[3px] border-cyan-400/40 shadow-[0_0_65px_rgba(34,211,238,0.15)]"
      />

      {/* Login Card */}
      <section className="relative z-10 w-full max-w-[570px] overflow-hidden rounded-[32px] border border-cyan-400/60 bg-gradient-to-b from-[#142C3F]/95 via-[#081C2D]/95 to-[#0B2638]/95 px-6 py-7 shadow-[0_0_65px_rgba(0,212,255,0.10)] backdrop-blur-xl sm:px-12 sm:py-8">

        {/* Brand */}
        <header className="mb-5 text-center">
          <CarFront
            size={58}
            strokeWidth={1.6}
            className="mx-auto mb-2 text-cyan-400"
          />

          <h1 className="text-3xl font-extrabold tracking-tight sm:text-4xl">
            AUTOOPS
          </h1>

          <p className="mt-1 text-xs font-semibold tracking-[0.45em] text-cyan-400 sm:text-sm">
            INTELLIGENCE
          </p>
        </header>

        {/* Welcome Message */}
        <div className="mb-6 text-center">
          <h2 className="text-3xl font-bold tracking-tight sm:text-4xl">
            Welcome Back
          </h2>

          <p className="mt-2 text-sm text-slate-400 sm:text-base">
            Sign in to your account
          </p>
        </div>

        {/* Login Form */}
        <form
          noValidate
          onSubmit={handleSubmit}
          aria-busy={isSubmitting}
          className="space-y-5"
        >
          {/* Email */}
          <div>
            <label
              htmlFor="login-email"
              className="mb-2 block text-sm font-semibold text-slate-100"
            >
              Email Address
            </label>

            <div className="flex items-center gap-3 rounded-xl border border-slate-500/70 bg-[#142B3E]/60 px-4 transition-all focus-within:border-cyan-400 focus-within:ring-2 focus-within:ring-cyan-400/10">
              <Mail
                size={21}
                className="shrink-0 text-slate-400"
              />

              <input
                id="login-email"
                type="email"
                value={email}
                onChange={(event) => {
                  setEmail(event.target.value);

                  setErrors((prev) => ({
                    ...prev,
                    email: undefined,
                  }));

                  setFeedback(null);
                }}
                placeholder="Enter your email"
                autoComplete="email"
                disabled={isSubmitting}
                aria-invalid={Boolean(errors.email)}
                aria-describedby={
                  errors.email ? "email-error" : undefined
                }
                className="h-14 min-w-0 w-full bg-transparent text-sm text-white outline-none placeholder:text-slate-400 disabled:opacity-60"
              />
            </div>

            {errors.email && (
              <p
                id="email-error"
                className="mt-2 text-xs text-rose-400"
              >
                {errors.email}
              </p>
            )}
          </div>

          {/* Password */}
          <div>
            <label
              htmlFor="login-password"
              className="mb-2 block text-sm font-semibold text-slate-100"
            >
              Password
            </label>

            <div className="flex items-center gap-3 rounded-xl border border-slate-500/70 bg-[#142B3E]/60 px-4 transition-all focus-within:border-cyan-400 focus-within:ring-2 focus-within:ring-cyan-400/10">
              <LockKeyhole
                size={21}
                className="shrink-0 text-slate-400"
              />

              <input
                id="login-password"
                type={showPassword ? "text" : "password"}
                value={password}
                onChange={(event) => {
                  setPassword(event.target.value);

                  setErrors((prev) => ({
                    ...prev,
                    password: undefined,
                  }));

                  setFeedback(null);
                }}
                placeholder="Enter your password"
                autoComplete="current-password"
                disabled={isSubmitting}
                aria-invalid={Boolean(errors.password)}
                aria-describedby={
                  errors.password
                    ? "password-error"
                    : undefined
                }
                className="h-14 min-w-0 w-full bg-transparent text-sm text-white outline-none placeholder:text-slate-400 disabled:opacity-60"
              />

              <button
                type="button"
                onClick={() =>
                  setShowPassword(!showPassword)
                }
                aria-label={
                  showPassword
                    ? "Hide password"
                    : "Show password"
                }
                aria-pressed={showPassword}
                className="shrink-0 cursor-pointer text-slate-400 transition-colors hover:text-cyan-400"
              >
                {showPassword ? (
                  <EyeOff size={20} />
                ) : (
                  <Eye size={20} />
                )}
              </button>
            </div>

            {errors.password && (
              <p
                id="password-error"
                className="mt-2 text-xs text-rose-400"
              >
                {errors.password}
              </p>
            )}
          </div>

          {/* Remember Me & Forgot Password */}
          <div className="flex flex-wrap items-center justify-between gap-3 pt-1">
            <label className="flex cursor-pointer items-center gap-3 text-sm text-slate-300">
              <input
                type="checkbox"
                checked={rememberMe}
                disabled={isSubmitting}
                onChange={(event) =>
                  setRememberMe(event.target.checked)
                }
                className="h-4 w-4 cursor-pointer accent-cyan-400"
              />

              Remember me
            </label>

            <button
              type="button"
              onClick={() => {
                setFeedbackIsError(false);

                setFeedback(
                  "Password recovery is not configured yet. Please contact your AutoOps administrator."
                );
              }}
              className="cursor-pointer text-sm font-medium text-cyan-400 transition-colors hover:text-cyan-300"
            >
              Forgot password?
            </button>
          </div>

          {/* Real Sign In Button */}
          <button
            type="submit"
            disabled={isSubmitting}
            className="flex h-14 w-full cursor-pointer items-center justify-center gap-3 rounded-xl bg-cyan-400 font-bold text-[#061422] shadow-[0_6px_25px_rgba(34,211,238,0.13)] transition-all duration-200 hover:-translate-y-0.5 hover:bg-cyan-300 hover:shadow-[0_8px_35px_rgba(34,211,238,0.22)] active:translate-y-0 disabled:cursor-wait disabled:opacity-60"
          >
            {isSubmitting ? (
              <>
                <LoaderCircle
                  size={21}
                  className="animate-spin"
                />
                Signing In...
              </>
            ) : (
              <>
                <LogIn size={21} />
                Sign In
              </>
            )}
          </button>

          {/* API Error or Informational Message */}
          {feedback && (
            <div
              role={feedbackIsError ? "alert" : "status"}
              className={
                feedbackIsError
                  ? "rounded-xl border border-rose-400/30 bg-rose-400/10 px-4 py-3 text-sm leading-6 text-rose-200"
                  : "rounded-xl border border-cyan-400/25 bg-cyan-400/10 px-4 py-3 text-sm leading-6 text-cyan-200"
              }
            >
              {feedback}
            </div>
          )}
        </form>

        {/* Divider */}
        <div className="my-7 flex items-center gap-4">
          <div className="h-px flex-1 bg-slate-500/50" />

          <span className="text-sm text-slate-400">
            or
          </span>

          <div className="h-px flex-1 bg-slate-500/50" />
        </div>

        {/* Microsoft Sign-in - Future Integration */}
        <button
          type="button"
          disabled
          title="Available after Microsoft Entra ID integration"
          className="flex h-14 w-full cursor-not-allowed items-center justify-center gap-3 rounded-xl border border-slate-400/70 bg-[#0A1D2F]/60 font-semibold text-slate-200 opacity-75"
        >
          <span
            aria-hidden="true"
            className="grid h-5 w-5 grid-cols-2 gap-[2px]"
          >
            <span className="bg-[#F25022]" />
            <span className="bg-[#7FBA00]" />
            <span className="bg-[#00A4EF]" />
            <span className="bg-[#FFB900]" />
          </span>

          Sign in with Microsoft
        </button>

        <p className="mt-3 text-center text-xs text-slate-500">
          Microsoft sign-in will be enabled after setup.
        </p>

        {/* Security Footer */}
        <div className="mt-7 border-t border-white/10 pt-5 text-center">
          <div className="flex items-center justify-center gap-2 text-xs text-slate-400">
            <LockKeyhole
              size={14}
              className="text-cyan-400"
            />
            Secure staff sign-in
          </div>
        </div>
      </section>
    </main>
  );
}
