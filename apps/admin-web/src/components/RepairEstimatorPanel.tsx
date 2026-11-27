
import { useEffect, useState } from "react";

import {
  AlertCircle,
  BrainCircuit,
  CheckCircle2,
  Clock3,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
} from "lucide-react";

// ============================================
// DATA TYPES
// ============================================

type Inspection = {
  id: string;
  registrationNumber?: string;
  vehicleMake?: string;
  vehicleModel?: string;
  damageArea?: string;
  status?: string;
};

type EligibilityResult = {
  inspectionId: string;
  inspectionStatus: string;
  canCreateEstimate: boolean;
  eligibilityStatus: string;
  blockingReasons: string[];
};

type SuggestedItem = {
  catalogItemId: string;
  code: string;
  name: string;
  kind: string;
  unitOfMeasure: string;
};

type Recommendation = {
  summary?: string;
  requiresExpertReview?: boolean;
  suggestedCatalogCodes?: string[];
  cautions?: string[];
};

type SavedResult = {
  recommendation?: Recommendation;
  suggestedItems?: SuggestedItem[];
};

type AgentRun = {
  id: string;
  agentType: string;
  status: string;
  modelName: string | null;
  resultJson: string | null;
  errorSummary: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
};

// ============================================
// API RESPONSE HANDLER
// ============================================

async function apiJson<T>(
  url: string,
  options: RequestInit = {}
): Promise<T> {
  const response = await fetch(url, {
    credentials: "include",
    ...options,
  });

  const body = await response.text();

  let data: unknown = null;

  if (body) {
    try {
      data = JSON.parse(body);
    } catch {
      if (response.ok) {
        throw new Error("The API returned invalid JSON.");
      }
    }
  }

  if (!response.ok) {
    const message =
      data &&
      typeof data === "object" &&
      "message" in data &&
      typeof data.message === "string"
        ? data.message
        : `Request failed: HTTP ${response.status}`;

    throw new Error(message);
  }

  if (data === null) {
    throw new Error("The API returned an empty response.");
  }

  return data as T;
}

// ============================================
// PARSE SAVED AI RESULTS
// ============================================

function parseSavedResult(
  json: string | null
): SavedResult | null {
  if (!json) return null;

  try {
    const value: unknown = JSON.parse(json);

    if (
      value === null ||
      typeof value !== "object" ||
      Array.isArray(value)
    ) {
      return null;
    }

    return value as SavedResult;
  } catch {
    return null;
  }
}

// ============================================
// REPAIR ESTIMATOR PANEL
// ============================================

