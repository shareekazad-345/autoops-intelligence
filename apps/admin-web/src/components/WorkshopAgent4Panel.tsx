
import {
  useState,
  type FormEvent,
} from "react";

import {
  Bot,
  CalendarClock,
  CheckCircle2,
  ChevronRight,
  Clock3,
  LoaderCircle,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
  Wrench,
} from "lucide-react";

// ============================================
// AGENT 4 — PLANNING TYPES
// ============================================

type Agent4Option = {
  optionId: string;
  technicianId: string;
  technicianName: string;
  specialty: string;
  startsAtUtc: string;
  endsAtUtc: string;
  durationMinutes: number;
};

type Agent4Plan = {
  status: string;
  previewOnly: boolean;
  aiUsed: boolean;
  provider: string;
  modelName: string | null;
  authorizedEstimate: boolean;
  selectedOption: Agent4Option | null;
  alternativeOptions: Agent4Option[];
  totalCandidateOptions: number;
  reason: string;
  considerations: string[];
  checkedAtUtc: string;
};

type ErrorPayload = {
  message?: string;
  title?: string;
};

type Props = {
  onViewWorkshop: () => void;
};

// ============================================
// UI HELPERS
// ============================================

const panel =
  "rounded-2xl border border-cyan-400/15 bg-[#11253A]";

const field =
  "w-full rounded-xl border border-slate-600/60 " +
  "bg-[#091B2D] px-4 py-3 text-sm text-white " +
  "outline-none focus:border-cyan-400";

