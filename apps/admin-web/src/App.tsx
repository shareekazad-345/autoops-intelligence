
import { useEffect, useState } from "react";
import { CarFront, LogOut, RefreshCw, ShieldCheck } from "lucide-react";

import AppLayout from "./components/layout/AppLayout";
import Dashboard from "./pages/Dashboard";
import Login from "./pages/Login";
import Vehicles from "./pages/Vehicles";
import DamageReports from "./pages/DamageReports";
import AIReviews from "./pages/AIReviews";
import RepairCatalog from "./pages/RepairCatalog";

import { getCurrentUser, logout, type AuthUser } from "./services/auth";
import { navigationItems, type PageId } from "./data/navigation";

export default function App() {
  const [user, setUser] = useState<AuthUser | null>(null);
  const [activePage, setActivePage] = useState<PageId>("dashboard");
  const [showVehicles, setShowVehicles] = useState(false);
  const [checkingSession, setCheckingSession] = useState(true);
  const [sessionError, setSessionError] = useState<string | null>(null);
  const [sessionCheck, setSessionCheck] = useState(0);
  const [signingOut, setSigningOut] = useState(false);
  const [logoutError, setLogoutError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function restoreSession() {
      try {
        const currentUser = await getCurrentUser();
        if (!cancelled) {
          setUser(currentUser);
          setSessionError(null);
        }
      } catch {
        if (!cancelled) {
          setSessionError(
            "Unable to connect to the authentication server. Check that AutoOps API is running."
          );
        }
      } finally {
        if (!cancelled) setCheckingSession(false);
      }
    }
    void restoreSession();
    return () => { cancelled = true; };
  }, [sessionCheck]);

  function handleLogin(authenticatedUser: AuthUser) {
    setUser(authenticatedUser);
    setActivePage("dashboard");
    setShowVehicles(false);
    setLogoutError(null);
    setSessionError(null);
  }

  function handleSelectPage(page: PageId) {
    setActivePage(page);
    setShowVehicles(false);
    setLogoutError(null);
  }

  function handleToggleVehicles() {
    setActivePage("dashboard");
    setShowVehicles((current) => !current);
  }

  async function handleLogout() {
    if (signingOut) return;
    setSigningOut(true);
    setLogoutError(null);
    try {
      await logout();
      setUser(null);
      setActivePage("dashboard");
      setShowVehicles(false);
    } catch (cause) {
      setLogoutError(
        cause instanceof Error ? cause.message : "Sign out failed. Please try again."
      );
    } finally {
      setSigningOut(false);
    }
  }

  if (checkingSession) {
    return (
      <main className="flex min-h-screen items-center justify-center bg-[#071422] px-6 text-white">
        <div role="status" className="flex flex-col items-center gap-4 text-center">
          <RefreshCw size={38} className="animate-spin text-cyan-400" />
          <h1 className="text-xl font-bold tracking-wide">AUTOOPS INTELLIGENCE</h1>
          <p className="text-sm text-slate-400">Verifying your secure session...</p>
        </div>
      </main>
    );
  }

  if (sessionError) {
    return (
      <main className="flex min-h-screen items-center justify-center bg-[#071422] px-6 text-white">
        <section className="w-full max-w-md rounded-3xl border border-cyan-400/30 bg-[#10283B] p-8 text-center shadow-xl">
          <ShieldCheck size={42} className="mx-auto mb-5 text-cyan-400" />
          <h1 className="text-2xl font-bold">Connection unavailable</h1>
          <p className="mt-4 text-sm leading-7 text-slate-400">{sessionError}</p>
          <button type="button"
            onClick={() => {
              setCheckingSession(true);
              setSessionError(null);
              setSessionCheck((value) => value + 1);
            }}
            className="mt-7 rounded-xl bg-cyan-400 px-6 py-3 text-sm font-bold text-[#071422] hover:bg-cyan-300">
            Retry Connection
          </button>
        </section>
      </main>
    );
  }

  if (!user) return <Login onLogin={handleLogin} />;

  const currentPage = navigationItems.find((item) => item.id === activePage);

  return (
    <AppLayout activePage={activePage} onSelect={handleSelectPage}>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-4 rounded-xl border border-cyan-500/20 bg-cyan-500/5 px-4 py-3">
        <div className="flex min-w-0 items-center gap-3">
          <ShieldCheck size={21} className="shrink-0 text-cyan-400" />
          <div className="min-w-0">
            <p className="truncate text-sm font-semibold text-white">{user.displayName}</p>
            <p className="truncate text-xs text-slate-400">
              {user.email} · {user.roles.join(", ")}
            </p>
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <button type="button" onClick={handleToggleVehicles}
            className="flex items-center gap-2 rounded-lg border border-cyan-400/30 bg-cyan-400/10 px-4 py-2 text-sm font-semibold text-cyan-300 hover:bg-cyan-400/20">
            <CarFront size={18} />
            {showVehicles ? "Back to Dashboard" : "Manage Vehicles"}
          </button>
          <button type="button" onClick={() => void handleLogout()}
            disabled={signingOut}
            className="flex items-center gap-2 rounded-lg border border-slate-600 px-4 py-2 text-sm font-medium text-slate-200 hover:border-rose-400/50 hover:text-rose-300 disabled:opacity-60">
            <LogOut size={17} />
            {signingOut ? "Signing Out..." : "Sign Out"}
          </button>
        </div>
      </div>

      {logoutError && (
        <div role="alert" className="mb-6 rounded-xl border border-rose-400/30 bg-rose-400/10 px-4 py-3 text-sm text-rose-200">
          {logoutError}
        </div>
      )}

      {showVehicles ? (
        <Vehicles />
      ) : currentPage?.label === "AI Reviews" ? (
        <AIReviews />
      ) : currentPage?.label === "Damage Reports" ? (
        <DamageReports />
      ) : currentPage?.label === "Estimates" ? (
        // The Estimates workspace hosts the catalog first;
        // the estimate builder will be added in a later milestone.
        <RepairCatalog />
      ) : activePage === "dashboard" ? (
        <Dashboard onNavigate={handleSelectPage} />
      ) : (
        <section className="mx-auto max-w-[1100px]">
          <p className="text-xs font-semibold uppercase tracking-[0.2em] text-cyan-400">
            AutoOps Workspace
          </p>
          <h1 className="mt-3 text-3xl font-bold">{currentPage?.label ?? "Workspace"}</h1>
          <div className="mt-8 rounded-3xl border border-cyan-900/40 bg-gradient-to-br from-[#172B40] to-[#0D1C2D] p-8">
            <h2 className="text-xl font-semibold">Workspace ready</h2>
            <p className="mt-3 max-w-xl text-sm leading-7 text-slate-400">
              Navigation to this workspace is working. Dedicated features will be added in later milestones.
            </p>
            <button type="button" onClick={() => handleSelectPage("dashboard")}
              className="mt-6 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-semibold text-[#071422] hover:bg-cyan-300">
              Back to Dashboard
            </button>
          </div>
        </section>
      )}
    </AppLayout>
  );
}
