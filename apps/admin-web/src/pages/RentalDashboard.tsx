
import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type FormEvent,
} from "react";

import {
  AlertTriangle,
  CalendarDays,
  CarFront,
  CheckCircle2,
  ClipboardList,
  CreditCard,
  LoaderCircle,
  Plus,
  RefreshCw,
  Search,
  ShieldCheck,
  X,
} from "lucide-react";

// ============================================
// AUTOOPS INTELLIGENCE
// RENTAL OPERATIONS DASHBOARD
// ============================================
//
// Works with the existing ASP.NET Core API:
//
// GET  /api/rentals/vehicles
// POST /api/rentals/vehicles
// GET  /api/rentals/availability
// GET  /api/rentals/reservations
// POST /api/rentals/reservations
// POST /api/rentals/reservations/{id}/cancel
//
// No repair appointment is required for
// an independent rental reservation.
//
// ============================================

type FleetVehicle = {
  id: string;
  registrationNumber: string;
  make: string;
  model: string;
  year: number;
  category: string;
  dailyRate: number;
  currencyCode: string;
  status?: string;
  isDemo: boolean;
};

type RentalReservation = {
  id: string;
  rentalFleetVehicleId: string;
  registrationNumber: string;
  vehicleName: string;
  customerReference: string;
  linkedRepairAppointmentId: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  status: string;
  dailyRateSnapshot: number;
  chargeableDays: number;
  quotedBaseAmount: number;
  currencyCodeSnapshot: string;
  createdAtUtc: string;
};

type AvailabilityResponse = {
  startsAtUtc: string;
  endsAtUtc: string;
  availableCount: number;
  vehicles: FleetVehicle[];
  note: string;
};

type ApiError = {
  message?: string;
  title?: string;
};

// ============================================
// API HELPERS
// ============================================

async function getJson<T>(url: string): Promise<T> {
  const response = await fetch(url, {
    credentials: "include",
    cache: "no-store",
  });

  let result: unknown;

  try {
    result = await response.json();
  } catch {
    throw new Error(
      `HTTP ${response.status}: Invalid response. ` +
      "Check your login and backend connection."
    );
  }

  if (!response.ok) {
    const error = result as ApiError;

    throw new Error(
      error?.message ??
      error?.title ??
      `Request failed: HTTP ${response.status}`
    );
  }

  return result as T;
}

async function postJson<T>(
  url: string,
  data: object
): Promise<T> {
  const csrf = await getJson<{
    requestToken: string;
  }>("/api/auth/csrf");

  const response = await fetch(url, {
    method: "POST",
    credentials: "include",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrf.requestToken,
    },
    body: JSON.stringify(data),
  });

  let result: unknown;

  try {
    result = await response.json();
  } catch {
    throw new Error(
      `HTTP ${response.status}: Invalid API response.`
    );
  }

  if (!response.ok) {
    const error = result as ApiError;

    throw new Error(
      error?.message ??
      error?.title ??
      `Request failed: HTTP ${response.status}`
    );
  }

  return result as T;
}

// ============================================
// DATE AND PRICE HELPERS
// ============================================

// datetime-local uses the device's local
// timezone. We convert to UTC when sending
// dates to the backend.

function localInputDate(
  daysFromToday: number
): string {
  const date = new Date();

  date.setDate(
    date.getDate() + daysFromToday
  );

  date.setHours(10, 0, 0, 0);

  const pad = (value: number) =>
    String(value).padStart(2, "0");

  return (
    `${date.getFullYear()}-` +
    `${pad(date.getMonth() + 1)}-` +
    `${pad(date.getDate())}T` +
    `${pad(date.getHours())}:` +
    `${pad(date.getMinutes())}`
  );
}

function displayDate(value: string): string {
  return new Date(value).toLocaleString(
    "en-LK",
    {
      timeZone: "Asia/Colombo",
      year: "numeric",
      month: "short",
      day: "numeric",
      hour: "2-digit",
      minute: "2-digit",
    }
  );
}

