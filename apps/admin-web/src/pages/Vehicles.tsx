
import {
  useEffect,
  useMemo,
  useState,
  type FormEvent,
} from "react";

import {
  CarFront,
  Search,
  RefreshCw,
  AlertCircle,
  Database,
  Plus,
  X,
  CheckCircle2,
  Save,
} from "lucide-react";

import {
  createVehicle,
  getVehicles,
  type Vehicle,
} from "../services/vehicles";

type VehicleForm = {
  registrationNumber: string;
  make: string;
  model: string;
  year: string;
};

const emptyForm: VehicleForm = {
  registrationNumber: "",
  make: "",
  model: "",
  year: "",
};

export default function Vehicles() {
  // ========================================
  // VEHICLE LIST STATE
  // ========================================

  const [vehicles, setVehicles] = useState<Vehicle[]>([]);
  const [search, setSearch] = useState("");

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [reloadKey, setReloadKey] = useState(0);

  // ========================================
  // ADD VEHICLE FORM STATE
  // ========================================

  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState<VehicleForm>(emptyForm);

  const [saving, setSaving] = useState(false);

  const [formError, setFormError] =
    useState<string | null>(null);

  const [successMessage, setSuccessMessage] =
    useState<string | null>(null);

  // ========================================
  // 1. LOAD VEHICLES FROM POSTGRESQL
  // ========================================

  useEffect(() => {
    let active = true;

    async function loadVehicles() {
      setLoading(true);
      setError(null);

      try {
        const data = await getVehicles();

        if (active) {
          setVehicles(data);
        }
      } catch (err) {
        if (active) {
          setError(
            err instanceof Error
              ? err.message
              : "Unable to load vehicles."
          );
        }
      } finally {
        if (active) {
          setLoading(false);
        }
      }
    }

    void loadVehicles();

    return () => {
      active = false;
    };
  }, [reloadKey]);

  // ========================================
  // 2. SEARCH REGISTERED VEHICLES
  // ========================================

  const filteredVehicles = useMemo(() => {
    const query = search.trim().toLowerCase();

    return vehicles.filter((vehicle) => {
      const searchableText = [
        vehicle.registrationNumber,
        vehicle.make,
        vehicle.model,
        vehicle.year.toString(),
      ]
        .join(" ")
        .toLowerCase();

      return searchableText.includes(query);
    });
  }, [vehicles, search]);

  // ========================================
  // 3. UPDATE FORM FIELDS
  // ========================================

  function updateForm(
    field: keyof VehicleForm,
    value: string
  ) {
    setForm((previous) => ({
      ...previous,
      [field]: value,
    }));

    setFormError(null);
  }

  // ========================================
  // 4. REGISTER A NEW VEHICLE
  // ========================================

  async function handleCreateVehicle(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving) return;

    setFormError(null);
    setSuccessMessage(null);

    const registrationNumber =
      form.registrationNumber.trim();

    const make = form.make.trim();
    const model = form.model.trim();

    const year = Number(form.year);

    // Frontend validation.
    if (!registrationNumber || !make || !model) {
      setFormError("Please complete all vehicle fields.");
      return;
    }

    if (
      registrationNumber.length > 30 ||
      make.length > 100 ||
      model.length > 100
    ) {
      setFormError(
        "One or more fields exceed the allowed length."
      );
      return;
    }

    if (
      !/^\d{4}$/.test(form.year) ||
      !Number.isInteger(year) ||
      year < 1886 ||
      year > 2100
    ) {
      setFormError(
        "Enter a valid vehicle year between 1886 and 2100."
      );
      return;
    }

    setSaving(true);

    try {
      // Send vehicle data to ASP.NET Core.
      const createdVehicle = await createVehicle({
        registrationNumber,
        make,
        model,
        year,
      });

      // Reset the form after successful creation.
      setForm(emptyForm);
      setShowForm(false);
      setSearch("");

      setSuccessMessage(
        `Vehicle ${createdVehicle.registrationNumber} ` +
        "registered successfully."
      );

      // Fetch the updated records from PostgreSQL.
      setReloadKey((previous) => previous + 1);

    } catch (err) {
      setFormError(
        err instanceof Error
          ? err.message
          : "Unable to register vehicle."
      );
    } finally {
      setSaving(false);
    }
  }

  // ========================================
  // 5. UI
  // ========================================

  return (
    <section className="mx-auto max-w-[1400px] text-white">

      {/* PAGE HEADER */}
      <div className="flex flex-wrap items-start justify-between gap-4">

        <div>
          <p className="text-xs font-bold uppercase tracking-[0.22em] text-cyan-400">
            Fleet Operations
          </p>

          <h1 className="mt-3 text-3xl font-bold tracking-tight">
            Vehicle Management
          </h1>

          <p className="mt-2 text-sm text-slate-400">
            Manage vehicles registered in AutoOps Intelligence.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3">

          {/* REFRESH BUTTON */}
          <button
            type="button"
            onClick={() =>
              setReloadKey((previous) => previous + 1)
            }
            disabled={loading}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 bg-[#152C40] px-5 py-3 text-sm font-medium text-cyan-300 transition-colors hover:bg-[#1B3A50] disabled:opacity-50"
          >
            <RefreshCw
              size={17}
              className={loading ? "animate-spin" : ""}
            />

            Refresh
          </button>

          {/* ADD VEHICLE BUTTON */}
          <button
            type="button"
            disabled={saving}
            onClick={() => {
              setShowForm((previous) => !previous);
              setFormError(null);
              setSuccessMessage(null);
            }}
            className="flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#071422] transition-colors hover:bg-cyan-300 disabled:opacity-50"
          >
            {showForm ? (
              <>
                <X size={18} />
                Close Form
              </>
            ) : (
              <>
                <Plus size={18} />
                Add Vehicle
              </>
            )}
          </button>

        </div>
      </div>

      {/* SUCCESS MESSAGE */}
      {successMessage && (
        <div
          role="status"
          className="mt-6 flex items-center gap-3 rounded-xl border border-emerald-400/25 bg-emerald-400/10 px-5 py-4 text-sm text-emerald-300"
        >
          <CheckCircle2 size={20} />
          {successMessage}
        </div>
      )}

      {/* ==================================
          ADD VEHICLE FORM
      ================================== */}

      {showForm && (
        <div className="mt-8 rounded-3xl border border-cyan-400/30 bg-gradient-to-br from-[#172B40] to-[#0D1C2D] p-6 shadow-xl sm:p-8">

          <div className="mb-7 flex items-center gap-3">
            <div className="rounded-xl bg-cyan-400/10 p-3">
              <CarFront
                size={24}
                className="text-cyan-400"
              />
            </div>

            <div>
              <h2 className="text-xl font-bold">
                Register New Vehicle
              </h2>

              <p className="mt-1 text-sm text-slate-400">
                Add a vehicle to the AutoOps registry.
              </p>
            </div>
          </div>

          <form
            onSubmit={(event) =>
              void handleCreateVehicle(event)
            }
            className="space-y-6"
            aria-busy={saving}
          >

            <div className="grid grid-cols-1 gap-5 md:grid-cols-2">

              {/* REGISTRATION NUMBER */}
              <div>
                <label
                  htmlFor="vehicle-registration"
                  className="mb-2 block text-sm font-semibold text-slate-200"
                >
                  Registration Number
                </label>

                <input
                  id="vehicle-registration"
                  type="text"
                  required
                  maxLength={30}
                  value={form.registrationNumber}
                  disabled={saving}
                  onChange={(event) =>
                    updateForm(
                      "registrationNumber",
                      event.target.value
                    )
                  }
                  placeholder="e.g. AUTO-002"
                  autoComplete="off"
                  className="h-13 w-full rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 text-sm uppercase text-white outline-none placeholder:normal-case placeholder:text-slate-500 focus:border-cyan-400 disabled:opacity-60"
                />
              </div>

              {/* MAKE */}
              <div>
                <label
                  htmlFor="vehicle-make"
                  className="mb-2 block text-sm font-semibold text-slate-200"
                >
                  Manufacturer / Make
                </label>

                <input
                  id="vehicle-make"
                  type="text"
                  required
                  maxLength={100}
                  value={form.make}
                  disabled={saving}
                  onChange={(event) =>
                    updateForm("make", event.target.value)
                  }
                  placeholder="e.g. Honda"
                  className="h-13 w-full rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 text-sm text-white outline-none placeholder:text-slate-500 focus:border-cyan-400 disabled:opacity-60"
                />
              </div>

              {/* MODEL */}
              <div>
                <label
                  htmlFor="vehicle-model"
                  className="mb-2 block text-sm font-semibold text-slate-200"
                >
                  Vehicle Model
                </label>

                <input
                  id="vehicle-model"
                  type="text"
                  required
                  maxLength={100}
                  value={form.model}
                  disabled={saving}
                  onChange={(event) =>
                    updateForm("model", event.target.value)
                  }
                  placeholder="e.g. Civic"
                  className="h-13 w-full rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 text-sm text-white outline-none placeholder:text-slate-500 focus:border-cyan-400 disabled:opacity-60"
                />
              </div>

              {/* YEAR */}
              <div>
                <label
                  htmlFor="vehicle-year"
                  className="mb-2 block text-sm font-semibold text-slate-200"
                >
                  Manufacturing Year
                </label>

                <input
                  id="vehicle-year"
                  type="number"
                  required
                  min={1886}
                  max={2100}
                  step={1}
                  value={form.year}
                  disabled={saving}
                  onChange={(event) =>
                    updateForm("year", event.target.value)
                  }
                  placeholder="e.g. 2023"
                  className="h-13 w-full rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 text-sm text-white outline-none placeholder:text-slate-500 focus:border-cyan-400 disabled:opacity-60"
                />
              </div>

            </div>

            {/* FORM ERROR */}
            {formError && (
              <div
                role="alert"
                className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 px-4 py-3 text-sm text-rose-200"
              >
                <AlertCircle
                  size={19}
                  className="shrink-0"
                />
                {formError}
              </div>
            )}

            {/* SUBMIT */}
            <div className="flex flex-wrap items-center justify-end gap-3 border-t border-white/10 pt-6">

              <button
                type="button"
                disabled={saving}
                onClick={() => {
                  setShowForm(false);
                  setFormError(null);
                }}
                className="rounded-xl border border-slate-600 px-5 py-3 text-sm font-semibold text-slate-300 transition-colors hover:bg-white/5 disabled:opacity-50"
              >
                Cancel
              </button>

              <button
                type="submit"
                disabled={saving}
                className="flex items-center gap-2 rounded-xl bg-cyan-400 px-6 py-3 text-sm font-bold text-[#071422] transition-colors hover:bg-cyan-300 disabled:opacity-60"
              >
                {saving ? (
                  <>
                    <RefreshCw
                      size={18}
                      className="animate-spin"
                    />
                    Saving...
                  </>
                ) : (
                  <>
                    <Save size={18} />
                    Register Vehicle
                  </>
                )}
              </button>

            </div>

          </form>
        </div>
      )}

      {/* ==================================
          DATABASE SUMMARY
      ================================== */}

      <div className="mt-8 rounded-3xl border border-cyan-400/15 bg-gradient-to-br from-[#172B40] to-[#0D1C2D] p-6">
        <div className="flex items-center gap-4">

          <div className="rounded-2xl bg-cyan-400/10 p-4">
            <CarFront
              size={29}
              className="text-cyan-400"
            />
          </div>

          <div>
            <p className="text-sm text-slate-400">
              Registered Vehicles
            </p>

            <p className="mt-1 text-3xl font-bold">
              {loading ? "..." : error ? "—" : vehicles.length}
            </p>
          </div>

          <div className="ml-auto hidden items-center gap-2 text-xs text-slate-400 sm:flex">
            <Database
              size={16}
              className="text-cyan-400"
            />
            PostgreSQL
          </div>

        </div>
      </div>

      {/* ==================================
          VEHICLE REGISTRY
      ================================== */}

      <div className="mt-7 overflow-hidden rounded-3xl border border-cyan-400/15 bg-gradient-to-br from-[#14283D] to-[#0D1C2D]">

        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-white/10 px-6 py-6">

          <div>
            <h2 className="text-xl font-semibold">
              Vehicle Registry
            </h2>

            <p className="mt-1 text-sm text-slate-400">
              Records retrieved from your AutoOps database
            </p>
          </div>

          {/* SEARCH */}
          <div className="flex w-full items-center gap-3 rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 py-3 sm:w-80">
            <Search
              size={19}
              className="shrink-0 text-slate-400"
            />

            <input
              type="search"
              value={search}
              onChange={(event) =>
                setSearch(event.target.value)
              }
              placeholder="Search vehicles..."
              aria-label="Search vehicles"
              className="min-w-0 w-full bg-transparent text-sm text-white outline-none placeholder:text-slate-500"
            />
          </div>

        </div>

        {/* LOADING ERROR */}
        {error && (
          <div
            role="alert"
            className="m-6 flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
          >
            <AlertCircle
              size={19}
              className="shrink-0"
            />
            {error}
          </div>
        )}

        {/* LOADING STATE */}
        {loading ? (
          <div
            role="status"
            className="flex items-center justify-center gap-3 py-20 text-slate-400"
          >
            <RefreshCw
              size={20}
              className="animate-spin text-cyan-400"
            />
            Loading vehicle records...
          </div>

        ) : !error && filteredVehicles.length === 0 ? (

          /* EMPTY STATE */
          <div className="py-20 text-center">
            <CarFront
              size={42}
              className="mx-auto text-slate-500"
            />

            <h3 className="mt-4 font-semibold">
              {vehicles.length === 0
                ? "No vehicles registered"
                : "No matching vehicles"}
            </h3>

            <p className="mt-2 text-sm text-slate-400">
              {vehicles.length === 0
                ? "Registered vehicles will appear here."
                : "Try another registration number or model."}
            </p>
          </div>

        ) : !error ? (

          /* REAL VEHICLE TABLE */
          <div className="overflow-x-auto">
            <table className="w-full min-w-[680px] text-left">

              <thead className="bg-[#0A1B2D]/70">
                <tr className="text-xs uppercase tracking-wider text-slate-400">
                  <th className="px-6 py-4 font-semibold">
                    Registration
                  </th>
                  <th className="px-6 py-4 font-semibold">
                    Vehicle
                  </th>
                  <th className="px-6 py-4 font-semibold">
                    Year
                  </th>
                  <th className="px-6 py-4 font-semibold">
                    Added
                  </th>
                </tr>
              </thead>

              <tbody>
                {filteredVehicles.map((vehicle) => (
                  <tr
                    key={vehicle.id}
                    className="border-t border-white/10 transition-colors hover:bg-cyan-400/5"
                  >

                    <td className="px-6 py-5">
                      <span className="rounded-lg border border-cyan-400/20 bg-cyan-400/10 px-3 py-2 text-sm font-semibold text-cyan-300">
                        {vehicle.registrationNumber}
                      </span>
                    </td>

                    <td className="px-6 py-5">
                      <div className="flex items-center gap-3">
                        <div className="rounded-xl bg-[#1A3B50] p-3">
                          <CarFront
                            size={20}
                            className="text-cyan-400"
                          />
                        </div>

                        <div>
                          <p className="font-semibold text-white">
                            {vehicle.make} {vehicle.model}
                          </p>

                          <p className="mt-1 text-xs text-slate-400">
                            Registered vehicle
                          </p>
                        </div>
                      </div>
                    </td>

                    <td className="px-6 py-5 text-sm text-slate-300">
                      {vehicle.year}
                    </td>

                    <td className="px-6 py-5 text-sm text-slate-400">
                      {new Date(
                        vehicle.createdAtUtc
                      ).toLocaleDateString()}
                    </td>

                  </tr>
                ))}
              </tbody>

            </table>

            <div className="border-t border-white/10 px-6 py-4 text-xs text-slate-400">
              Showing {filteredVehicles.length} of{" "}
              {vehicles.length} vehicles
            </div>
          </div>

        ) : null}

      </div>
    </section>
  );
}
