
import { useEffect, useMemo, useState, type FormEvent } from "react";

import {
  AlertCircle,
  CarFront,
  CheckCircle2,
  ClipboardList,
  Clock3,
  FileText,
  Images,
  Plus,
  RefreshCw,
  Search,
  Send,
  ShieldAlert,
  X,
} from "lucide-react";

import { getVehicles, type Vehicle } from "../services/vehicles";

import {
  createInspection,
  getInspections,
  type InspectionReport,
} from "../services/inspections";

import InspectionPhotos from "../components/inspections/InspectionPhotos";
import DamageVisionPanel from "../components/DamageVisionPanel";

// ============================================
// REUSABLE STYLES
// ============================================

const card =
  "rounded-3xl border border-cyan-400/15 bg-gradient-to-br from-[#172B40] to-[#0D1C2D]";

const field =
  "w-full rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400 disabled:opacity-50";

function statusClass(status: string): string {
  switch (status) {
    case "Submitted":
      return "border-cyan-400/25 bg-cyan-400/10 text-cyan-300";
    case "UnderReview":
      return "border-amber-400/25 bg-amber-400/10 text-amber-300";
    case "Approved":
      return "border-emerald-400/25 bg-emerald-400/10 text-emerald-300";
    case "Rejected":
      return "border-rose-400/25 bg-rose-400/10 text-rose-300";
    default:
      return "border-slate-500/25 bg-slate-500/10 text-slate-300";
  }
}

// ============================================
// DAMAGE REPORTS PAGE
// ============================================