function formatPrice(
  amount: number,
  currency: string
): string {
  return (
    `${currency} ` +
    Number(amount).toLocaleString("en-LK", {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    })
  );
}

function validateRentalWindow(
  startValue: string,
  endValue: string
) {
  const start = new Date(startValue);
  const end = new Date(endValue);

  if (
    Number.isNaN(start.getTime()) ||
    Number.isNaN(end.getTime())
  ) {
    throw new Error(
      "Choose valid rental start and end dates."
    );
  }

  if (start.getTime() <= Date.now() + 5 * 60000) {
    throw new Error(
      "Rental start must be more than 5 minutes in the future."
    );
  }

  const durationMs =
    end.getTime() - start.getTime();

  if (
    durationMs <= 0 ||
    durationMs > 30 * 86400000
  ) {
    throw new Error(
      "Rental period must be longer than zero and no more than 30 days."
    );
  }

  return {
    startsAtUtc: start.toISOString(),
    endsAtUtc: end.toISOString(),
    chargeableDays: Math.ceil(
      durationMs / 86400000
    ),
  };
}

// ============================================
// SHARED UI STYLES
// ============================================

const panel =
  "rounded-2xl border border-cyan-400/15 " +
  "bg-[#11253A]";

const inputStyle =
  "w-full rounded-xl border border-slate-600/60 " +
  "bg-[#091B2D] px-4 py-3 text-sm text-white " +
  "outline-none transition focus:border-cyan-400";

const primaryButton =
  "inline-flex items-center justify-center gap-2 " +
  "rounded-xl bg-cyan-400 px-5 py-3 " +
  "text-sm font-bold text-[#071827] " +
  "transition hover:bg-cyan-300 " +
  "disabled:cursor-not-allowed disabled:opacity-50";

// ============================================
// RENTAL DASHBOARD
// ============================================

