
import { useEffect, useMemo, useState } from "react";

import {
  AlertTriangle,
  BrainCircuit,
  Camera,
  CheckCircle2,
  LoaderCircle,
  RefreshCw,
  ShieldCheck,
} from "lucide-react";

// ============================================
// TYPES
// ============================================

type Inspection = {
  id: string;
  registrationNumber: string;
  vehicleMake: string;
  vehicleModel: string;
  damageArea: string;
};

type Assessment = {
  evidenceStatus: string;
  summary: string;
  visibleFindings: string[];
  recommendedPhotos: string[];
};

type AgentRun = {
  id: string;
  agentType?: string;
  status: string;
  modelName?: string | null;
  createdAtUtc?: string | null;
  completedAtUtc?: string | null;
  errorSummary?: string | null;
  resultJson?: unknown;
};

// ============================================
// API ERROR HANDLING
// ============================================

async function responseError(response: Response): Promise<string> {
  try {
    const data: unknown = await response.json();

    if (data && typeof data === "object" && "message" in data) {
      const message = (data as { message?: unknown }).message;

      if (typeof message === "string") {
        return message;
      }
    }
  } catch {
    // Error body may be empty or not JSON.
  }

  return `Request failed (HTTP ${response.status}).`;
}

// ============================================
// PARSE SAVED AI ASSESSMENTS
// ============================================

function parseAssessment(input: unknown): Assessment | null {
  let value = input;

  if (typeof value === "string") {
    try {
      value = JSON.parse(value) as unknown;
    } catch {
      return null;
    }
  }

  if (!value || typeof value !== "object") {
    return null;
  }

  const raw = value as Record<string, unknown>;

  const source =
    raw.assessment && typeof raw.assessment === "object"
      ? (raw.assessment as Record<string, unknown>)
      : raw;

  const status = source.evidenceStatus ?? source.EvidenceStatus;
  const summary = source.summary ?? source.Summary;

  const findings =
    source.visibleFindings ?? source.VisibleFindings;

  const photos =
    source.recommendedPhotos ?? source.RecommendedPhotos;

  if (
    typeof status !== "string" ||
    typeof summary !== "string" ||
    !Array.isArray(findings) ||
    !findings.every((item) => typeof item === "string") ||
    !Array.isArray(photos) ||
    !photos.every((item) => typeof item === "string")
  ) {
    return null;
  }

  return {
    evidenceStatus: status,
    summary,
    visibleFindings: findings as string[],
    recommendedPhotos: photos as string[],
  };
}

// ============================================
// STATUS BADGE STYLING
// ============================================

function badgeStyle(status: string): string {
  if (status === "Completed") {
    return "border-emerald-400/25 bg-emerald-400/10 text-emerald-300";
  }

  if (status === "NeedsMoreEvidence") {
    return "border-amber-400/25 bg-amber-400/10 text-amber-300";
  }

  if (status === "Failed") {
    return "border-rose-400/25 bg-rose-400/10 text-rose-300";
  }

  return "border-cyan-400/25 bg-cyan-400/10 text-cyan-300";
}

// ============================================
// DAMAGE VISION AGENT PANEL
// ============================================