export default function DamageReports() {
  const [vehicles, setVehicles] = useState<Vehicle[]>([]);
  const [reports, setReports] = useState<InspectionReport[]>([]);

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const [search, setSearch] = useState("");
  const [showForm, setShowForm] = useState(false);
  const [saving, setSaving] = useState(false);

  const [vehicleId, setVehicleId] = useState("");
  const [damageArea, setDamageArea] = useState("");
  const [description, setDescription] = useState("");

  const [formError, setFormError] = useState<string | null>(null);

  const [successMessage, setSuccessMessage] =
    useState<string | null>(null);

  const [selectedPhotoReportId, setSelectedPhotoReportId] =
    useState("");

  // ============================================
  // LOAD VEHICLES AND INSPECTIONS
  // ============================================

  useEffect(() => {
    let active = true;

    async function load() {
      setLoading(true);
      setError(null);

      try {
        const [vehicleData, inspectionData] = await Promise.all([
          getVehicles(),
          getInspections(),
        ]);

        if (active) {
          setVehicles(vehicleData);
          setReports(inspectionData);
        }
      } catch (cause) {
        if (active) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Unable to load inspections."
          );
        }
      } finally {
        if (active) setLoading(false);
      }
    }

    void load();

    return () => {
      active = false;
    };
  }, [reloadKey]);

  // ============================================
  // SEARCH AND SUMMARY COUNTS
  // ============================================

  const filteredReports = useMemo(() => {
    const query = search.trim().toLowerCase();

    return reports.filter((report) =>
      [
        report.registrationNumber,
        report.vehicleMake,
        report.vehicleModel,
        report.damageArea,
        report.description,
        report.status,
        report.createdByDisplayName,
      ]
        .join(" ")
        .toLowerCase()
        .includes(query)
    );
  }, [reports, search]);

  const selectedPhotoReport = reports.find(
    (report) => report.id === selectedPhotoReportId
  );

  const submittedCount = reports.filter(
    (report) => report.status === "Submitted"
  ).length;

  const reviewCount = reports.filter(
    (report) => report.status === "UnderReview"
  ).length;

  // ============================================
  // CREATE INSPECTION
  // ============================================

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (saving) return;

    setFormError(null);
    setSuccessMessage(null);

    const area = damageArea.trim();
    const details = description.trim();

    if (!vehicleId) {
      setFormError("Select a registered vehicle.");
      return;
    }

    if (area.length < 3 || area.length > 100) {
      setFormError("Damage area must be 3 to 100 characters.");
      return;
    }

    if (details.length < 10 || details.length > 2000) {
      setFormError("Description must be 10 to 2000 characters.");
      return;
    }

    setSaving(true);

    try {
      const created = await createInspection({
        vehicleId,
        damageArea: area,
        description: details,
      });

      setVehicleId("");
      setDamageArea("");
      setDescription("");
      setShowForm(false);
      setSearch("");

      setSelectedPhotoReportId(created.id);

      setSuccessMessage(
        `Inspection for ${created.registrationNumber} submitted successfully.`
      );

      setReloadKey((value) => value + 1);
    } catch (cause) {
      setFormError(
        cause instanceof Error
          ? cause.message
          : "Unable to submit inspection."
      );
    } finally {
      setSaving(false);
    }
  }

  // ============================================
  // PAGE UI
  // ============================================

  return (
    <section className="mx-auto max-w-[1400px] space-y-8 text-white">

      {/* PAGE HEADER */}

      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="text-xs font-bold uppercase tracking-[0.22em] text-cyan-400">
            Inspection Operations
          </p>

          <h1 className="mt-3 text-3xl font-bold tracking-tight">
            Damage Reports
          </h1>

          <p className="mt-2 text-sm text-slate-400">
            Register vehicle damage, monitor inspections,
            manage photographs, and review AI findings.
          </p>
        </div>

        <div className="flex flex-wrap gap-3">
          <button
            type="button"
            disabled={loading}
            onClick={() => setReloadKey((value) => value + 1)}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 bg-[#152C40] px-5 py-3 text-sm text-cyan-300 hover:bg-[#1B3A50] disabled:opacity-50"
          >
            <RefreshCw
              size={17}
              className={loading ? "animate-spin" : ""}
            />
            Refresh
          </button>

          <button
            type="button"
            disabled={saving}
            onClick={() => {
              setShowForm((current) => !current);
              setFormError(null);
            }}
            className="flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#071422] hover:bg-cyan-300 disabled:opacity-50"
          >
            {showForm ? (
              <>
                <X size={18} />
                Close Form
              </>
            ) : (
              <>
                <Plus size={18} />
                New Inspection
              </>
            )}
          </button>
        </div>
      </header>

      {/* SUCCESS MESSAGE */}

      {successMessage && (
        <p
          role="status"
          className="flex items-center gap-3 rounded-xl border border-emerald-400/25 bg-emerald-400/10 p-4 text-sm text-emerald-300"
        >
          <CheckCircle2 size={19} />
          {successMessage}
        </p>
      )}

      {/* SUMMARY CARDS */}

      <div className="grid gap-5 md:grid-cols-3">
        {[
          {
            label: "Recent Inspections",
            value: reports.length,
            icon: ClipboardList,
          },
          {
            label: "Submitted",
            value: submittedCount,
            icon: Clock3,
          },
          {
            label: "Under Review",
            value: reviewCount,
            icon: ShieldAlert,
          },
        ].map(({ label, value, icon: Icon }) => (
          <div key={label} className={`${card} p-6`}>
            <Icon size={26} className="mb-4 text-cyan-400" />

            <p className="text-sm text-slate-400">{label}</p>

            <p className="mt-2 text-3xl font-bold">
              {loading || error ? "—" : value}
            </p>
          </div>
        ))}
      </div>

      {/* NEW INSPECTION FORM */}

      {showForm && (
        <div className={`${card} p-6 sm:p-8`}>
          <div className="mb-6 flex items-center gap-3">
            <FileText className="text-cyan-400" size={26} />

            <div>
              <h2 className="text-xl font-bold">
                Create Damage Inspection
              </h2>

              <p className="mt-1 text-sm text-slate-400">
                New reports start as Submitted and require human review.
              </p>
            </div>
          </div>

          <form
            onSubmit={(event) => void handleSubmit(event)}
            className="space-y-5"
            aria-busy={saving}
          >
            <div>
              <label
                htmlFor="report-vehicle"
                className="mb-2 block text-sm font-semibold"
              >
                Vehicle
              </label>

              <select
                id="report-vehicle"
                className={field}
                required
                disabled={saving || loading}
                value={vehicleId}
                onChange={(event) => setVehicleId(event.target.value)}
              >
                <option value="">Choose a registered vehicle</option>

                {vehicles.map((vehicle) => (
                  <option key={vehicle.id} value={vehicle.id}>
                    {vehicle.registrationNumber} — {vehicle.make}{" "}
                    {vehicle.model} ({vehicle.year})
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label
                htmlFor="report-area"
                className="mb-2 block text-sm font-semibold"
              >
                Damage area
              </label>

              <input
                id="report-area"
                className={field}
                required
                maxLength={100}
                placeholder="e.g. Front bumper"
                disabled={saving}
                value={damageArea}
                onChange={(event) => setDamageArea(event.target.value)}
              />
            </div>

            <div>
              <label
                htmlFor="report-description"
                className="mb-2 block text-sm font-semibold"
              >
                Description
              </label>

              <textarea
                id="report-description"
                className={`${field} min-h-32 resize-y`}
                required
                maxLength={2000}
                disabled={saving}
                rows={5}
                placeholder="Describe the damage and circumstances…"
                value={description}
                onChange={(event) => setDescription(event.target.value)}
              />

              <p className="mt-1 text-right text-xs text-slate-500">
                {description.length}/2000
              </p>
            </div>

            {formError && (
              <p
                role="alert"
                className="flex items-center gap-2 rounded-xl border border-rose-400/25 bg-rose-400/10 p-4 text-sm text-rose-200"
              >
                <AlertCircle size={18} />
                {formError}
              </p>
            )}

            <div className="flex flex-wrap justify-end gap-3 border-t border-white/10 pt-5">
              <button
                type="button"
                disabled={saving}
                onClick={() => {
                  setShowForm(false);
                  setFormError(null);
                }}
                className="rounded-xl border border-slate-600 px-5 py-3 text-sm hover:bg-white/5"
              >
                Cancel
              </button>

              <button
                type="submit"
                disabled={saving || loading || vehicles.length === 0}
                className="flex items-center gap-2 rounded-xl bg-cyan-400 px-6 py-3 text-sm font-bold text-[#071422] hover:bg-cyan-300 disabled:opacity-50"
              >
                {saving ? (
                  <>
                    <RefreshCw size={18} className="animate-spin" />
                    Submitting…
                  </>
                ) : (
                  <>
                    <Send size={18} />
                    Submit Inspection
                  </>
                )}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* INSPECTION REGISTRY */}

      <div className={`${card} overflow-hidden`}>
        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-white/10 p-6">
          <div>
            <h2 className="text-xl font-semibold">
              Inspection Registry
            </h2>

            <p className="mt-1 text-sm text-slate-400">
              Saved reports from PostgreSQL
            </p>
          </div>

          <label className="flex w-full items-center gap-3 rounded-xl border border-slate-600 bg-[#0B1A2A] px-4 py-3 sm:w-80">
            <Search size={18} className="text-slate-400" />

            <input
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="Search inspections…"
              aria-label="Search inspection reports"
              className="min-w-0 flex-1 bg-transparent text-sm outline-none placeholder:text-slate-500"
            />
          </label>
        </div>

        {error && (
          <p
            role="alert"
            className="m-6 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
          >
            {error}
          </p>
        )}

        {loading ? (
          <p className="flex items-center justify-center gap-3 py-16 text-slate-400">
            <RefreshCw size={18} className="animate-spin" />
            Loading inspections…
          </p>
        ) : !error && filteredReports.length === 0 ? (
          <p className="py-16 text-center text-slate-400">
            {reports.length
              ? "No matching inspections."
              : "No inspections submitted yet."}
          </p>
        ) : !error ? (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[900px] text-left">
              <thead className="bg-[#0A1B2D]/70 text-xs uppercase tracking-wider text-slate-400">
                <tr>
                  <th className="px-6 py-4">Vehicle</th>
                  <th className="px-6 py-4">Damage</th>
                  <th className="px-6 py-4">Status</th>
                  <th className="px-6 py-4">Submitted by</th>
                  <th className="px-6 py-4">Date</th>
                </tr>
              </thead>

              <tbody>
                {filteredReports.map((report) => (
                  <tr
                    key={report.id}
                    className="border-t border-white/10 hover:bg-cyan-400/5"
                  >
                    <td className="px-6 py-5">
                      <div className="flex items-center gap-3">
                        <CarFront
                          size={20}
                          className="text-cyan-400"
                        />

                        <div>
                          <p className="font-semibold">
                            {report.registrationNumber}
                          </p>

                          <p className="text-xs text-slate-400">
                            {report.vehicleMake} {report.vehicleModel}
                          </p>
                        </div>
                      </div>
                    </td>

                    <td className="max-w-[300px] px-6 py-5">
                      <p className="font-semibold">
                        {report.damageArea}
                      </p>

                      <p
                        className="max-w-[260px] truncate text-xs text-slate-400"
                        title={report.description}
                      >
                        {report.description}
                      </p>
                    </td>

                    <td className="px-6 py-5">
                      <span
                        className={`rounded-lg border px-3 py-2 text-xs font-semibold ${statusClass(report.status)}`}
                      >
                        {report.status === "UnderReview"
                          ? "Under Review"
                          : report.status}
                      </span>
                    </td>

                    <td className="px-6 py-5 text-sm text-slate-300">
                      {report.createdByDisplayName}
                    </td>

                    <td className="px-6 py-5 text-sm text-slate-400">
                      {new Date(
                        report.createdAtUtc
                      ).toLocaleDateString()}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>

            <p className="border-t border-white/10 px-6 py-4 text-xs text-slate-400">
              Showing {filteredReports.length} of {reports.length} recent inspections
            </p>
          </div>
        ) : null}
      </div>

      {/* PHOTO MANAGEMENT */}

      <section className={`${card} p-6 sm:p-8`}>
        <div className="mb-6">
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
            <Images size={24} />
            Inspection Evidence
          </p>

          <h2 className="mt-3 text-2xl font-bold">
            Damage Photographs
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Select an inspection to upload and view its photographs.
          </p>
        </div>

        <label
          htmlFor="photo-inspection"
          className="mb-2 block text-sm font-semibold"
        >
          Select inspection report
        </label>

        <select
          id="photo-inspection"
          className={`${field} mb-6`}
          disabled={loading || Boolean(error)}
          value={selectedPhotoReportId}
          onChange={(event) =>
            setSelectedPhotoReportId(event.target.value)
          }
        >
          <option value="">Choose an inspection report</option>

          {reports.map((report) => (
            <option key={report.id} value={report.id}>
              {report.registrationNumber} — {report.vehicleMake}{" "}
              {report.vehicleModel} — {report.damageArea}
            </option>
          ))}
        </select>

        {selectedPhotoReport ? (
          <InspectionPhotos
            key={selectedPhotoReport.id}
            inspectionId={selectedPhotoReport.id}
            registrationNumber={
              selectedPhotoReport.registrationNumber
            }
          />
        ) : (
          <p className="rounded-2xl border border-dashed border-slate-600/50 bg-[#0B1A2A]/60 px-6 py-14 text-center text-sm text-slate-400">
            Choose an inspection above to manage its photographs.
          </p>
        )}
      </section>

      {/* REAL AI DAMAGE VISION PANEL */}

      <DamageVisionPanel key={reloadKey} />

      <p className="text-xs text-slate-500">
        AI findings are advisory and require human verification
        before any repair decision.
      </p>
    </section>
  );
}