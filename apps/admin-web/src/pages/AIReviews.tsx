
import { useEffect, useMemo, useState } from "react";

import {
  AlertCircle,
  AlertTriangle,
  BrainCircuit,
  Camera,
  CheckCircle2,
  ChevronRight,
  Clock3,
  ClipboardCheck,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
} from "lucide-react";

import {
  getInspections,
  type InspectionReport,
} from "../services/inspections";

import HumanReviewPanel from "../components/HumanReviewPanel";

// ============================================
// 1. TYPES
// ============================================

type AgentRun = {
  id: string;
  agentType?: string;
  status: string;
  modelName?: string | null;
  createdAtUtc?: string | null;
  errorSummary?: string | null;
  resultJson?: unknown;
};

type VisionAssessment = {
  evidenceStatus: string;
  summary: string;
  visibleFindings: string[];
  recommendedPhotos: string[];
};

type TriageDecision = {
  priority: string;
  identityConcern: boolean;
  evidenceSufficient: boolean;
  blocksRepairEstimation: boolean;
  requiresHumanReview: boolean;
  reason: string;
  riskFlags: string[];
  recommendedActions: string[];
  sourceVisionRunId?: string;
};

// ============================================
// 2. JSON PARSING HELPERS
// ============================================

function asObject(
  value: unknown
): Record<string, unknown> | null {
  if (
    !value ||
    typeof value !== "object" ||
    Array.isArray(value)
  ) {
    return null;
  }

  return value as Record<string, unknown>;
}

function parseSavedResult(
  value: unknown,
  wrapper: string
): Record<string, unknown> | null {
  try {
    const decoded: unknown =
      typeof value === "string"
        ? JSON.parse(value)
        : value;

    const root = asObject(decoded);

    if (!root) return null;

    const nested =
      root[wrapper] ??
      root[
        wrapper[0].toUpperCase() + wrapper.slice(1)
      ];

    return asObject(nested) ?? root;
  } catch {
    return null;
  }
}

function isStringArray(
  value: unknown
): value is string[] {
  return (
    Array.isArray(value) &&
    value.every(
      (item) => typeof item === "string"
    )
  );
}

// ============================================
// 3. PARSE AGENT 1 ASSESSMENT
// ============================================

function readVision(
  value: unknown
): VisionAssessment | null {
  const data = parseSavedResult(
    value,
    "assessment"
  );

  if (!data) return null;

  const evidenceStatus =
    data.evidenceStatus ?? data.EvidenceStatus;

  const summary =
    data.summary ?? data.Summary;

  const visibleFindings =
    data.visibleFindings ?? data.VisibleFindings;

  const recommendedPhotos =
    data.recommendedPhotos ?? data.RecommendedPhotos;

  if (
    typeof evidenceStatus !== "string" ||
    typeof summary !== "string" ||
    !isStringArray(visibleFindings) ||
    !isStringArray(recommendedPhotos)
  ) {
    return null;
  }

  return {
    evidenceStatus,
    summary,
    visibleFindings,
    recommendedPhotos,
  };
}

// ============================================
// 4. PARSE AGENT 2 TRIAGE DECISION
// ============================================

function readTriage(
  value: unknown
): TriageDecision | null {
  const data = parseSavedResult(
    value,
    "triage"
  );

  if (!data) return null;

  const priority =
    data.priority ?? data.Priority;

  const reason =
    data.reason ?? data.Reason;

  const identityConcern =
    data.identityConcern ?? data.IdentityConcern;

  const evidenceSufficient =
    data.evidenceSufficient ??
    data.EvidenceSufficient;

  const blocksRepairEstimation =
    data.blocksRepairEstimation ??
    data.BlocksRepairEstimation;

  const requiresHumanReview =
    data.requiresHumanReview ??
    data.RequiresHumanReview;

  const riskFlags =
    data.riskFlags ?? data.RiskFlags;

  const recommendedActions =
    data.recommendedActions ??
    data.RecommendedActions;

  const sourceVisionRunId =
    data.sourceVisionRunId ??
    data.SourceVisionRunId;

  if (
    typeof priority !== "string" ||
    typeof reason !== "string" ||
    typeof identityConcern !== "boolean" ||
    typeof evidenceSufficient !== "boolean" ||
    typeof blocksRepairEstimation !== "boolean" ||
    typeof requiresHumanReview !== "boolean" ||
    !isStringArray(riskFlags) ||
    !isStringArray(recommendedActions)
  ) {
    return null;
  }

  return {
    priority,
    reason,
    identityConcern,
    evidenceSufficient,
    blocksRepairEstimation,
    requiresHumanReview,
    riskFlags,
    recommendedActions,

    sourceVisionRunId:
      typeof sourceVisionRunId === "string"
        ? sourceVisionRunId
        : undefined,
  };
}