export default function RepairEstimatorPanel() {
  const [inspections, setInspections] =
    useState<Inspection[]>([]);

  const [selectedId, setSelectedId] =
    useState("");

  const [eligibility, setEligibility] =
    useState<EligibilityResult | null>(null);

  const [runs, setRuns] =
    useState<AgentRun[]>([]);

  const [loadingInspections, setLoadingInspections] =
    useState(true);

  const [loadingDetails, setLoadingDetails] =
    useState(false);

  const [running, setRunning] =
    useState(false);

  const [refreshKey, setRefreshKey] =
    useState(0);

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  // ========================================
  // 1. LOAD REAL INSPECTIONS
  // ========================================

  useEffect(() => {
    const controller = new AbortController();

    async function loadInspections() {
      setLoadingInspections(true);

      try {
        const result = await apiJson<Inspection[]>(
          "/api/inspections",
          {
            signal: controller.signal,
          }
        );

        if (!Array.isArray(result)) {
          throw new Error(
            "Invalid inspections response."
          );
        }

        if (!controller.signal.aborted) {
          setInspections(result);

          setSelectedId((previous) => {
            const stillExists = result.some(
              (item) => item.id === previous
            );

            return stillExists
              ? previous
              : result[0]?.id ?? "";
          });
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Could not load inspections."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingInspections(false);
        }
      }
    }

    void loadInspections();

    return () => controller.abort();
  }, []);

  // ========================================
  // 2. LOAD ELIGIBILITY AND AI HISTORY
  // ========================================

  useEffect(() => {
    if (!selectedId) {
      setEligibility(null);
      setRuns([]);
      return;
    }

    const controller = new AbortController();

    async function loadDetails() {
      setLoadingDetails(true);
      setError(null);

      setEligibility(null);
      setRuns([]);

      const base =
        `/api/inspections/${selectedId}`;

      try {
        const [eligibilityResult, history] =
          await Promise.all([
            apiJson<EligibilityResult>(
              `${base}/estimates/eligibility`,
              { signal: controller.signal }
            ),

            apiJson<AgentRun[]>(
              `${base}/ai/estimator/runs`,
              { signal: controller.signal }
            ),
          ]);

        if (!Array.isArray(history)) {
          throw new Error(
            "Invalid Agent 3 history response."
          );
        }

        if (!controller.signal.aborted) {
          setEligibility(eligibilityResult);
          setRuns(history);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Could not load Agent 3 details."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingDetails(false);
        }
      }
    }

    void loadDetails();

    return () => controller.abort();
  }, [selectedId, refreshKey]);

  // ========================================
  // 3. RUN AGENT 3
  // ========================================

  async function runEstimator() {
    if (
      !selectedId ||
      !eligibility?.canCreateEstimate ||
      running
    ) {
      return;
    }

    const confirmed = window.confirm(
      "Run Agent 3 on this inspection?\n\n" +
      "This will call Gemini and may consume API quota. " +
      "It will not create or approve a formal quotation."
    );

    if (!confirmed) return;

    setRunning(true);
    setError(null);
    setNotice(null);

    try {
      // Obtain the required CSRF token.

      const csrf = await apiJson<{
        requestToken: string;
      }>("/api/auth/csrf", {
        cache: "no-store",
      });

      if (!csrf.requestToken) {
        throw new Error(
          "CSRF token unavailable."
        );
      }

      // Request a real Agent 3 execution.

      const result = await apiJson<{
        runId: string;
        status: string;
        message: string;
      }>(
        `/api/inspections/${selectedId}/ai/estimator/run`,
        {
          method: "POST",
          headers: {
            "X-CSRF-TOKEN": csrf.requestToken,
          },
        }
      );

      setNotice(
        result.message ||
          "Agent 3 analysis completed."
      );

      // Reload history from PostgreSQL.

      setRefreshKey((value) => value + 1);
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : "Agent 3 analysis failed."
      );

      // Reload eligibility in case the
      // inspection changed during execution.

      setRefreshKey((value) => value + 1);
    } finally {
      setRunning(false);
    }
  }

  // ========================================
  // 4. SELECTED INSPECTION
  // ========================================

  const selectedInspection = inspections.find(
    (item) => item.id === selectedId
  );

  const canRun =
    eligibility?.canCreateEstimate === true;

  // ========================================
  // 5. UI
  // ========================================

  return (
    <section className="space-y-6 rounded-2xl border border-cyan-400/20 bg-[#10253A] p-5 text-white sm:p-6">

      {/* HEADER */}

      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
            <BrainCircuit size={18} />
            AutoOps Intelligence / Agent 03
          </p>

          <h2 className="mt-3 text-2xl font-bold">
            AI Repair Estimator
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Evidence-based repair recommendations
            from Gemini, with human approval safeguards.
          </p>
        </div>

        <button
          type="button"
          onClick={() =>
            setRefreshKey((value) => value + 1)
          }
          disabled={loadingDetails || running}
          className="flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-2.5 text-sm text-cyan-200 disabled:opacity-50"
        >
          <RefreshCw size={17} />
          Refresh AI Status
        </button>
      </div>

      {/* INSPECTION SELECTOR */}

      <div>
        <label
          htmlFor="estimator-inspection"
          className="mb-2 block text-sm font-semibold"
        >
          Select Vehicle Inspection
        </label>

        <select
          id="estimator-inspection"
          value={selectedId}
          onChange={(event) => {
            setSelectedId(event.target.value);
            setNotice(null);
          }}
          disabled={loadingInspections || running}
          className="w-full rounded-xl border border-cyan-400/35 bg-[#091A2B] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400"
        >
          {inspections.length === 0 && (
            <option value="">
              No inspections available
            </option>
          )}

          {inspections.map((item) => (
            <option key={item.id} value={item.id}>
              {item.registrationNumber ?? "Vehicle"}
              {" — "}
              {item.vehicleMake ?? "Unknown make"}
              {" "}
              {item.vehicleModel ?? ""}
              {" — "}
              {item.damageArea ?? "Inspection"}
            </option>
          ))}
        </select>
      </div>

      {/* ERRORS AND SUCCESS */}

      {error && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
        >
          <AlertCircle
            size={18}
            className="shrink-0"
          />
          {error}
        </div>
      )}

      {notice && (
        <div
          role="status"
          className="flex items-start gap-3 rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-4 text-sm text-emerald-200"
        >
          <CheckCircle2
            size={18}
            className="shrink-0"
          />
          {notice}
        </div>
      )}

      {/* ELIGIBILITY */}

      <div className="rounded-xl border border-white/10 bg-[#091A2B] p-5">

        <div className="flex flex-wrap items-center justify-between gap-3">
          <h3 className="flex items-center gap-2 text-lg font-bold">
            <ShieldCheck
              size={20}
              className="text-cyan-400"
            />
            Inspection Eligibility
          </h3>

          {!eligibility || loadingDetails ? (
            <span className="text-xs text-slate-400">
              Checking...
            </span>
          ) : canRun ? (
            <span className="rounded-full border border-emerald-400/30 bg-emerald-400/10 px-3 py-1 text-xs font-semibold text-emerald-300">
              Eligible
            </span>
          ) : (
            <span className="rounded-full border border-amber-400/30 bg-amber-400/10 px-3 py-1 text-xs font-semibold text-amber-300">
              Blocked
            </span>
          )}
        </div>

        {selectedInspection && (
          <p className="mt-3 text-sm text-slate-400">
            Inspection:{" "}
            <span className="font-medium text-slate-200">
              {selectedInspection.registrationNumber}
            </span>
            {" · "}
            {eligibility?.inspectionStatus ??
              selectedInspection.status ??
              "Checking"}
          </p>
        )}

        {eligibility &&
          eligibility.blockingReasons.length > 0 && (
            <div className="mt-4 rounded-xl border border-amber-400/20 bg-amber-400/5 p-4">
              <p className="flex items-center gap-2 font-semibold text-amber-200">
                <ShieldAlert size={18} />
                Estimation blocked —{" "}
                {eligibility.blockingReasons.length} reason(s)
              </p>

              <ul className="mt-3 list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                {eligibility.blockingReasons.map(
                  (reason, index) => (
                    <li key={`${index}-${reason}`}>
                      {reason}
                    </li>
                  )
                )}
              </ul>
            </div>
          )}

        {canRun && (
          <p className="mt-4 text-sm text-emerald-200">
            The inspection passed the shared
            estimation eligibility policy.
            Genuine verified catalog items are
            additionally required by the backend.
          </p>
        )}
      </div>

      {/* RUN AGENT 3 */}

      <div className="flex flex-wrap items-center gap-4">
        <button
          type="button"
          onClick={() => void runEstimator()}
          disabled={
            !canRun ||
            running ||
            loadingDetails ||
            loadingInspections
          }
          className="flex items-center gap-2 rounded-xl bg-cyan-400 px-6 py-3 text-sm font-bold text-[#061B2C] hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-40"
        >
          {running ? (
            <RefreshCw
              size={18}
              className="animate-spin"
            />
          ) : (
            <Sparkles size={18} />
          )}

          {running
            ? "Analyzing Inspection..."
            : "Run AI Repair Recommendations"}
        </button>

        <p className="text-xs text-slate-400">
          Human confirmation is required.
          AI recommendations are not formal quotations.
        </p>
      </div>

      {/* SAVED AGENT 3 HISTORY */}

      <div className="border-t border-white/10 pt-6">
        <h3 className="flex items-center gap-2 text-lg font-bold">
          <Clock3
            size={20}
            className="text-cyan-400"
          />
          Agent 3 Execution History
        </h3>

        <p className="mt-2 text-xs text-slate-400">
          Saved real inspection-based AI runs
          from PostgreSQL.
        </p>

        {loadingDetails ? (
          <p className="mt-5 text-sm text-slate-400">
            Loading Agent 3 history...
          </p>
        ) : runs.length === 0 ? (
          <div className="mt-5 rounded-xl border border-dashed border-white/15 p-6 text-center text-sm text-slate-400">
            No Agent 3 executions have been saved
            for this inspection.
          </div>
        ) : (
          <div className="mt-5 space-y-4">
            {runs.map((run) => {
              const result = parseSavedResult(
                run.resultJson
              );

              const recommendation =
                result?.recommendation;

              const suggestedItems =
                result?.suggestedItems ?? [];

              return (
                <article
                  key={run.id}
                  className="rounded-xl border border-white/10 bg-[#091A2B] p-5"
                >
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div>
                      <p className="font-semibold text-white">
                        Agent 3 — {run.modelName ?? "Gemini"}
                      </p>

                      <p className="mt-1 text-xs text-slate-400">
                        {new Date(
                          run.createdAtUtc
                        ).toLocaleString()}
                      </p>
                    </div>

                    <span className="rounded-full border border-cyan-400/25 bg-cyan-400/10 px-3 py-1 text-xs font-semibold text-cyan-200">
                      {run.status}
                    </span>
                  </div>

                  {typeof recommendation?.summary ===
                    "string" && (
                    <p className="mt-4 text-sm leading-7 text-slate-200">
                      {recommendation.summary}
                    </p>
                  )}

                  {Array.isArray(suggestedItems) &&
                    suggestedItems.length > 0 && (
                      <div className="mt-5">
                        <h4 className="mb-2 text-sm font-semibold">
                          Suggested Catalog Items
                        </h4>

                        <div className="space-y-2">
                          {suggestedItems.map(
                            (item) => (
                              <div
                                key={item.catalogItemId}
                                className="rounded-lg border border-cyan-400/10 bg-[#10253A] px-4 py-3 text-sm"
                              >
                                <span className="font-semibold text-cyan-300">
                                  {item.code}
                                </span>
                                {" — "}
                                {item.name}
                              </div>
                            )
                          )}
                        </div>
                      </div>
                    )}

                  {Array.isArray(
                    recommendation?.cautions
                  ) &&
                    recommendation.cautions.length >
                      0 && (
                      <div className="mt-5">
                        <h4 className="mb-2 text-sm font-semibold text-amber-200">
                          AI Cautions
                        </h4>

                        <ul className="list-disc space-y-2 pl-5 text-sm text-slate-300">
                          {recommendation.cautions.map(
                            (caution, index) => (
                              <li key={index}>
                                {caution}
                              </li>
                            )
                          )}
                        </ul>
                      </div>
                    )}

                  {run.errorSummary && (
                    <p className="mt-4 text-sm text-rose-300">
                      {run.errorSummary}
                    </p>
                  )}

                  <p className="mt-4 break-all border-t border-white/10 pt-3 text-xs text-slate-500">
                    Run ID: {run.id}
                  </p>
                </article>
              );
            })}
          </div>
        )}
      </div>
    </section>
  );
}
