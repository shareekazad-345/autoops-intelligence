
import {
  useCallback,
  useEffect,
  useState,
  type FormEvent,
} from "react";

import {
  ArrowLeft,
  CalendarDays,
  CheckCircle2,
  Clock3,
  LoaderCircle,
  Plus,
  RefreshCw,
  ShieldCheck,
  Users,
  Wrench,
  AlertTriangle,
  Search,
  ClipboardList,
} from "lucide-react";

// ============================================
// AUTOOPS INTELLIGENCE
// WORKSHOP OPERATIONS DASHBOARD
// ============================================

// API TYPES

type Technician = {
  id: string;
  fullName: string;
  specialty: string;
  isActive: boolean;
};

type Recommendation = {
  technicianId: string;
  technicianName: string;
  specialty: string;
  startsAtUtc: string;
  endsAtUtc: string;
  durationMinutes: number;
  status: string;
  requiresHumanConfirmation: boolean;
  requiresAuthorizedRepairEstimate: boolean;
};

type RecommendationResponse = {
  status: string;
  timeZone: string;
  recommendationCount: number;
  recommendations: Recommendation[];
  message: string;
};

type RepairAppointment = {
  id: string;
  repairEstimateId: string;
  technicianId: string;
  technicianName: string;
  startsAtUtc: string;
  endsAtUtc: string;
  status: string;
  notes: string;
};

type ApiError = {
  message?: string;
  title?: string;
};

// ============================================
// API HELPERS
// ============================================

async function api<T>(
  url: string,
  options: RequestInit = {}
): Promise<T> {
  const response = await fetch(url, {
    ...options,
    credentials: "include",
    cache: "no-store",
  });

  const raw = await response.text();

  let data: unknown = null;

  try {
    data = raw ? JSON.parse(raw) : null;
  } catch {
    throw new Error(
      `HTTP ${response.status}: Invalid API response. ` +
      "Check that you are signed in and the backend is running."
    );
  }

  if (!response.ok) {
    const error = data as ApiError | null;

    throw new Error(
      error?.message ??
      error?.title ??
      `Request failed with HTTP ${response.status}`
    );
  }

  return data as T;
}

async function post<T>(
  url: string,
  payload: object
): Promise<T> {
  const csrf = await api<{ requestToken: string }>(
    "/api/auth/csrf"
  );

  return api<T>(url, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrf.requestToken,
    },
    body: JSON.stringify(payload),
  });
}

// ============================================
// DATE HELPERS
// ============================================