// ============================================
// 5. API ERROR HANDLING
// ============================================

async function responseMessage(
  response: Response
): Promise<string> {
  try {
    const body: unknown = await response.json();

    const message = asObject(body)?.message;

    if (typeof message === "string") {
      return message;
    }
  } catch {
    // Response may not contain valid JSON.
  }

  return `Request failed (HTTP ${response.status}).`;
}

// ============================================
// 6. LOAD REAL AGENT HISTORY
// ============================================

async function fetchAgentRuns(
  inspectionId: string,
  agent: "vision" | "triage",
  signal?: AbortSignal
): Promise<AgentRun[]> {
  const response = await fetch(
    `/api/inspections/${inspectionId}/ai/${agent}/runs`,
    {
      credentials: "include",
      signal,
    }
  );

  if (!response.ok) {
    throw new Error(
      await responseMessage(response)
    );
  }

  const data: unknown = await response.json();

  if (!Array.isArray(data)) {
    throw new Error(
      "Invalid AI run history response."
    );
  }

  return data as AgentRun[];
}

// ============================================
// 7. REUSABLE DESIGN STYLES
// ============================================

const card =
  "rounded-2xl border border-cyan-400/15 bg-[#10253A]";

const badge =
  "inline-flex rounded-full border px-3 py-1 text-xs font-semibold";

// ============================================
// 8. AI REVIEWS PAGE
// ============================================