function formatTime(value: string): string {
  return new Date(value).toLocaleString("en-LK", {
    timeZone: "Asia/Colombo",
    year: "numeric",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

async function readResponseError(
  response: Response
): Promise<string> {
  try {
    const data = await response.json() as ErrorPayload;

    return (
      data.message ??
      data.title ??
      `HTTP ${response.status}`
    );
  } catch {
    return `Request failed with HTTP ${response.status}`;
  }
}

// ============================================
// AGENT 4 PANEL
// ============================================

export default function WorkshopAgent4Panel({
  onViewWorkshop,
}: Props) {
  const [specialty, setSpecialty] =
    useState("Bodywork");

  const [duration, setDuration] =
    useState(120);

  const [days, setDays] =
    useState(3);

  const [estimateId, setEstimateId] =
    useState("");

  const [loading, setLoading] =
    useState(false);

  const [error, setError] =
    useState<string | null>(null);

  const [result, setResult] =
    useState<Agent4Plan | null>(null);

  // ==========================================
  // EXECUTE AGENT 4
  // ==========================================

  async function runAgent4(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (loading) return;

    setLoading(true);
    setError(null);
    setResult(null);

    try {
      // Fetch CSRF token using the existing
      // ASP.NET Core secure-cookie session.

      const csrfResponse = await fetch(
        "/api/auth/csrf",
        {
          credentials: "include",
          cache: "no-store",
        }
      );

      if (!csrfResponse.ok) {
        throw new Error(
          await readResponseError(csrfResponse)
        );
      }

      const csrf = await csrfResponse.json() as {
        requestToken: string;
      };

      const payload = {
        specialty: specialty.trim(),
        durationMinutes: duration,
        days,
        repairEstimateId:
          estimateId.trim() || null,
      };

      const response = await fetch(
        "/api/workshop/agent4/plan",
        {
          method: "POST",
          credentials: "include",
          headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": csrf.requestToken,
          },
          body: JSON.stringify(payload),
        }
      );

      if (!response.ok) {
        throw new Error(
          await readResponseError(response)
        );
      }

      const data =
        await response.json() as Agent4Plan;

      setResult(data);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to run Agent 4."
      );
    } finally {
      setLoading(false);
    }
  }

  // ==========================================
  // UI
  // ==========================================

  return (
    <main className="min-h-screen bg-[#0B1625] px-4 py-8 text-white md:px-8">
      <div className="mx-auto max-w-[1320px] space-y-6">

        {/* HEADER */}

        <header className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
              <Sparkles size={16} />
              AutoOps Intelligence / Agent 04
            </p>

            <h1 className="mt-3 text-3xl font-bold tracking-tight">
              Workshop & Mobility Coordinator
            </h1>

            <p className="mt-3 max-w-3xl text-sm leading-7 text-slate-400">
              Generate explainable technician scheduling
              recommendations using real workshop
              availability and Gemini reasoning.
              No bookings are automatically confirmed.
            </p>
          </div>

          <button
            type="button"
            onClick={onViewWorkshop}
            className="inline-flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200 transition hover:bg-cyan-400/10"
          >
            <Wrench size={17} />
            Workshop Operations
            <ChevronRight size={16} />
          </button>
        </header>

        {/* SAFETY NOTICE */}

        <div className="flex gap-3 rounded-2xl border border-amber-400/25 bg-amber-400/5 p-5">
          <ShieldAlert
            className="mt-0.5 shrink-0 text-amber-300"
            size={21}
          />

          <div>
            <h2 className="font-semibold text-amber-200">
              Planning Only — Human Authorization Required
            </h2>

            <p className="mt-2 text-sm leading-6 text-amber-100/80">
              Agent 4 ranks existing workshop slots.
              It cannot approve inspections, authorize
              estimates or commit appointments. A Service
              Manager must confirm any real booking.
            </p>
          </div>
        </div>

        {/* PLANNING FORM */}

        <section className={`${panel} p-5 md:p-7`}>
          <div className="flex items-center gap-3">
            <div className="rounded-xl bg-cyan-400/10 p-3">
              <Bot
                size={25}
                className="text-cyan-300"
              />
            </div>

            <div>
              <h2 className="text-xl font-bold">
                Agent 4 Planning Console
              </h2>

              <p className="mt-1 text-sm text-slate-400">
                Select planning constraints and request an advisory result.
              </p>
            </div>
          </div>

          <form
            onSubmit={runAgent4}
            className="mt-7 space-y-5"
          >
            <div className="grid gap-4 md:grid-cols-3">
              <label className="space-y-2 text-sm">
                <span className="text-slate-300">
                  Technician Specialty
                </span>

                <input
                  className={field}
                  value={specialty}
                  onChange={(event) =>
                    setSpecialty(event.target.value)
                  }
                  maxLength={100}
                  placeholder="Bodywork"
                />
              </label>

              <label className="space-y-2 text-sm">
                <span className="text-slate-300">
                  Repair Duration
                </span>

                <select
                  className={field}
                  value={duration}
                  onChange={(event) =>
                    setDuration(Number(event.target.value))
                  }
                >
                  <option value={60}>1 hour</option>
                  <option value={120}>2 hours</option>
                  <option value={180}>3 hours</option>
                  <option value={240}>4 hours</option>
                  <option value={360}>6 hours</option>
                </select>
              </label>

              <label className="space-y-2 text-sm">
                <span className="text-slate-300">
                  Search Period
                </span>

                <select
                  className={field}
                  value={days}
                  onChange={(event) =>
                    setDays(Number(event.target.value))
                  }
                >
                  <option value={1}>Next 1 day</option>
                  <option value={3}>Next 3 days</option>
                  <option value={7}>Next 7 days</option>
                  <option value={14}>Next 14 days</option>
                </select>
              </label>
            </div>

            <label className="block space-y-2 text-sm">
              <span className="text-slate-300">
                Authorized Repair Estimate ID
                <span className="ml-2 text-xs text-slate-500">
                  Optional
                </span>
              </span>

              <input
                className={field}
                value={estimateId}
                onChange={(event) =>
                  setEstimateId(event.target.value)
                }
                placeholder="Leave empty for general capacity planning"
              />

              <p className="text-xs leading-6 text-slate-500">
                Leave this empty to preview workshop
                capacity. Enter a real estimate UUID only
                when the inspection and repair estimate
                have completed the approval workflow.
              </p>
            </label>

            <button
              type="submit"
              disabled={loading}
              className="inline-flex items-center gap-2 rounded-xl bg-cyan-400 px-6 py-3.5 text-sm font-bold text-[#071827] transition hover:bg-cyan-300 disabled:opacity-50"
            >
              {loading ? (
                <LoaderCircle
                  size={19}
                  className="animate-spin"
                />
              ) : (
                <Sparkles size={19} />
              )}

              {loading
                ? "Analyzing Workshop Options..."
                : "Run Agent 4 Planning"}
            </button>
          </form>
        </section>

        {/* ERROR */}

        {error && (
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-5 text-sm text-rose-200"
          >
            <ShieldAlert
              className="shrink-0"
              size={20}
            />
            <p>{error}</p>
          </div>
        )}

        {/* RESULT */}

        {result && (
          <section className="space-y-5">

            {/* EXECUTION SUMMARY */}

            <div className={`${panel} p-5 md:p-7`}>
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <h2 className="flex items-center gap-2 text-xl font-bold">
                    <CheckCircle2
                      size={22}
                      className="text-emerald-300"
                    />
                    Planning Result
                  </h2>

                  <p className="mt-2 text-sm text-slate-400">
                    {result.totalCandidateOptions} candidate
                    slots checked against database availability.
                  </p>
                </div>

                <span
                  className={
                    "rounded-full border px-3 py-1.5 text-xs font-semibold " +
                    (result.aiUsed
                      ? "border-cyan-400/30 bg-cyan-400/10 text-cyan-300"
                      : "border-amber-400/30 bg-amber-400/10 text-amber-300")
                  }
                >
                  {result.aiUsed
                    ? "Gemini Analysis"
                    : "Rules-Based Fallback"}
                </span>
              </div>

              <div className="mt-5 grid gap-3 sm:grid-cols-3">
                <div className="rounded-xl bg-[#091B2D] p-4">
                  <p className="text-xs text-slate-400">
                    Agent Status
                  </p>

                  <p className="mt-2 font-semibold text-white">
                    {result.status}
                  </p>
                </div>

                <div className="rounded-xl bg-[#091B2D] p-4">
                  <p className="text-xs text-slate-400">
                    Decision Source
                  </p>

                  <p className="mt-2 font-semibold text-white">
                    {result.provider}
                  </p>
                </div>

                <div className="rounded-xl bg-[#091B2D] p-4">
                  <p className="text-xs text-slate-400">
                    Appointment Status
                  </p>

                  <p className="mt-2 font-semibold text-amber-300">
                    Not Booked
                  </p>
                </div>
              </div>

              {result.modelName && (
                <p className="mt-4 text-xs text-slate-500">
                  Model: {result.modelName}
                </p>
              )}
            </div>

            {/* PRIMARY RECOMMENDATION */}

            {result.selectedOption && (
              <div className="rounded-2xl border border-cyan-400/35 bg-gradient-to-br from-[#15364A] to-[#10263A] p-6 md:p-7">
                <p className="flex items-center gap-2 text-sm font-bold text-cyan-300">
                  <Sparkles size={18} />
                  Selected Scheduling Recommendation
                </p>

                <div className="mt-5 grid gap-5 md:grid-cols-2">
                  <div>
                    <p className="text-xs uppercase tracking-wider text-slate-400">
                      Technician
                    </p>

                    <h3 className="mt-2 text-2xl font-bold">
                      {result.selectedOption.technicianName}
                    </h3>

                    <p className="mt-2 text-sm text-cyan-300">
                      {result.selectedOption.specialty}
                    </p>
                  </div>

                  <div className="space-y-3 text-sm">
                    <div className="flex items-start gap-2">
                      <CalendarClock
                        className="shrink-0 text-cyan-300"
                        size={18}
                      />

                      <span>
                        {formatTime(
                          result.selectedOption.startsAtUtc
                        )}
                      </span>
                    </div>

                    <div className="flex items-start gap-2">
                      <Clock3
                        className="shrink-0 text-cyan-300"
                        size={18}
                      />

                      <span>
                        Ends:{" "}
                        {formatTime(
                          result.selectedOption.endsAtUtc
                        )}
                      </span>
                    </div>
                  </div>
                </div>

                <div className="mt-6 rounded-xl border border-cyan-400/15 bg-[#081B2A]/65 p-5">
                  <p className="text-sm font-semibold text-cyan-300">
                    Agent 4 Explanation
                  </p>

                  <p className="mt-2 text-sm leading-7 text-slate-200">
                    {result.reason}
                  </p>
                </div>

                <button
                  type="button"
                  onClick={onViewWorkshop}
                  className="mt-6 inline-flex items-center gap-2 rounded-xl border border-cyan-400/30 px-5 py-3 text-sm font-semibold text-cyan-200 transition hover:bg-cyan-400/10"
                >
                  Review Workshop Bookings
                  <ChevronRight size={16} />
                </button>
              </div>
            )}

            {/* ALTERNATIVE OPTIONS */}

            {result.alternativeOptions.length > 0 && (
              <section className={`${panel} p-5 md:p-7`}>
                <h3 className="text-lg font-bold">
                  Alternative Available Slots
                </h3>

                <div className="mt-4 grid gap-3 md:grid-cols-3">
                  {result.alternativeOptions.map((option) => (
                    <div
                      key={option.optionId}
                      className="rounded-xl border border-slate-700 bg-[#091B2D] p-4"
                    >
                      <p className="font-semibold">
                        {option.technicianName}
                      </p>

                      <p className="mt-2 text-xs text-cyan-300">
                        {option.specialty}
                      </p>

                      <p className="mt-3 text-sm text-slate-300">
                        {formatTime(option.startsAtUtc)}
                      </p>

                      <span className="mt-3 inline-block text-xs text-amber-300">
                        Tentative
                      </span>
                    </div>
                  ))}
                </div>
              </section>
            )}

            {/* LIMITATIONS */}

            <div className={`${panel} p-5 md:p-7`}>
              <h3 className="flex items-center gap-2 font-semibold">
                <ShieldCheck
                  size={19}
                  className="text-cyan-300"
                />
                Operational Safeguards
              </h3>

              <div className="mt-4 space-y-2 text-sm leading-6 text-slate-300">
                {result.considerations.map((item, index) => (
                  <p key={`${index}-${item}`}>
                    • {item}
                  </p>
                ))}

                <p>
                  • Availability is checked again before
                  a real appointment can be confirmed.
                </p>

                <p>
                  • This recommendation does not approve
                  a repair or reserve a technician.
                </p>

                <p>
                  • Workshop hours and matching specialties
                  are initial demonstration constraints.
                </p>
              </div>
            </div>
          </section>
        )}

        {/* EMPTY STATE */}

        {!result && !loading && !error && (
          <div className={`${panel} p-10 text-center`}>
            <Bot
              size={38}
              className="mx-auto text-cyan-400"
            />

            <h2 className="mt-4 text-lg font-bold">
              Agent 4 is ready to plan
            </h2>

            <p className="mx-auto mt-2 max-w-xl text-sm leading-7 text-slate-400">
              Run a planning request to compare real
              technician availability and receive a
              grounded scheduling recommendation.
            </p>
          </div>
        )}

        <footer className="py-4 text-center text-xs text-slate-500">
          AutoOps Intelligence · Agent 04 · Advisory Planning
        </footer>
      </div>
    </main>
  );
}