function localDate(utc: string): string {
  return new Date(utc).toLocaleString("en-LK", {
    timeZone: "Asia/Colombo",
    year: "numeric",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

function shortId(value: string): string {
  return value.slice(0, 8).toUpperCase();
}

const surface =
  "rounded-2xl border border-cyan-400/15 bg-[#11253A]";

const inputStyle =
  "w-full rounded-xl border border-slate-600/60 " +
  "bg-[#091B2D] px-4 py-3 text-sm text-white " +
  "outline-none transition focus:border-cyan-400";

const primaryButton =
  "inline-flex items-center justify-center gap-2 " +
  "rounded-xl bg-cyan-400 px-5 py-3 text-sm " +
  "font-bold text-[#071827] transition hover:bg-cyan-300 " +
  "disabled:cursor-not-allowed disabled:opacity-50";

// ============================================
// WORKSHOP DASHBOARD
// ============================================

export default function WorkshopDashboard() {
  // ------------------------------------------
  // DATA
  // ------------------------------------------

  const [technicians, setTechnicians] =
    useState<Technician[]>([]);

  const [appointments, setAppointments] =
    useState<RepairAppointment[]>([]);

  const [recommendations, setRecommendations] =
    useState<Recommendation[]>([]);

  // ------------------------------------------
  // FILTERS
  // ------------------------------------------

  const [specialty, setSpecialty] =
    useState("Bodywork");

  const [duration, setDuration] =
    useState(120);

  const [days, setDays] =
    useState(3);

  // ------------------------------------------
  // BOOKING FORM
  // ------------------------------------------

  const [selectedSlot, setSelectedSlot] =
    useState<Recommendation | null>(null);

  const [estimateId, setEstimateId] =
    useState("");

  const [bookingNotes, setBookingNotes] =
    useState("");

  // ------------------------------------------
  // TECHNICIAN FORM
  // ------------------------------------------

  const [showTechnicianForm, setShowTechnicianForm] =
    useState(false);

  const [technicianName, setTechnicianName] =
    useState("");

  const [technicianSpecialty, setTechnicianSpecialty] =
    useState("");

  // ------------------------------------------
  // UI STATE
  // ------------------------------------------

  const [loading, setLoading] =
    useState(true);

  const [searching, setSearching] =
    useState(false);

  const [saving, setSaving] =
    useState(false);

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  const [recommendationStatus, setRecommendationStatus] =
    useState("");

  // ==========================================
  // LOAD TECHNICIANS AND APPOINTMENTS
  // ==========================================

  const refreshDashboard = useCallback(async () => {
    setLoading(true);
    setError(null);

    try {
      const [technicianData, appointmentData] =
        await Promise.all([
          api<Technician[]>(
            "/api/workshop/technicians"
          ),
          api<RepairAppointment[]>(
            "/api/repair-appointments"
          ),
        ]);

      setTechnicians(technicianData);
      setAppointments(appointmentData);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to load workshop data."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  // ==========================================
  // LOAD SCHEDULING RECOMMENDATIONS
  // ==========================================

  const loadRecommendations = useCallback(
    async (
      specialtyValue: string,
      durationValue: number,
      daysValue: number
    ) => {
      setSearching(true);
      setError(null);

      try {
        const params = new URLSearchParams({
          days: String(daysValue),
          durationMinutes: String(durationValue),
          specialty: specialtyValue,
          maxResults: "12",
        });

        const result =
          await api<RecommendationResponse>(
            `/api/workshop/recommendations?${params}`
          );

        setRecommendations(
          result.recommendations ?? []
        );

        setRecommendationStatus(result.status);

        // Clear any previous selection because
        // the candidate list may have changed.

        setSelectedSlot(null);
      } catch (err) {
        setRecommendations([]);

        setError(
          err instanceof Error
            ? err.message
            : "Failed to load recommendations."
        );
      } finally {
        setSearching(false);
      }
    },
    []
  );

  // ==========================================
  // INITIAL LOAD
  // ==========================================

  useEffect(() => {
    void refreshDashboard();

    void loadRecommendations(
      "Bodywork",
      120,
      3
    );
  }, [
    refreshDashboard,
    loadRecommendations,
  ]);

  // ==========================================
  // REGISTER TECHNICIAN
  // ==========================================

  async function createTechnician(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving) return;

    setSaving(true);
    setError(null);
    setNotice(null);

    try {
      await post("/api/workshop/technicians", {
        fullName: technicianName.trim(),
        specialty: technicianSpecialty.trim(),
      });

      setTechnicianName("");
      setTechnicianSpecialty("");

      setShowTechnicianForm(false);

      setNotice("Technician registered successfully.");

      await refreshDashboard();

      await loadRecommendations(
        specialty,
        duration,
        days
      );
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to register technician."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // CONFIRM REAL REPAIR APPOINTMENT
  // ==========================================

  async function confirmAppointment(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (!selectedSlot || saving) return;

    setSaving(true);
    setError(null);
    setNotice(null);

    try {
      await post("/api/repair-appointments", {
        repairEstimateId: estimateId.trim(),

        technicianId: selectedSlot.technicianId,

        startsAtUtc: selectedSlot.startsAtUtc,

        endsAtUtc: selectedSlot.endsAtUtc,

        notes: bookingNotes.trim(),
      });

      setNotice(
        "Repair appointment confirmed and saved."
      );

      setSelectedSlot(null);
      setEstimateId("");
      setBookingNotes("");

      await refreshDashboard();

      await loadRecommendations(
        specialty,
        duration,
        days
      );
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Appointment confirmation failed."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // FILTER RECOMMENDATIONS
  // ==========================================

  function searchRecommendations(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    setNotice(null);

    void loadRecommendations(
      specialty,
      duration,
      days
    );
  }

  const activeAppointments =
    appointments.filter(
      (appointment) =>
        appointment.status === "Confirmed"
    );

  const activeTechnicians =
    technicians.filter(
      (technician) => technician.isActive
    );

  // ==========================================
  // UI
  // ==========================================

  return (
    <main className="min-h-screen bg-[#0B1625] px-4 py-6 text-slate-100 md:px-8">
      <div className="mx-auto max-w-[1440px] space-y-6">

        {/* ====================================
            TOP NAVIGATION
        ==================================== */}

        <header className="flex flex-wrap items-center justify-between gap-4 border-b border-cyan-400/15 pb-6">
          <div className="flex items-center gap-3">
            <div className="rounded-2xl border border-cyan-400/30 bg-cyan-400/10 p-3">
              <Wrench
                size={27}
                className="text-cyan-300"
              />
            </div>

            <div>
              <p className="text-xs font-bold uppercase tracking-[0.22em] text-cyan-400">
                AutoOps Intelligence
              </p>

              <h1 className="mt-1 text-2xl font-bold tracking-tight md:text-3xl">
                Workshop Operations
              </h1>

              <p className="mt-1 text-sm text-slate-400">
                Technician scheduling and repair appointments
              </p>
            </div>
          </div>

          <div className="flex gap-3">
            <a
              href="/"
              className="inline-flex items-center gap-2 rounded-xl border border-slate-600 px-4 py-3 text-sm font-medium text-slate-200 hover:border-cyan-400/50"
            >
              <ArrowLeft size={16} />
              Main Dashboard
            </a>

            <button
              type="button"
              onClick={() => {
                void refreshDashboard();
                void loadRecommendations(
                  specialty,
                  duration,
                  days
                );
              }}
              className="inline-flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200 hover:bg-cyan-400/10"
            >
              <RefreshCw size={16} />
              Refresh
            </button>
          </div>
        </header>

        {/* ====================================
            ERROR AND SUCCESS MESSAGES
        ==================================== */}

        {error && (
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-red-400/30 bg-red-400/10 p-4 text-sm text-red-200"
          >
            <AlertTriangle
              size={19}
              className="shrink-0"
            />

            <p>{error}</p>
          </div>
        )}

        {notice && (
          <div
            role="status"
            className="flex items-start gap-3 rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-4 text-sm text-emerald-200"
          >
            <CheckCircle2
              size={19}
              className="shrink-0"
            />

            <p>{notice}</p>
          </div>
        )}

        {/* ====================================
            KPI CARDS
        ==================================== */}

        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {[
            {
              label: "Active Technicians",
              value: activeTechnicians.length,
              icon: Users,
            },
            {
              label: "Confirmed Appointments",
              value: activeAppointments.length,
              icon: CalendarDays,
            },
            {
              label: "Available Suggestions",
              value: recommendations.length,
              icon: Clock3,
            },
            {
              label: "Scheduling Mode",
              value: "Controlled",
              icon: ShieldCheck,
            },
          ].map((metric) => {
            const Icon = metric.icon;

            return (
              <div
                key={metric.label}
                className={`${surface} p-5`}
              >
                <div className="flex items-center justify-between">
                  <span className="text-sm text-slate-400">
                    {metric.label}
                  </span>

                  <Icon
                    size={19}
                    className="text-cyan-300"
                  />
                </div>

                <p className="mt-4 text-3xl font-bold">
                  {loading
                    ? "..."
                    : metric.value}
                </p>
              </div>
            );
          })}
        </div>

        {/* ====================================
            POLICY
        ==================================== */}

        <div className="flex items-start gap-3 rounded-xl border border-amber-400/20 bg-amber-400/5 p-4">
          <ShieldCheck
            size={20}
            className="mt-0.5 shrink-0 text-amber-300"
          />

          <div>
            <p className="font-semibold text-amber-200">
              Human-Authorized Scheduling
            </p>

            <p className="mt-1 text-sm leading-6 text-slate-300">
              Suggested slots are tentative. Only
              authenticated, authorized staff can confirm
              appointments, and the backend requires an
              authorized repair estimate and valid inspection
              approval. An AI recommendation is never a
              confirmed repair booking.
            </p>
          </div>
        </div>

        {/* ====================================
            TECHNICIANS
        ==================================== */}

        <section className={`${surface} p-5 md:p-6`}>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div>
              <h2 className="flex items-center gap-2 text-xl font-bold">
                <Users
                  size={21}
                  className="text-cyan-300"
                />
                Workshop Technicians
              </h2>

              <p className="mt-1 text-sm text-slate-400">
                Registered workshop resources from PostgreSQL
              </p>
            </div>

            <button
              type="button"
              onClick={() =>
                setShowTechnicianForm((value) => !value)
              }
              className={primaryButton}
            >
              <Plus size={17} />
              {showTechnicianForm
                ? "Close Form"
                : "Add Technician"}
            </button>
          </div>

          {showTechnicianForm && (
            <form
              onSubmit={createTechnician}
              className="mt-5 grid gap-3 rounded-xl border border-cyan-400/15 bg-[#0B1D30] p-4 md:grid-cols-[1fr_1fr_auto]"
            >
              <input
                className={inputStyle}
                placeholder="Technician full name"
                value={technicianName}
                onChange={(event) =>
                  setTechnicianName(event.target.value)
                }
                minLength={2}
                maxLength={150}
                required
              />

              <input
                className={inputStyle}
                placeholder="Specialty e.g. Bodywork"
                value={technicianSpecialty}
                onChange={(event) =>
                  setTechnicianSpecialty(event.target.value)
                }
                minLength={2}
                maxLength={100}
                required
              />

              <button
                type="submit"
                disabled={saving}
                className={primaryButton}
              >
                {saving
                  ? "Saving..."
                  : "Register"}
              </button>
            </form>
          )}

          <div className="mt-5 grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {technicians.map((technician) => (
              <div
                key={technician.id}
                className="rounded-xl border border-slate-700/70 bg-[#0B1D30] p-4"
              >
                <div className="flex items-center justify-between gap-2">
                  <h3 className="font-semibold">
                    {technician.fullName}
                  </h3>

                  <span
                    className={
                      technician.isActive
                        ? "text-xs font-medium text-emerald-300"
                        : "text-xs font-medium text-slate-400"
                    }
                  >
                    {technician.isActive
                      ? "Active"
                      : "Inactive"}
                  </span>
                </div>

                <p className="mt-2 text-sm text-cyan-300">
                  {technician.specialty}
                </p>

                <p className="mt-3 text-xs text-slate-500">
                  ID: {shortId(technician.id)}
                </p>
              </div>
            ))}
          </div>

          {!loading && technicians.length === 0 && (
            <p className="mt-5 text-sm text-slate-400">
              No technicians registered yet.
            </p>
          )}
        </section>

        {/* ====================================
            RECOMMENDATIONS
        ==================================== */}

        <section className={`${surface} p-5 md:p-6`}>
          <div>
            <h2 className="flex items-center gap-2 text-xl font-bold">
              <CalendarDays
                size={21}
                className="text-cyan-300"
              />
              Workshop Slot Recommendations
            </h2>

            <p className="mt-2 text-sm text-slate-400">
              Real calendar-based suggestions. All times
              displayed in Sri Lanka time (Asia/Colombo).
            </p>
          </div>

          <form
            onSubmit={searchRecommendations}
            className="mt-6 grid gap-4 md:grid-cols-[1fr_1fr_1fr_auto]"
          >
            <label className="space-y-2 text-sm">
              <span className="text-slate-300">
                Technician Specialty
              </span>

              <input
                className={inputStyle}
                value={specialty}
                onChange={(event) =>
                  setSpecialty(event.target.value)
                }
                placeholder="Bodywork"
                maxLength={100}
              />
            </label>

            <label className="space-y-2 text-sm">
              <span className="text-slate-300">
                Repair Duration
              </span>

              <select
                className={inputStyle}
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
                Search Window
              </span>

              <select
                className={inputStyle}
                value={days}
                onChange={(event) =>
                  setDays(Number(event.target.value))
                }
              >
                <option value={1}>1 day</option>
                <option value={3}>3 days</option>
                <option value={7}>7 days</option>
                <option value={14}>14 days</option>
              </select>
            </label>

            <button
              type="submit"
              disabled={searching}
              className={`${primaryButton} self-end`}
            >
              {searching ? (
                <LoaderCircle
                  size={17}
                  className="animate-spin"
                />
              ) : (
                <Search size={17} />
              )}

              Find Slots
            </button>
          </form>

          <div className="mt-6 flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm font-semibold">
              {recommendations.length} Available Suggestions
            </p>

            <span className="rounded-full border border-cyan-400/20 px-3 py-1 text-xs text-cyan-200">
              {recommendationStatus ||
                "Checking availability"}
            </span>
          </div>

          <div className="mt-4 grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {recommendations.map((slot, index) => {
              const isSelected =
                selectedSlot?.technicianId ===
                  slot.technicianId &&
                selectedSlot?.startsAtUtc ===
                  slot.startsAtUtc;

              return (
                <div
                  key={`${slot.technicianId}-${slot.startsAtUtc}-${index}`}
                  className={
                    "rounded-xl border p-4 transition " +
                    (isSelected
                      ? "border-cyan-400 bg-cyan-400/10"
                      : "border-slate-700/70 bg-[#0B1D30]")
                  }
                >
                  <div className="flex items-center justify-between gap-2">
                    <p className="font-semibold">
                      {slot.technicianName}
                    </p>

                    <span className="text-xs text-amber-300">
                      Tentative
                    </span>
                  </div>

                  <p className="mt-1 text-xs text-cyan-300">
                    {slot.specialty}
                  </p>

                  <div className="mt-4 space-y-2 text-sm text-slate-300">
                    <p>
                      <span className="text-slate-500">
                        From:
                      </span>{" "}
                      {localDate(slot.startsAtUtc)}
                    </p>

                    <p>
                      <span className="text-slate-500">
                        Until:
                      </span>{" "}
                      {localDate(slot.endsAtUtc)}
                    </p>
                  </div>

                  <button
                    type="button"
                    onClick={() => {
                      setSelectedSlot(slot);
                      setError(null);
                      setNotice(null);
                    }}
                    className={
                      "mt-5 w-full rounded-xl px-4 py-2.5 " +
                      "text-sm font-semibold transition " +
                      (isSelected
                        ? "bg-cyan-400 text-[#071827]"
                        : "border border-cyan-400/30 text-cyan-300 hover:bg-cyan-400/10")
                    }
                  >
                    {isSelected
                      ? "Selected"
                      : "Select Slot"}
                  </button>
                </div>
              );
            })}
          </div>

          {!searching &&
            recommendations.length === 0 && (
              <div className="mt-5 rounded-xl border border-slate-700/60 p-6 text-center text-sm text-slate-400">
                No matching slots found. Try another
                specialty, duration, or search window.
              </div>
            )}
        </section>

        {/* ====================================
            APPOINTMENT CONFIRMATION
        ==================================== */}

        {selectedSlot && (
          <section className={`${surface} p-5 md:p-6`}>
            <h2 className="flex items-center gap-2 text-xl font-bold">
              <ShieldCheck
                size={21}
                className="text-cyan-300"
              />
              Confirm Repair Appointment
            </h2>

            <p className="mt-3 text-sm text-slate-400">
              Selected technician:{" "}
              <span className="font-semibold text-white">
                {selectedSlot.technicianName}
              </span>
            </p>

            <p className="mt-1 text-sm text-slate-300">
              {localDate(selectedSlot.startsAtUtc)}
              {" — "}
              {localDate(selectedSlot.endsAtUtc)}
            </p>

            <form
              onSubmit={confirmAppointment}
              className="mt-6 space-y-4"
            >
              <label className="block space-y-2 text-sm">
                <span className="text-slate-300">
                  Authorized Repair Estimate ID
                </span>

                <input
                  className={inputStyle}
                  value={estimateId}
                  onChange={(event) =>
                    setEstimateId(event.target.value)
                  }
                  placeholder="Enter a real repair estimate UUID"
                  required
                />
              </label>

              <label className="block space-y-2 text-sm">
                <span className="text-slate-300">
                  Appointment Notes
                </span>

                <textarea
                  className={inputStyle}
                  value={bookingNotes}
                  onChange={(event) =>
                    setBookingNotes(event.target.value)
                  }
                  maxLength={500}
                  rows={3}
                  placeholder="Optional workshop instructions..."
                />
              </label>

              <p className="text-xs leading-6 text-amber-200">
                Confirmation requires an approved inspection,
                matching human review and an authorized
                estimate. The backend checks those conditions
                again and rejects conflicts. Do not use a
                pending damage report or demonstration
                estimate as authorization.
              </p>

              <div className="flex flex-wrap gap-3">
                <button
                  type="submit"
                  disabled={saving || !estimateId.trim()}
                  className={primaryButton}
                >
                  {saving
                    ? "Confirming..."
                    : "Confirm Appointment"}
                </button>

                <button
                  type="button"
                  onClick={() => setSelectedSlot(null)}
                  className="rounded-xl border border-slate-600 px-5 py-3 text-sm text-slate-300"
                >
                  Cancel Selection
                </button>
              </div>
            </form>
          </section>
        )}

        {/* ====================================
            APPOINTMENT HISTORY
        ==================================== */}

        <section className={`${surface} p-5 md:p-6`}>
          <div>
            <h2 className="flex items-center gap-2 text-xl font-bold">
              <ClipboardList
                size={21}
                className="text-cyan-300"
              />
              Repair Appointment History
            </h2>

            <p className="mt-2 text-sm text-slate-400">
              Saved bookings from PostgreSQL.
            </p>
          </div>

          <div className="mt-5 overflow-x-auto">
            <table className="w-full min-w-[650px] text-left text-sm">
              <thead className="border-b border-slate-700 text-xs uppercase tracking-wider text-slate-400">
                <tr>
                  <th className="px-3 py-4">
                    Technician
                  </th>

                  <th className="px-3 py-4">
                    Start
                  </th>

                  <th className="px-3 py-4">
                    End
                  </th>

                  <th className="px-3 py-4">
                    Estimate
                  </th>

                  <th className="px-3 py-4">
                    Status
                  </th>
                </tr>
              </thead>

              <tbody>
                {appointments.map((appointment) => (
                  <tr
                    key={appointment.id}
                    className="border-b border-slate-700/50"
                  >
                    <td className="px-3 py-4 font-medium">
                      {appointment.technicianName}
                    </td>

                    <td className="px-3 py-4 text-slate-300">
                      {localDate(
                        appointment.startsAtUtc
                      )}
                    </td>

                    <td className="px-3 py-4 text-slate-300">
                      {localDate(
                        appointment.endsAtUtc
                      )}
                    </td>

                    <td className="px-3 py-4 text-slate-400">
                      {shortId(
                        appointment.repairEstimateId
                      )}
                    </td>

                    <td className="px-3 py-4">
                      <span
                        className={
                          appointment.status === "Confirmed"
                            ? "text-emerald-300"
                            : "text-slate-400"
                        }
                      >
                        {appointment.status}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>

            {!loading && appointments.length === 0 && (
              <p className="py-8 text-center text-sm text-slate-400">
                No repair appointments confirmed yet.
                Only properly authorized repairs can
                appear here.
              </p>
            )}
          </div>
        </section>

        <footer className="border-t border-slate-700/60 py-5 text-center text-xs text-slate-500">
          AutoOps Intelligence · Workshop Operations ·
          Sri Lanka Time Zone
        </footer>
      </div>
    </main>
  );
}