export default function RentalDashboard() {
  // ------------------------------------------
  // DATABASE DATA
  // ------------------------------------------

  const [vehicles, setVehicles] =
    useState<FleetVehicle[]>([]);

  const [reservations, setReservations] =
    useState<RentalReservation[]>([]);

  const [availability, setAvailability] =
    useState<AvailabilityResponse | null>(null);

  // ------------------------------------------
  // DATE SEARCH
  // ------------------------------------------

  const [startDate, setStartDate] =
    useState(() => localInputDate(1));

  const [endDate, setEndDate] =
    useState(() => localInputDate(2));

  // ------------------------------------------
  // RESERVATION STATE
  // ------------------------------------------

  const [selectedVehicle, setSelectedVehicle] =
    useState<FleetVehicle | null>(null);

  const [customerReference, setCustomerReference] =
    useState("");

  const [linkToRepair, setLinkToRepair] =
    useState(false);

  const [repairAppointmentId, setRepairAppointmentId] =
    useState("");

  // ------------------------------------------
  // NEW FLEET VEHICLE FORM
  // ------------------------------------------

  const [showVehicleForm, setShowVehicleForm] =
    useState(false);

  const [registration, setRegistration] =
    useState("");

  const [make, setMake] =
    useState("");

  const [model, setModel] =
    useState("");

  const [year, setYear] =
    useState(new Date().getFullYear());

  const [category, setCategory] =
    useState("Economy");

  const [dailyRate, setDailyRate] =
    useState("9500");

  const [currency, setCurrency] =
    useState("LKR");

  const [isDemo, setIsDemo] =
    useState(true);

  // ------------------------------------------
  // CANCELLATION
  // ------------------------------------------

  const [cancelTarget, setCancelTarget] =
    useState<string | null>(null);

  const [cancelReason, setCancelReason] =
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

  // ==========================================
  // LOAD FLEET AND RESERVATIONS
  // ==========================================

  const refreshData = useCallback(async () => {
    setLoading(true);

    try {
      const [fleet, bookingHistory] =
        await Promise.all([
          getJson<FleetVehicle[]>(
            "/api/rentals/vehicles"
          ),
          getJson<RentalReservation[]>(
            "/api/rentals/reservations"
          ),
        ]);

      setVehicles(fleet);
      setReservations(bookingHistory);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to load rental data."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void refreshData();
  }, [refreshData]);

  // ==========================================
  // SEARCH AVAILABILITY
  // ==========================================

  async function searchAvailability(
    startValue = startDate,
    endValue = endDate
  ) {
    setSearching(true);
    setError(null);

    try {
      const window = validateRentalWindow(
        startValue,
        endValue
      );

      const params = new URLSearchParams({
        startsAtUtc: window.startsAtUtc,
        endsAtUtc: window.endsAtUtc,
      });

      const result =
        await getJson<AvailabilityResponse>(
          `/api/rentals/availability?${params}`
        );

      setAvailability(result);
      setSelectedVehicle(null);
    } catch (err) {
      setAvailability(null);
      setSelectedVehicle(null);

      setError(
        err instanceof Error
          ? err.message
          : "Unable to search rental availability."
      );
    } finally {
      setSearching(false);
    }
  }

  // ==========================================
  // ADD RENTAL VEHICLE
  // ==========================================

  async function createVehicle(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving) return;

    setSaving(true);
    setError(null);
    setNotice(null);

    try {
      await postJson("/api/rentals/vehicles", {
        registrationNumber:
          registration.trim().toUpperCase(),

        make: make.trim(),
        model: model.trim(),
        year,
        category,
        dailyRate: Number(dailyRate),
        currencyCode: currency.trim().toUpperCase(),
        isDemo,
      });

      setNotice(
        "Rental vehicle registered successfully."
      );

      setRegistration("");
      setMake("");
      setModel("");
      setShowVehicleForm(false);

      await refreshData();

      if (availability) {
        await searchAvailability();
      }
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to register rental vehicle."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // RESERVE A VEHICLE
  // ==========================================

  async function createReservation(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving || !selectedVehicle) return;

    setSaving(true);
    setError(null);
    setNotice(null);

    try {
      const window = validateRentalWindow(
        startDate,
        endDate
      );

      if (
        linkToRepair &&
        !repairAppointmentId.trim()
      ) {
        throw new Error(
          "Provide a confirmed repair appointment ID or disable repair linkage."
        );
      }

      await postJson(
        "/api/rentals/reservations",
        {
          rentalFleetVehicleId:
            selectedVehicle.id,

          customerReference:
            customerReference.trim(),

          startsAtUtc:
            window.startsAtUtc,

          endsAtUtc:
            window.endsAtUtc,

          linkedRepairAppointmentId:
            linkToRepair
              ? repairAppointmentId.trim()
              : null,
        }
      );

      setNotice(
        "Rental reservation saved. Payment, identity verification and vehicle handover are separate steps."
      );

      setSelectedVehicle(null);
      setCustomerReference("");
      setRepairAppointmentId("");
      setLinkToRepair(false);

      await refreshData();
      await searchAvailability();
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Rental reservation failed."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // CANCEL RESERVATION
  // ==========================================

  async function cancelReservation(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (!cancelTarget || saving) return;

    setSaving(true);
    setError(null);
    setNotice(null);

    try {
      await postJson(
        `/api/rentals/reservations/${cancelTarget}/cancel`,
        { reason: cancelReason.trim() }
      );

      setNotice(
        "Rental reservation cancelled."
      );

      setCancelTarget(null);
      setCancelReason("");

      await refreshData();

      if (availability) {
        await searchAvailability();
      }
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Cancellation failed."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // CALCULATED DASHBOARD METRICS
  // ==========================================

  const activeFleetCount = vehicles.filter(
    (vehicle) => vehicle.status === "Active"
  ).length;

  const activeReservations = reservations.filter(
    (reservation) =>
      reservation.status === "Reserved"
  ).length;

  const rentalQuote = useMemo(() => {
    if (!selectedVehicle) return null;

    try {
      const window = validateRentalWindow(
        startDate,
        endDate
      );

      return {
        days: window.chargeableDays,

        amount:
          window.chargeableDays *
          selectedVehicle.dailyRate,
      };
    } catch {
      return null;
    }
  }, [
    selectedVehicle,
    startDate,
    endDate,
  ]);

  // ==========================================
  // UI
  // ==========================================

  return (
    <main className="min-h-screen bg-[#0B1625] px-4 py-8 text-white md:px-8">
      <div className="mx-auto max-w-[1440px] space-y-6">

        {/* HEADER */}

        <header className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
              <CarFront size={17} />
              AutoOps Intelligence / Rental Operations
            </p>

            <h1 className="mt-3 text-3xl font-bold">
              Vehicle Rental Management
            </h1>

            <p className="mt-2 max-w-3xl text-sm leading-7 text-slate-400">
              Manage rental fleet availability and
              reservations independently from the repair
              workflow. Replacement rentals can optionally
              reference a confirmed repair appointment.
            </p>
          </div>

          <button
            type="button"
            onClick={() => {
              setError(null);
              void refreshData();

              if (availability) {
                void searchAvailability();
              }
            }}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200 hover:bg-cyan-400/10"
          >
            <RefreshCw size={17} />
            Refresh Data
          </button>
        </header>

        {/* NOTIFICATIONS */}

        {error && (
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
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

        {/* KPIS */}

        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {[
            {
              label: "Total Fleet Vehicles",
              value: vehicles.length,
              icon: CarFront,
            },
            {
              label: "Active Fleet",
              value: activeFleetCount,
              icon: CheckCircle2,
            },
            {
              label: "Active Reservations",
              value: activeReservations,
              icon: ClipboardList,
            },
            {
              label: "Available in Search",
              value: availability?.availableCount ?? "—",
              icon: CalendarDays,
            },
          ].map((metric) => {
            const Icon = metric.icon;

            return (
              <div
                key={metric.label}
                className={`${panel} p-5`}
              >
                <div className="flex items-center justify-between">
                  <p className="text-sm text-slate-400">
                    {metric.label}
                  </p>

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

        {/* OPERATIONAL NOTICE */}

        <div className="flex items-start gap-3 rounded-xl border border-amber-400/20 bg-amber-400/5 p-4">
          <ShieldCheck
            size={20}
            className="shrink-0 text-amber-300"
          />

          <p className="text-sm leading-6 text-slate-300">
            This is a staff-operated rental reservation
            system. The quoted base amount is not a
            completed payment or final invoice. Customer
            identity, driving eligibility, insurance,
            contracts and vehicle handover require
            separate verification.
          </p>
        </div>

        {/* FLEET INVENTORY */}

        <section className={`${panel} p-5 md:p-6`}>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div>
              <h2 className="flex items-center gap-2 text-xl font-bold">
                <CarFront
                  size={21}
                  className="text-cyan-300"
                />
                Rental Fleet Inventory
              </h2>

              <p className="mt-2 text-sm text-slate-400">
                Registered vehicles from PostgreSQL
              </p>
            </div>

            <button
              type="button"
              onClick={() =>
                setShowVehicleForm((value) => !value)
              }
              className={primaryButton}
            >
              <Plus size={17} />
              {showVehicleForm
                ? "Close Form"
                : "Add Rental Vehicle"}
            </button>
          </div>

          {/* ADD VEHICLE FORM */}

          {showVehicleForm && (
            <form
              onSubmit={createVehicle}
              className="mt-6 space-y-4 rounded-xl border border-cyan-400/15 bg-[#091B2D] p-5"
            >
              <h3 className="font-semibold">
                Register Fleet Vehicle
              </h3>

              <div className="grid gap-4 md:grid-cols-3">
                <input
                  className={inputStyle}
                  placeholder="Registration number"
                  value={registration}
                  onChange={(e) =>
                    setRegistration(e.target.value)
                  }
                  required
                />

                <input
                  className={inputStyle}
                  placeholder="Make e.g. Toyota"
                  value={make}
                  onChange={(e) =>
                    setMake(e.target.value)
                  }
                  required
                />

                <input
                  className={inputStyle}
                  placeholder="Model e.g. Aqua"
                  value={model}
                  onChange={(e) =>
                    setModel(e.target.value)
                  }
                  required
                />

                <label className="space-y-2 text-sm">
                  <span className="text-slate-300">
                    Manufacturing Year
                  </span>

                  <input
                    type="number"
                    className={inputStyle}
                    min={1980}
                    max={new Date().getFullYear() + 1}
                    value={year}
                    onChange={(e) =>
                      setYear(Number(e.target.value))
                    }
                    required
                  />
                </label>

                <label className="space-y-2 text-sm">
                  <span className="text-slate-300">
                    Vehicle Category
                  </span>

                  <select
                    className={inputStyle}
                    value={category}
                    onChange={(e) =>
                      setCategory(e.target.value)
                    }
                  >
                    <option>Economy</option>
                    <option>Sedan</option>
                    <option>SUV</option>
                    <option>Luxury</option>
                    <option>Van</option>
                  </select>
                </label>

                <label className="space-y-2 text-sm">
                  <span className="text-slate-300">
                    Daily Rental Rate
                  </span>

                  <input
                    type="number"
                    min="0.01"
                    step="0.01"
                    className={inputStyle}
                    value={dailyRate}
                    onChange={(e) =>
                      setDailyRate(e.target.value)
                    }
                    required
                  />
                </label>
              </div>

              <div className="flex flex-wrap items-center gap-4">
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  Currency
                  <input
                    value={currency}
                    onChange={(e) =>
                      setCurrency(e.target.value)
                    }
                    maxLength={3}
                    className="w-20 rounded-lg border border-slate-600 bg-[#10263A] px-3 py-2"
                  />
                </label>

                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={isDemo}
                    onChange={(e) =>
                      setIsDemo(e.target.checked)
                    }
                    className="accent-cyan-400"
                  />
                  Demonstration vehicle
                </label>
              </div>

              <button
                type="submit"
                disabled={saving}
                className={primaryButton}
              >
                {saving
                  ? "Registering..."
                  : "Register Rental Vehicle"}
              </button>
            </form>
          )}

          {/* FLEET CARDS */}

          <div className="mt-6 grid gap-4 md:grid-cols-2 xl:grid-cols-3">
            {vehicles.map((vehicle) => (
              <div
                key={vehicle.id}
                className="rounded-xl border border-slate-700/70 bg-[#091B2D] p-5"
              >
                <div className="flex items-start justify-between gap-3">
                  <div className="rounded-xl bg-cyan-400/10 p-3">
                    <CarFront
                      size={25}
                      className="text-cyan-300"
                    />
                  </div>

                  <span className="text-xs text-emerald-300">
                    {vehicle.status ?? "Active"}
                  </span>
                </div>

                <h3 className="mt-4 text-lg font-bold">
                  {vehicle.make} {vehicle.model}
                </h3>

                <p className="mt-1 text-sm text-slate-400">
                  {vehicle.registrationNumber}
                  {" · "}
                  {vehicle.year}
                </p>

                <div className="mt-4 flex flex-wrap gap-2">
                  <span className="rounded-full border border-cyan-400/20 px-3 py-1 text-xs text-cyan-200">
                    {vehicle.category}
                  </span>

                  {vehicle.isDemo && (
                    <span className="rounded-full border border-amber-400/20 px-3 py-1 text-xs text-amber-300">
                      DEMO
                    </span>
                  )}
                </div>

                <p className="mt-5 text-xl font-bold">
                  {formatPrice(
                    vehicle.dailyRate,
                    vehicle.currencyCode
                  )}
                  <span className="ml-2 text-xs font-normal text-slate-400">
                    / day
                  </span>
                </p>
              </div>
            ))}
          </div>

          {!loading && vehicles.length === 0 && (
            <p className="mt-6 text-sm text-slate-400">
              No rental vehicles registered yet.
            </p>
          )}
        </section>

        {/* AVAILABILITY SEARCH */}

        <section className={`${panel} p-5 md:p-6`}>
          <h2 className="flex items-center gap-2 text-xl font-bold">
            <Search
              size={21}
              className="text-cyan-300"
            />
            Search Rental Availability
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Select the rental period. Inputs use your
            device's local timezone and are converted
            to UTC before checking availability.
          </p>

          <form
            onSubmit={(event) => {
              event.preventDefault();
              void searchAvailability();
            }}
            className="mt-6 grid gap-4 md:grid-cols-[1fr_1fr_auto]"
          >
            <label className="space-y-2 text-sm">
              <span className="text-slate-300">
                Rental Start
              </span>

              <input
                type="datetime-local"
                className={inputStyle}
                value={startDate}
                onChange={(e) => {
                  setStartDate(e.target.value);
                  setAvailability(null);
                  setSelectedVehicle(null);
                }}
                required
              />
            </label>

            <label className="space-y-2 text-sm">
              <span className="text-slate-300">
                Rental End
              </span>

              <input
                type="datetime-local"
                className={inputStyle}
                value={endDate}
                onChange={(e) => {
                  setEndDate(e.target.value);
                  setAvailability(null);
                  setSelectedVehicle(null);
                }}
                required
              />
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

              Find Available Cars
            </button>
          </form>

          {/* AVAILABLE CARS */}

          {availability && (
            <>
              <div className="mt-7 flex flex-wrap items-center justify-between gap-3">
                <h3 className="font-semibold">
                  {availability.availableCount}
                  {" "}Available Vehicles
                </h3>

                <span className="text-xs text-amber-300">
                  Availability is provisional
                </span>
              </div>

              <div className="mt-4 grid gap-4 md:grid-cols-2 xl:grid-cols-3">
                {availability.vehicles.map((vehicle) => {
                  const selected =
                    selectedVehicle?.id === vehicle.id;

                  return (
                    <div
                      key={vehicle.id}
                      className={
                        "rounded-xl border p-5 " +
                        (selected
                          ? "border-cyan-400 bg-cyan-400/10"
                          : "border-slate-700 bg-[#091B2D]")
                      }
                    >
                      <div className="flex items-center gap-3">
                        <CarFront
                          className="text-cyan-300"
                          size={27}
                        />

                        <div>
                          <h4 className="font-bold">
                            {vehicle.make} {vehicle.model}
                          </h4>

                          <p className="text-xs text-slate-400">
                            {vehicle.category}
                          </p>
                        </div>
                      </div>

                      <p className="mt-4 font-semibold text-white">
                        {formatPrice(
                          vehicle.dailyRate,
                          vehicle.currencyCode
                        )} / day
                      </p>

                      <p className="mt-2 text-xs text-slate-400">
                        {vehicle.registrationNumber}
                      </p>

                      <button
                        type="button"
                        onClick={() => {
                          setSelectedVehicle(vehicle);
                          setError(null);
                        }}
                        className={
                          "mt-5 w-full rounded-xl px-4 py-3 text-sm font-semibold " +
                          (selected
                            ? "bg-cyan-400 text-[#071827]"
                            : "border border-cyan-400/30 text-cyan-300 hover:bg-cyan-400/10")
                        }
                      >
                        {selected
                          ? "Selected"
                          : "Select Vehicle"}
                      </button>
                    </div>
                  );
                })}
              </div>

              {availability.availableCount === 0 && (
                <div className="mt-4 rounded-xl border border-slate-700 bg-[#091B2D] p-6 text-center text-sm text-slate-400">
                  No rental vehicles are available for
                  this period. Try other dates.
                </div>
              )}
            </>
          )}
        </section>

        {/* RESERVATION FORM */}

        {selectedVehicle && availability && (
          <section className={`${panel} p-5 md:p-6`}>
            <div className="flex items-center justify-between gap-3">
              <h2 className="flex items-center gap-2 text-xl font-bold">
                <CalendarDays
                  size={21}
                  className="text-cyan-300"
                />
                Create Rental Reservation
              </h2>

              <button
                type="button"
                onClick={() => setSelectedVehicle(null)}
                className="text-slate-400 hover:text-white"
                aria-label="Close reservation form"
              >
                <X size={20} />
              </button>
            </div>

            <p className="mt-3 text-sm text-slate-400">
              Selected:{" "}
              <span className="font-semibold text-white">
                {selectedVehicle.make}
                {" "}
                {selectedVehicle.model}
              </span>
            </p>

            <form
              onSubmit={createReservation}
              className="mt-6 space-y-5"
            >
              <label className="block space-y-2 text-sm">
                <span className="text-slate-300">
                  Customer Booking Reference
                </span>

                <input
                  className={inputStyle}
                  value={customerReference}
                  onChange={(e) =>
                    setCustomerReference(e.target.value)
                  }
                  placeholder="e.g. CUST-BOOKING-001"
                  pattern="[A-Za-z0-9][A-Za-z0-9._-]{2,63}"
                  minLength={3}
                  maxLength={64}
                  required
                />

                <p className="text-xs text-slate-500">
                  Use an internal reference, not a
                  customer's name or phone number.
                </p>
              </label>

              <label className="flex items-center gap-3 text-sm text-slate-300">
                <input
                  type="checkbox"
                  checked={linkToRepair}
                  onChange={(e) =>
                    setLinkToRepair(e.target.checked)
                  }
                  className="accent-cyan-400"
                />
                Link to an existing repair appointment
                (optional)
              </label>

              {linkToRepair && (
                <label className="block space-y-2 text-sm">
                  <span className="text-slate-300">
                    Confirmed Repair Appointment ID
                  </span>

                  <input
                    className={inputStyle}
                    value={repairAppointmentId}
                    onChange={(e) =>
                      setRepairAppointmentId(e.target.value)
                    }
                    placeholder="Enter existing appointment UUID"
                    required
                  />
                </label>
              )}

              {/* QUOTE */}

              {rentalQuote && (
                <div className="rounded-xl border border-cyan-400/20 bg-[#091B2D] p-5">
                  <div className="flex items-center gap-2 font-semibold text-cyan-300">
                    <CreditCard size={19} />
                    Rental Base Quote
                  </div>

                  <div className="mt-4 flex flex-wrap justify-between gap-3 text-sm">
                    <span className="text-slate-400">
                      Chargeable days
                    </span>

                    <span>
                      {rentalQuote.days}
                    </span>
                  </div>

                  <div className="mt-2 flex flex-wrap justify-between gap-3 text-sm">
                    <span className="text-slate-400">
                      Daily rate
                    </span>

                    <span>
                      {formatPrice(
                        selectedVehicle.dailyRate,
                        selectedVehicle.currencyCode
                      )}
                    </span>
                  </div>

                  <div className="mt-4 flex flex-wrap justify-between gap-3 border-t border-slate-700 pt-4">
                    <span className="font-semibold">
                      Quoted Base Amount
                    </span>

                    <span className="text-xl font-bold text-cyan-300">
                      {formatPrice(
                        rentalQuote.amount,
                        selectedVehicle.currencyCode
                      )}
                    </span>
                  </div>

                  <p className="mt-3 text-xs leading-5 text-slate-400">
                    Each commenced 24-hour period counts
                    as one day. Taxes, deposits, insurance
                    and extras are not included.
                    The server recalculates the quote.
                  </p>
                </div>
              )}

              <div className="flex flex-wrap gap-3">
                <button
                  type="submit"
                  disabled={saving || !rentalQuote}
                  className={primaryButton}
                >
                  {saving
                    ? "Saving Reservation..."
                    : "Confirm Staff Reservation"}
                </button>

                <button
                  type="button"
                  onClick={() => setSelectedVehicle(null)}
                  className="rounded-xl border border-slate-600 px-5 py-3 text-sm text-slate-300"
                >
                  Cancel Selection
                </button>
              </div>
            </form>
          </section>
        )}

        {/* RESERVATION HISTORY */}

        <section className={`${panel} p-5 md:p-6`}>
          <h2 className="flex items-center gap-2 text-xl font-bold">
            <ClipboardList
              size={21}
              className="text-cyan-300"
            />
            Rental Reservation History
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Staff reservations saved in PostgreSQL.
            Times below are displayed in Sri Lanka time.
          </p>

          <div className="mt-5 overflow-x-auto">
            <table className="w-full min-w-[900px] text-left text-sm">
              <thead className="border-b border-slate-700 text-xs uppercase tracking-wider text-slate-400">
                <tr>
                  <th className="px-3 py-4">Vehicle</th>
                  <th className="px-3 py-4">Reference</th>
                  <th className="px-3 py-4">Start</th>
                  <th className="px-3 py-4">End</th>
                  <th className="px-3 py-4">Quote</th>
                  <th className="px-3 py-4">Status</th>
                  <th className="px-3 py-4">Action</th>
                </tr>
              </thead>

              <tbody>
                {reservations.map((reservation) => {
                  const canCancel =
                    reservation.status === "Reserved" &&
                    new Date(
                      reservation.startsAtUtc
                    ).getTime() > Date.now();

                  return (
                    <tr
                      key={reservation.id}
                      className="border-b border-slate-700/50"
                    >
                      <td className="px-3 py-4">
                        <p className="font-semibold">
                          {reservation.vehicleName}
                        </p>

                        <p className="mt-1 text-xs text-slate-500">
                          {reservation.registrationNumber}
                        </p>
                      </td>

                      <td className="px-3 py-4 text-slate-300">
                        {reservation.customerReference}
                      </td>

                      <td className="px-3 py-4 text-slate-300">
                        {displayDate(
                          reservation.startsAtUtc
                        )}
                      </td>

                      <td className="px-3 py-4 text-slate-300">
                        {displayDate(
                          reservation.endsAtUtc
                        )}
                      </td>

                      <td className="px-3 py-4">
                        {formatPrice(
                          reservation.quotedBaseAmount,
                          reservation.currencyCodeSnapshot
                        )}
                      </td>

                      <td className="px-3 py-4">
                        <span
                          className={
                            reservation.status === "Reserved"
                              ? "text-emerald-300"
                              : "text-slate-400"
                          }
                        >
                          {reservation.status}
                        </span>
                      </td>

                      <td className="px-3 py-4">
                        {canCancel ? (
                          <button
                            type="button"
                            onClick={() => {
                              setCancelTarget(reservation.id);
                              setCancelReason("");
                            }}
                            className="text-xs font-semibold text-rose-300 hover:text-rose-200"
                          >
                            Cancel Reservation
                          </button>
                        ) : (
                          <span className="text-xs text-slate-500">
                            —
                          </span>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>

            {!loading && reservations.length === 0 && (
              <p className="py-8 text-center text-sm text-slate-400">
                No rental reservations found.
              </p>
            )}
          </div>

          {/* CANCELLATION FORM */}

          {cancelTarget && (
            <form
              onSubmit={cancelReservation}
              className="mt-6 space-y-4 rounded-xl border border-rose-400/20 bg-rose-400/5 p-5"
            >
              <h3 className="font-semibold text-rose-200">
                Cancel Reservation
              </h3>

              <p className="text-sm text-slate-400">
                The cancellation is recorded in the
                database audit fields. Only eligible
                future reservations can be cancelled
                through this endpoint.
              </p>

              <textarea
                className={inputStyle}
                value={cancelReason}
                onChange={(e) =>
                  setCancelReason(e.target.value)
                }
                minLength={10}
                maxLength={500}
                rows={3}
                placeholder="Enter cancellation reason (at least 10 characters)"
                required
              />

              <div className="flex flex-wrap gap-3">
                <button
                  type="submit"
                  disabled={saving}
                  className="rounded-xl bg-rose-500 px-5 py-3 text-sm font-bold text-white hover:bg-rose-400 disabled:opacity-50"
                >
                  Confirm Cancellation
                </button>

                <button
                  type="button"
                  onClick={() => setCancelTarget(null)}
                  className="rounded-xl border border-slate-600 px-5 py-3 text-sm text-slate-300"
                >
                  Keep Reservation
                </button>
              </div>
            </form>
          )}
        </section>

        <footer className="py-5 text-center text-xs text-slate-500">
          AutoOps Intelligence · Rental Operations ·
          Staff Reservation Management
        </footer>
      </div>
    </main>
  );
}