export default function AIReviews() {
  // ----------------------------------------
  // Inspection records
  // ----------------------------------------

  const [inspections, setInspections] =
    useState<InspectionReport[]>([]);

  const [inspectionId, setInspectionId] =
    useState("");

  // ----------------------------------------
  // AI execution history
  // ----------------------------------------

  const [visionRuns, setVisionRuns] =
    useState<AgentRun[]>([]);

  const [triageRuns, setTriageRuns] =
    useState<AgentRun[]>([]);

  const [photoCount, setPhotoCount] =
    useState<number | null>(null);

  // ----------------------------------------
  // Loading and execution state
  // ----------------------------------------

  const [
    loadingInspections,
    setLoadingInspections,
  ] = useState(true);

  const [loadingReview, setLoadingReview] =
    useState(false);

  const [running, setRunning] =
    useState(false);

  const [reloadKey, setReloadKey] =
    useState(0);

  // ----------------------------------------
  // Feedback
  // ----------------------------------------

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  // ==========================================
  // 9. SELECTED INSPECTION
  // ==========================================

  const selected = inspections.find(
    (item) => item.id === inspectionId
  );

  // ==========================================
  // 10. LATEST VALID VISION RESULT
  // ==========================================

  const latestVision = useMemo(() => {
    const sorted = [...visionRuns].sort(
      (a, b) =>
        new Date(
          b.createdAtUtc ?? 0
        ).getTime() -
        new Date(
          a.createdAtUtc ?? 0
        ).getTime()
    );

    for (const run of sorted) {
      if (
        run.status !== "Completed" &&
        run.status !== "NeedsMoreEvidence"
      ) {
        continue;
      }

      const value = readVision(
        run.resultJson
      );

      if (value) {
        return { run, value };
      }
    }

    return null;
  }, [visionRuns]);

  // ==========================================
  // 11. LATEST VALID TRIAGE RESULT
  // ==========================================

  const latestTriage = useMemo(() => {
    const sorted = [...triageRuns].sort(
      (a, b) =>
        new Date(
          b.createdAtUtc ?? 0
        ).getTime() -
        new Date(
          a.createdAtUtc ?? 0
        ).getTime()
    );

    for (const run of sorted) {
      if (
        run.status !== "Completed" &&
        run.status !== "NeedsMoreEvidence"
      ) {
        continue;
      }

      const value = readTriage(
        run.resultJson
      );

      if (value) {
        return { run, value };
      }
    }

    return null;
  }, [triageRuns]);

  // ==========================================
  // 12. CHECK WHETHER TRIAGE IS OUTDATED
  // ==========================================

  const triageIsStale = Boolean(
    latestVision &&
    latestTriage &&
    latestTriage.value.sourceVisionRunId !==
      latestVision.run.id
  );

  // ==========================================
  // 13. HUMAN APPROVAL ELIGIBILITY
  // ==========================================

  // This is a frontend safeguard.
  //
  // ASP.NET Core performs the authoritative
  // approval checks before writing to PostgreSQL.

  const approvalBlockReason =
    !latestVision
      ? "A saved Damage Vision assessment is required."
      : !latestTriage
      ? "A saved Damage Triage assessment is required."
      : triageIsStale
      ? "Triage does not reference the latest Vision result. Run triage again."
      : latestTriage.value.identityConcern
      ? "Vehicle identity is unverified. Obtain photographs of the registered vehicle."
      : !latestTriage.value.evidenceSufficient
      ? "The current photographic evidence is insufficient."
      : latestTriage.value.blocksRepairEstimation
      ? "Damage Triage has flagged a repair-estimation hold."
      : !latestTriage.value.requiresHumanReview
      ? "The saved triage result is missing the required human-review flag."
      : "";

  // ==========================================
  // 14. COMBINED AI EXECUTION HISTORY
  // ==========================================

  const timeline = useMemo(() => {
    return [
      ...visionRuns.map((run) => ({
        ...run,
        label: "Vision",
      })),

      ...triageRuns.map((run) => ({
        ...run,
        label: "Triage",
      })),
    ]
      .sort(
        (a, b) =>
          new Date(
            b.createdAtUtc ?? 0
          ).getTime() -
          new Date(
            a.createdAtUtc ?? 0
          ).getTime()
      )
      .slice(0, 12);
  }, [visionRuns, triageRuns]);

  // ==========================================
  // 15. LOAD INSPECTIONS
  // ==========================================

  useEffect(() => {
    let active = true;

    void getInspections()
      .then((items) => {
        if (!active) return;

        setInspections(items);

        setInspectionId(
          (previous) =>
            previous || items[0]?.id || ""
        );
      })
      .catch((cause: unknown) => {
        if (active) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Could not load inspections."
          );
        }
      })
      .finally(() => {
        if (active) {
          setLoadingInspections(false);
        }
      });

    return () => {
      active = false;
    };
  }, []);

  // ==========================================
  // 16. LOAD PHOTOGRAPHS AND AI RESULTS
  // ==========================================

  useEffect(() => {
    if (!inspectionId) return;

    const controller = new AbortController();

    setLoadingReview(true);
    setError(null);

    setPhotoCount(null);
    setVisionRuns([]);
    setTriageRuns([]);

    async function load() {
      try {
        const [
          photosResponse,
          visions,
          triages,
        ] = await Promise.all([
          fetch(
            `/api/inspections/${inspectionId}/images`,
            {
              credentials: "include",
              signal: controller.signal,
            }
          ),

          fetchAgentRuns(
            inspectionId,
            "vision",
            controller.signal
          ),

          fetchAgentRuns(
            inspectionId,
            "triage",
            controller.signal
          ),
        ]);

        if (!photosResponse.ok) {
          throw new Error(
            await responseMessage(
              photosResponse
            )
          );
        }

        const photos: unknown =
          await photosResponse.json();

        if (!Array.isArray(photos)) {
          throw new Error(
            "Invalid inspection image response."
          );
        }

        if (!controller.signal.aborted) {
          setPhotoCount(photos.length);
          setVisionRuns(visions);
          setTriageRuns(triages);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Could not load saved AI assessments."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingReview(false);
        }
      }
    }

    void load();

    return () => controller.abort();
  }, [inspectionId, reloadKey]);

  // ==========================================
  // 17. RUN REAL DAMAGE TRIAGE AGENT
  // ==========================================

  async function runTriage() {
    if (
      running ||
      loadingReview ||
      !inspectionId ||
      !latestVision
    ) {
      return;
    }

    const confirmed = window.confirm(
      "Run Damage Triage again? This calls Gemini and saves a new AI execution."
    );

    if (!confirmed) return;

    const targetId = inspectionId;

    setRunning(true);
    setError(null);
    setNotice(null);

    try {
      // Retrieve CSRF token.

      const csrfResponse = await fetch(
        "/api/auth/csrf",
        {
          credentials: "include",
          cache: "no-store",
        }
      );

      if (!csrfResponse.ok) {
        throw new Error(
          await responseMessage(csrfResponse)
        );
      }

      const csrf: unknown =
        await csrfResponse.json();

      const token =
        asObject(csrf)?.requestToken;

      if (typeof token !== "string") {
        throw new Error(
          "CSRF token unavailable."
        );
      }

      // Execute the real Agent 2 endpoint.

      const response = await fetch(
        `/api/inspections/${targetId}/ai/triage/run`,
        {
          method: "POST",
          credentials: "include",
          headers: {
            "X-CSRF-TOKEN": token,
          },
        }
      );

      if (!response.ok) {
        throw new Error(
          await responseMessage(response)
        );
      }

      setNotice(
        "New triage saved. Human verification is still required."
      );

      // Refresh saved results.

      setReloadKey(
        (value) => value + 1
      );
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : "Could not run triage."
      );
    } finally {
      setRunning(false);
    }
  }

  // ==========================================
  // 18. PAGE USER INTERFACE
  // ==========================================

  return (
    <section className="mx-auto max-w-[1450px] space-y-6 pb-10 text-white">

      {/* ======================================
          PAGE HEADER
      ====================================== */}

      <header className="flex flex-wrap items-start justify-between gap-4">

        <div>
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
            <BrainCircuit size={17} />
            AutoOps Intelligence / Review Workspace
          </p>

          <h1 className="mt-3 text-3xl font-bold tracking-tight">
            AI Reviews
          </h1>

          <p className="mt-2 text-sm text-slate-400">
            Review real Vision and Triage results and
            record accountable human decisions.
          </p>
        </div>

        <button
          type="button"
          onClick={() =>
            setReloadKey(
              (value) => value + 1
            )
          }
          disabled={
            !inspectionId ||
            loadingReview ||
            running
          }
          className="flex items-center gap-2 rounded-xl border border-cyan-400/25 bg-[#152C40] px-4 py-3 text-sm text-cyan-200 hover:bg-[#1B3A50] disabled:opacity-50"
        >
          <RefreshCw
            size={17}
            className={
              loadingReview
                ? "animate-spin"
                : ""
            }
          />

          Refresh Results
        </button>
      </header>

      {/* ======================================
          INSPECTION SELECTOR
      ====================================== */}

      <div className={`${card} p-5 sm:p-6`}>

        <label
          htmlFor="review-inspection"
          className="mb-2 block text-sm font-semibold"
        >
          Select Vehicle Inspection
        </label>

        <select
          id="review-inspection"
          value={inspectionId}
          disabled={
            loadingInspections || running
          }
          onChange={(event) => {
            setNotice(null);
            setInspectionId(
              event.target.value
            );
          }}
          className="w-full rounded-xl border border-cyan-400/30 bg-[#091A2B] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400 disabled:opacity-50"
        >
          {inspections.length === 0 && (
            <option value="">
              No inspections available
            </option>
          )}

          {inspections.map((item) => (
            <option
              key={item.id}
              value={item.id}
            >
              {item.registrationNumber} —{" "}
              {item.vehicleMake}{" "}
              {item.vehicleModel} —{" "}
              {item.damageArea}
            </option>
          ))}
        </select>

        <p className="mt-3 flex items-center gap-2 text-xs text-slate-400">
          <Camera size={15} />

          {photoCount === null
            ? "Checking photographs..."
            : `${photoCount} saved photograph(s)`}

          {selected
            ? ` · Inspection status: ${selected.status}`
            : ""}
        </p>
      </div>

      {/* ======================================
          ERROR AND SUCCESS MESSAGES
      ====================================== */}

      {error && (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
        >
          <AlertCircle size={18} />
          {error}
        </p>
      )}

      {notice && (
        <p
          role="status"
          className="flex items-start gap-2 rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-4 text-sm text-emerald-200"
        >
          <CheckCircle2 size={18} />
          {notice}
        </p>
      )}

      {/* ======================================
          THREE SUMMARY CARDS
      ====================================== */}

      <div className="grid gap-4 lg:grid-cols-3">

        {/* AGENT 1 */}

        <div className={`${card} p-5`}>

          <p className="flex items-center gap-2 text-xs uppercase tracking-wider text-slate-400">
            <BrainCircuit size={17} />
            Agent 1 / Vision
          </p>

          <p className="mt-3 text-lg font-bold">
            {latestVision?.value.evidenceStatus ??
              "Not assessed"}
          </p>

          <p className="mt-2 text-xs text-slate-400">
            Photograph evidence assessment
          </p>
        </div>

        {/* AGENT 2 */}

        <div className={`${card} p-5`}>

          <p className="flex items-center gap-2 text-xs uppercase tracking-wider text-slate-400">
            <ShieldAlert size={17} />
            Agent 2 / Triage
          </p>

          <p className="mt-3 text-lg font-bold">
            {latestTriage?.value.priority ??
              "Not assessed"}
          </p>

          <p className="mt-2 text-xs text-slate-400">
            Priority from saved AI results
          </p>
        </div>

        {/* ESTIMATION READINESS */}

        <div className={`${card} p-5`}>

          <p className="flex items-center gap-2 text-xs uppercase tracking-wider text-slate-400">
            <ClipboardCheck size={17} />
            Repair Estimate Readiness
          </p>

          <p
            className={`mt-3 text-lg font-bold ${
              approvalBlockReason
                ? "text-amber-300"
                : "text-white"
            }`}
          >
            {!latestTriage
              ? "Not evaluated"
              : approvalBlockReason
              ? "Hold recommended"
              : "Human review needed"}
          </p>

          <p className="mt-2 text-xs text-slate-400">
            Advisory only; estimator-side enforcement
            is a future milestone.
          </p>
        </div>
      </div>

      {/* ======================================
          AGENT 1 AND AGENT 2 RESULTS
      ====================================== */}

      {loadingReview ? (

        <p className="flex items-center gap-2 rounded-2xl border border-white/10 p-6 text-sm text-slate-400">
          <RefreshCw
            size={18}
            className="animate-spin"
          />

          Loading saved assessments...
        </p>

      ) : (

        <div className="grid gap-5 xl:grid-cols-2">

          {/* ==================================
              AGENT 1 — DAMAGE VISION
          ================================== */}

          <article className={`${card} p-5 sm:p-6`}>

            <div className="mb-4 flex items-center justify-between gap-2">
              <h2 className="flex items-center gap-2 text-lg font-bold">
                <BrainCircuit
                  size={20}
                  className="text-cyan-400"
                />

                Damage Vision
              </h2>

              <span
                className={`${badge} border-cyan-400/25 bg-cyan-400/10 text-cyan-200`}
              >
                Agent 01
              </span>
            </div>

            {latestVision ? (

              <div className="space-y-5">

                <p className="text-sm leading-7 text-slate-200">
                  {latestVision.value.summary}
                </p>

                {/* VISIBLE FINDINGS */}

                <div>
                  <h3 className="mb-2 text-sm font-semibold">
                    Visible Findings
                  </h3>

                  {latestVision.value.visibleFindings.length ? (
                    <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                      {latestVision.value.visibleFindings.map(
                        (item, index) => (
                          <li key={index}>
                            {item}
                          </li>
                        )
                      )}
                    </ul>
                  ) : (
                    <p className="text-sm text-slate-400">
                      No findings confirmed.
                    </p>
                  )}
                </div>

                {/* RECOMMENDED PHOTOS */}

                <div>
                  <h3 className="mb-2 text-sm font-semibold">
                    Recommended Photographs
                  </h3>

                  {latestVision.value.recommendedPhotos.length ? (
                    <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                      {latestVision.value.recommendedPhotos.map(
                        (item, index) => (
                          <li key={index}>
                            {item}
                          </li>
                        )
                      )}
                    </ul>
                  ) : (
                    <p className="text-sm text-slate-400">
                      No additional suggestions.
                    </p>
                  )}
                </div>

                <p className="break-all border-t border-white/10 pt-3 text-xs text-slate-500">
                  Model:{" "}
                  {latestVision.run.modelName ?? "Gemini"}
                  {" · "}
                  Run ID: {latestVision.run.id}
                </p>
              </div>

            ) : (

              <p className="rounded-xl border border-dashed border-white/15 p-6 text-sm text-slate-400">
                No saved Vision assessment.
                Run Agent 1 from Damage Reports first.
              </p>

            )}
          </article>

          {/* ==================================
              AGENT 2 — DAMAGE TRIAGE
          ================================== */}

          <article className={`${card} p-5 sm:p-6`}>

            <div className="mb-4 flex items-center justify-between gap-2">

              <h2 className="flex items-center gap-2 text-lg font-bold">
                <ShieldAlert
                  size={20}
                  className="text-amber-300"
                />

                Damage Triage
              </h2>

              <span
                className={`${badge} border-amber-400/30 bg-amber-400/10 text-amber-200`}
              >
                Agent 02
              </span>
            </div>

            {latestTriage ? (

              <div className="space-y-5">

                {/* OUTDATED TRIAGE WARNING */}

                {triageIsStale && (
                  <p className="flex items-center gap-2 rounded-xl border border-amber-400/30 bg-amber-400/10 p-3 text-sm text-amber-200">
                    <AlertTriangle size={19} />
                    New Vision findings exist;
                    run triage again.
                  </p>
                )}

                {/* VEHICLE MISMATCH WARNING */}

                {latestTriage.value.identityConcern && (
                  <p className="flex items-center gap-2 rounded-xl border border-amber-400/30 bg-amber-400/10 p-3 text-sm font-semibold text-amber-200">
                    <AlertTriangle size={19} />

                    Vehicle identity requires verification
                  </p>
                )}

                <p className="text-sm leading-7 text-slate-200">
                  {latestTriage.value.reason}
                </p>

                {/* EVIDENCE STATUS */}

                <div className="grid gap-3 sm:grid-cols-2">

                  <div className="rounded-xl bg-[#091B2C] p-3">

                    <p className="text-xs text-slate-400">
                      Evidence Sufficient
                    </p>

                    <p className="mt-1 font-semibold">
                      {latestTriage.value.evidenceSufficient
                        ? "Yes (preliminary)"
                        : "No"}
                    </p>
                  </div>

                  <div className="rounded-xl bg-[#091B2C] p-3">

                    <p className="text-xs text-slate-400">
                      Human Review Required
                    </p>

                    <p className="mt-1 font-semibold">
                      {latestTriage.value.requiresHumanReview
                        ? "Yes"
                        : "Review policy applies"}
                    </p>
                  </div>
                </div>

                {/* RISK FLAGS */}

                <div>
                  <h3 className="mb-2 text-sm font-semibold">
                    Risk Flags (
                    {latestTriage.value.riskFlags.length})
                  </h3>

                  {latestTriage.value.riskFlags.length ? (
                    <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                      {latestTriage.value.riskFlags.map(
                        (item, index) => (
                          <li key={index}>
                            {item}
                          </li>
                        )
                      )}
                    </ul>
                  ) : (
                    <p className="text-sm text-slate-400">
                      No specific flags.
                    </p>
                  )}
                </div>

                {/* RECOMMENDED ACTIONS */}

                <div>
                  <h3 className="mb-2 text-sm font-semibold">
                    Recommended Actions (
                    {latestTriage.value.recommendedActions.length})
                  </h3>

                  {latestTriage.value.recommendedActions.length ? (
                    <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                      {latestTriage.value.recommendedActions.map(
                        (item, index) => (
                          <li key={index}>
                            {item}
                          </li>
                        )
                      )}
                    </ul>
                  ) : (
                    <p className="text-sm text-slate-400">
                      No recommended actions.
                    </p>
                  )}
                </div>

                <p className="break-all border-t border-white/10 pt-3 text-xs text-slate-500">
                  Model:{" "}
                  {latestTriage.run.modelName ?? "Gemini"}
                  {" · "}
                  Run ID: {latestTriage.run.id}
                </p>
              </div>

            ) : (

              <p className="rounded-xl border border-dashed border-white/15 p-6 text-sm text-slate-400">
                No saved triage.
                A completed Vision assessment
                is required first.
              </p>

            )}

            {/* RUN TRIAGE BUTTON */}

            <button
              type="button"
              onClick={() => void runTriage()}
              disabled={
                !latestVision ||
                !inspectionId ||
                loadingReview ||
                running
              }
              className="mt-5 flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#061B2C] hover:bg-cyan-300 disabled:opacity-50"
            >
              {running ? (
                <RefreshCw
                  size={17}
                  className="animate-spin"
                />
              ) : (
                <ChevronRight size={17} />
              )}

              {running
                ? "Running triage..."
                : latestTriage
                ? "Run New Triage"
                : "Run Damage Triage"}
            </button>

            <p className="mt-2 text-xs text-slate-500">
              A new run calls Gemini
              and is saved to PostgreSQL.
            </p>
          </article>
        </div>
      )}

      {/* ======================================
          AI EXECUTION HISTORY
      ====================================== */}

      <section className={`${card} p-5 sm:p-6`}>

        <h2 className="flex items-center gap-2 text-lg font-bold">
          <Clock3
            size={20}
            className="text-cyan-400"
          />

          AI Execution History
        </h2>

        <p className="mt-1 text-xs text-slate-400">
          Recent executions for the selected inspection
        </p>

        {timeline.length ? (

          <div className="mt-4 space-y-2">
            {timeline.map((run) => (

              <div
                key={`${run.label}-${run.id}`}
                className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/10 bg-[#0B1C2F] px-4 py-3"
              >

                <div>
                  <p className="text-sm font-semibold">
                    Agent {run.label}
                    {" · "}
                    {run.modelName ?? "Gemini"}
                  </p>

                  <p className="mt-1 text-xs text-slate-400">
                    {run.createdAtUtc
                      ? new Date(
                          run.createdAtUtc
                        ).toLocaleString()
                      : "Date unavailable"}
                  </p>

                  {run.status === "Failed" &&
                    run.errorSummary && (
                      <p className="mt-1 text-xs text-rose-300">
                        {run.errorSummary}
                      </p>
                    )}
                </div>

                <span
                  className={`${badge} ${
                    run.status === "Failed"
                      ? "border-rose-400/25 bg-rose-400/10 text-rose-300"
                      : run.status === "NeedsMoreEvidence"
                      ? "border-amber-400/25 bg-amber-400/10 text-amber-200"
                      : "border-cyan-400/25 bg-cyan-400/10 text-cyan-200"
                  }`}
                >
                  {run.status}
                </span>

              </div>
            ))}
          </div>

        ) : (

          <p className="mt-4 text-sm text-slate-400">
            No AI runs found.
          </p>

        )}
      </section>

      {/* ======================================
          HUMAN REVIEW & AUDIT SYSTEM
      ====================================== */}

      {inspectionId && !loadingReview && (
        <HumanReviewPanel
          key={inspectionId}
          inspectionId={inspectionId}
          visionRunId={
            latestVision?.run.id ?? null
          }
          triageRunId={
            latestTriage?.run.id ?? null
          }
          approvalBlocked={
            approvalBlockReason.length > 0
          }
          approvalBlockReason={
            approvalBlockReason
          }
        />
      )}

      {/* ======================================
          HUMAN REVIEW SAFETY NOTICE
      ====================================== */}

      <div className="flex items-start gap-3 rounded-2xl border border-amber-400/20 bg-amber-400/5 p-5">

        <ShieldCheck
          size={20}
          className="mt-0.5 shrink-0 text-amber-300"
        />

        <div>
          <p className="text-sm font-semibold">
            Human Verification Is Required
          </p>

          <p className="mt-1 text-xs leading-6 text-slate-400">
            AI findings are advisory, not safety
            certification.

            Human decisions are recorded by the
            authorized Review API.

            Repair Estimator backend enforcement
            is a separate milestone.
          </p>
        </div>
      </div>

    </section>
  );
}