export default function DamageVisionPanel() {
  const [inspections, setInspections] = useState<Inspection[]>([]);

  const [selectedId, setSelectedId] = useState("");

  const [photos, setPhotos] = useState<number | null>(null);

  const [runs, setRuns] = useState<AgentRun[]>([]);

  const [loadingList, setLoadingList] = useState(true);

  const [loadingDetails, setLoadingDetails] = useState(false);

  const [running, setRunning] = useState(false);

  const [refreshKey, setRefreshKey] = useState(0);

  const [fresh, setFresh] = useState<Assessment | null>(null);

  const [freshModel, setFreshModel] = useState("");

  const [error, setError] = useState<string | null>(null);

  const [notice, setNotice] = useState<string | null>(null);

  // ==========================================
  // CURRENT INSPECTION
  // ==========================================

  const selected = inspections.find(
    (item) => item.id === selectedId
  );

  // ==========================================
  // SAVED ASSESSMENT FROM DATABASE
  // ==========================================

  const savedAssessment = useMemo(() => {
    for (const run of runs) {
      const assessment = parseAssessment(run.resultJson);

      if (assessment) {
        return {
          assessment,
          model: run.modelName ?? "Gemini",
        };
      }
    }

    return null;
  }, [runs]);

  const assessment =
    fresh ?? savedAssessment?.assessment ?? null;

  const model =
    freshModel || savedAssessment?.model || "Gemini";

  // ==========================================
  // LOAD INSPECTIONS
  // ==========================================

  useEffect(() => {
    const controller = new AbortController();

    (async () => {
      try {
        const response = await fetch("/api/inspections", {
          credentials: "include",
          signal: controller.signal,
        });

        if (!response.ok) {
          throw new Error(await responseError(response));
        }

        const data: unknown = await response.json();

        if (!Array.isArray(data)) {
          throw new Error("Invalid inspection response.");
        }

        const list = data as Inspection[];

        if (!controller.signal.aborted) {
          setInspections(list);

          setSelectedId(
            (existing) => existing || list[0]?.id || ""
          );
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Cannot load inspections."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingList(false);
        }
      }
    })();

    return () => controller.abort();
  }, []);

  // ==========================================
  // LOAD PHOTOGRAPHS AND AI HISTORY
  // ==========================================

  useEffect(() => {
    if (!selectedId) return;

    const controller = new AbortController();

    setPhotos(null);
    setLoadingDetails(true);
    setFresh(null);
    setFreshModel("");
    setError(null);
    setNotice(null);

    (async () => {
      try {
        const [photosResponse, runsResponse] =
          await Promise.all([
            fetch(
              `/api/inspections/${selectedId}/images`,
              {
                credentials: "include",
                signal: controller.signal,
              }
            ),
            fetch(
              `/api/inspections/${selectedId}/ai/vision/runs`,
              {
                credentials: "include",
                signal: controller.signal,
              }
            ),
          ]);

        if (!photosResponse.ok) {
          throw new Error(
            await responseError(photosResponse)
          );
        }

        if (!runsResponse.ok) {
          throw new Error(
            await responseError(runsResponse)
          );
        }

        const photoData: unknown =
          await photosResponse.json();

        const history: unknown =
          await runsResponse.json();

        if (
          !Array.isArray(photoData) ||
          !Array.isArray(history)
        ) {
          throw new Error(
            "Unexpected response from AutoOps API."
          );
        }

        if (!controller.signal.aborted) {
          setPhotos(photoData.length);
          setRuns(history as AgentRun[]);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Cannot load AI history."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingDetails(false);
        }
      }
    })();

    return () => controller.abort();
  }, [selectedId, refreshKey]);

  // ==========================================
  // EXECUTE REAL GEMINI ANALYSIS
  // ==========================================

  async function runAnalysis() {
    if (!selectedId || !photos || running) return;

    setRunning(true);
    setError(null);
    setNotice(null);
    setFresh(null);
    setFreshModel("");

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
          await responseError(csrfResponse)
        );
      }

      const csrf: { requestToken?: string } =
        await csrfResponse.json();

      if (!csrf.requestToken) {
        throw new Error(
          "Backend did not return a CSRF token."
        );
      }

      // Execute the server-side AI agent.
      // The Gemini API key stays on the backend.

      const response = await fetch(
        `/api/inspections/${selectedId}/ai/vision/run`,
        {
          method: "POST",
          credentials: "include",
          headers: {
            "X-CSRF-TOKEN": csrf.requestToken,
          },
        }
      );

      if (!response.ok) {
        throw new Error(
          await responseError(response)
        );
      }

      const result: {
        assessment?: unknown;
        model?: string;
      } = await response.json();

      const parsed = parseAssessment(
        result.assessment
      );

      if (!parsed) {
        throw new Error(
          "Gemini returned an unexpected assessment format."
        );
      }

      setFresh(parsed);
      setFreshModel(result.model ?? "Gemini");

      setNotice(
        "AI assessment saved. Human verification is required."
      );
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : "Damage analysis failed."
      );
    } finally {
      // Refresh run history after execution.

      try {
        const response = await fetch(
          `/api/inspections/${selectedId}/ai/vision/runs`,
          {
            credentials: "include",
          }
        );

        if (response.ok) {
          const history: unknown =
            await response.json();

          if (Array.isArray(history)) {
            setRuns(history as AgentRun[]);
          }
        }
      } catch {
        // Keep the original error if history reload fails.
      }

      setRunning(false);
    }
  }

  // ==========================================
  // USER INTERFACE
  // ==========================================

  return (
    <section className="overflow-hidden rounded-3xl border border-cyan-400/20 bg-[#0A192B] text-slate-100">

      {/* HEADER */}

      <div className="border-b border-white/10 bg-gradient-to-r from-[#102B43] to-[#0A192B] p-6">
        <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-300">
          <BrainCircuit size={18} />
          AutoOps Intelligence / Agent 01
        </p>

        <h2 className="mt-3 text-2xl font-bold">
          Damage Vision Analysis
        </h2>

        <p className="mt-2 text-sm text-slate-400">
          Real Gemini analysis of inspection photographs,
          with saved history.
        </p>
      </div>

      <div className="space-y-6 p-6">

        {/* INSPECTION SELECTION AND ACTIONS */}

        <div className="flex flex-wrap items-end gap-3">
          <div className="min-w-[250px] flex-1">
            <label
              htmlFor="vision-inspection"
              className="mb-2 block text-sm font-semibold"
            >
              Inspection for AI analysis
            </label>

            <select
              id="vision-inspection"
              value={selectedId}
              onChange={(event) =>
                setSelectedId(event.target.value)
              }
              disabled={running || loadingList}
              className="w-full rounded-xl border border-slate-600 bg-[#13283D] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400 disabled:opacity-50"
            >
              {inspections.length === 0 && (
                <option value="">
                  No inspections available
                </option>
              )}

              {inspections.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.registrationNumber} —{" "}
                  {item.vehicleMake} {item.vehicleModel} —{" "}
                  {item.damageArea}
                </option>
              ))}
            </select>
          </div>

          <button
            type="button"
            onClick={() =>
              setRefreshKey((value) => value + 1)
            }
            disabled={running || loadingDetails || !selectedId}
            title="Reload photos and saved assessments"
            className="flex items-center gap-2 rounded-xl border border-white/20 px-4 py-3 text-sm hover:bg-white/5 disabled:opacity-50"
          >
            <RefreshCw size={17} />
            Refresh
          </button>

          <button
            type="button"
            onClick={() => void runAnalysis()}
            disabled={
              running ||
              loadingDetails ||
              loadingList ||
              !selectedId ||
              !photos
            }
            className="flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#052033] hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {running ? (
              <>
                <LoaderCircle
                  size={18}
                  className="animate-spin"
                />
                Analyzing…
              </>
            ) : (
              <>
                <BrainCircuit size={18} />
                Run AI Damage Analysis
              </>
            )}
          </button>
        </div>

        {/* PHOTO COUNT */}

        <p
          className="flex items-center gap-2 text-sm text-slate-400"
          aria-live="polite"
        >
          <Camera size={16} />

          {loadingDetails || photos === null
            ? "Checking photographs…"
            : `${photos} uploaded photograph${photos === 1 ? "" : "s"}`}

          {selected && ` · ${selected.registrationNumber}`}
        </p>

        {/* MISSING PHOTO WARNING */}

        {photos === 0 && !loadingDetails && (
          <p className="flex items-start gap-2 rounded-xl border border-amber-400/25 bg-amber-400/10 p-4 text-sm text-amber-200">
            <AlertTriangle size={18} />
            Upload an inspection photograph above before running AI.
          </p>
        )}

        {/* ERROR */}

        {error && (
          <p
            role="alert"
            className="rounded-xl border border-rose-400/25 bg-rose-400/10 p-4 text-sm text-rose-200"
          >
            {error}
          </p>
        )}

        {/* SUCCESS */}

        {notice && (
          <p
            role="status"
            className="flex items-center gap-2 rounded-xl border border-emerald-400/25 bg-emerald-400/10 p-4 text-sm text-emerald-200"
          >
            <CheckCircle2 size={18} />
            {notice}
          </p>
        )}

        {/* AI ASSESSMENT */}

        {assessment ? (
          <div className="space-y-5 rounded-2xl border border-white/10 bg-[#0E2135] p-5">

            <div className="flex flex-wrap items-center justify-between gap-3">
              <h3 className="text-lg font-bold">
                Saved AI Assessment
              </h3>

              <span className="rounded-full border border-cyan-400/25 bg-cyan-400/10 px-3 py-1 text-xs text-cyan-200">
                {assessment.evidenceStatus}
              </span>
            </div>

            <p className="text-sm leading-7 text-slate-200">
              {assessment.summary}
            </p>

            <div className="grid gap-4 md:grid-cols-2">

              {/* VISIBLE FINDINGS */}

              <div className="rounded-xl border border-white/10 bg-[#10283E] p-4">
                <h4 className="mb-3 font-semibold">
                  Visible findings ({assessment.visibleFindings.length})
                </h4>

                {assessment.visibleFindings.length ? (
                  <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                    {assessment.visibleFindings.map(
                      (item, index) => (
                        <li key={index}>{item}</li>
                      )
                    )}
                  </ul>
                ) : (
                  <p className="text-sm text-slate-400">
                    No findings could be confirmed.
                  </p>
                )}
              </div>

              {/* RECOMMENDED PHOTOGRAPHS */}

              <div className="rounded-xl border border-white/10 bg-[#10283E] p-4">
                <h4 className="mb-3 font-semibold">
                  Recommended photographs (
                  {assessment.recommendedPhotos.length})
                </h4>

                {assessment.recommendedPhotos.length ? (
                  <ul className="list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                    {assessment.recommendedPhotos.map(
                      (item, index) => (
                        <li key={index}>{item}</li>
                      )
                    )}
                  </ul>
                ) : (
                  <p className="text-sm text-slate-400">
                    No additional photos suggested.
                  </p>
                )}
              </div>
            </div>

            {/* HUMAN REVIEW NOTICE */}

            <p className="flex flex-wrap items-center gap-2 border-t border-white/10 pt-4 text-xs text-slate-400">
              <ShieldCheck size={17} />
              Model: {model} · Human review required before repair decisions.
            </p>
          </div>
        ) : (
          <p className="rounded-2xl border border-dashed border-white/15 bg-[#0E2135] px-5 py-10 text-center text-sm text-slate-400">
            {loadingDetails
              ? "Loading saved AI assessments…"
              : "No saved assessment found for this inspection."}
          </p>
        )}

        {/* AI RUN HISTORY */}

        <div>
          <h3 className="mb-3 text-sm font-bold uppercase tracking-wider text-slate-300">
            AI Run History
          </h3>

          {runs.length === 0 ? (
            <p className="text-sm text-slate-400">
              No AI runs recorded.
            </p>
          ) : (
            <div className="space-y-2">
              {runs.slice(0, 6).map((run) => (
                <div
                  key={run.id}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/10 bg-[#10243A] px-4 py-3"
                >
                  <div>
                    <p className="text-sm font-semibold">
                      {run.modelName ?? "Gemini"}
                    </p>

                    <p className="mt-1 text-xs text-slate-400">
                      {run.createdAtUtc
                        ? new Date(
                            run.createdAtUtc
                          ).toLocaleString()
                        : "Date unavailable"}
                    </p>
                  </div>

                  <span
                    className={`rounded-full border px-3 py-1 text-xs font-semibold ${badgeStyle(run.status)}`}
                  >
                    {run.status}
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </section>
  );
}