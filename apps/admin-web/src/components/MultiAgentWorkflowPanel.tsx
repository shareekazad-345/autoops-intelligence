
import { useEffect, useState } from "react";

import {
  AlertCircle,
  AlertTriangle,
  ArrowRight,
  BrainCircuit,
  CalendarClock,
  Camera,
  CheckCircle2,
  Clock3,
  FileCheck2,
  Play,
  RefreshCw,
  ShieldCheck,
  Wrench,
} from "lucide-react";

// ============================================
// AUTOOPS WORKFLOW TYPES
// ============================================

type Inspection = {
  id: string;
  registrationNumber?: string;
  vehicleMake?: string;
  vehicleModel?: string;
  damageArea?: string;
};

type AgentSnapshot = {
  id: string;
  status: string;
  createdAtUtc: string;
  completedAtUtc?: string | null;
};

type WorkflowSnapshot = {
  inspectionId: string;
  registrationNumber: string;
  inspectionStatus: string;
  photographCount: number;
  currentStage: string;
  nextAction: string;

  canCreateEstimate: boolean;
  canRunAgent3: boolean;
  canScheduleRepair: boolean;

  agent1Vision: AgentSnapshot | null;
  agent2Triage: AgentSnapshot | null;
  agent3Estimator: AgentSnapshot | null;
  agent4Coordinator: AgentSnapshot | null;

  latestHumanReviewId: string | null;
  latestHumanDecision: string | null;
  latestEstimateId: string | null;

  blockingReasons: string[];
  checkedAtUtc: string;
};

type ExecutionResult = {
  inspectionId?: string;
  outcome?: string;
  message?: string;

  visionRunId?: string | null;
  triageRunId?: string | null;

  visionStatus?: string | null;
  triageStatus?: string | null;

  humanReviewRequired?: boolean;
};

type ExecutionFeedback = {
  httpStatus: number;
  result: ExecutionResult;
};

// ============================================
// API HELPERS
// ============================================

async function readJson(
  response: Response
): Promise<unknown> {
  const text = await response.text();

  if (!text) return null;

  try {
    return JSON.parse(text);
  } catch {
    throw new Error(
      `Unexpected API response: HTTP ${response.status}`
    );
  }
}

function getMessage(
  data: unknown,
  fallback: string
): string {
  if (
    data &&
    typeof data === "object" &&
    "message" in data &&
    typeof data.message === "string"
  ) {
    return data.message;
  }

  return fallback;
}

async function fetchApi<T>(
  url: string,
  signal?: AbortSignal
): Promise<T> {
  const response = await fetch(url, {
    credentials: "include",
    cache: "no-store",
    signal,
  });

  const data = await readJson(response);

  if (!response.ok) {
    throw new Error(
      getMessage(
        data,
        `API request failed: HTTP ${response.status}`
      )
    );
  }

  if (data === null) {
    throw new Error("API returned no data.");
  }

  return data as T;
}

// ============================================
// DISPLAY HELPERS
// ============================================

function readable(value: string): string {
  return value
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .replace(/_/g, " ");
}

function statusClasses(status: string): string {
  if (status === "Completed") {
    return "border-emerald-400/30 bg-emerald-400/10 text-emerald-300";
  }

  if (
    status === "NeedsMoreEvidence" ||
    status === "Failed"
  ) {
    return "border-amber-400/30 bg-amber-400/10 text-amber-300";
  }

  if (status === "Running" || status === "Queued") {
    return "border-cyan-400/30 bg-cyan-400/10 text-cyan-300";
  }

  return "border-slate-600 bg-slate-700/20 text-slate-400";
}

// ============================================
// MULTI-AGENT WORKFLOW PANEL
// ============================================

export default function MultiAgentWorkflowPanel() {
  const [inspections, setInspections] =
    useState<Inspection[]>([]);

  const [selectedId, setSelectedId] =
    useState("");

  const [workflow, setWorkflow] =
    useState<WorkflowSnapshot | null>(null);

  const [loadingInspections, setLoadingInspections] =
    useState(true);

  const [loadingWorkflow, setLoadingWorkflow] =
    useState(false);

  const [running, setRunning] =
    useState(false);

  const [refreshKey, setRefreshKey] =
    useState(0);

  const [error, setError] =
    useState<string | null>(null);

  const [execution, setExecution] =
    useState<ExecutionFeedback | null>(null);

  // ========================================
  // 1. LOAD INSPECTIONS
  // ========================================

  useEffect(() => {
    const controller = new AbortController();

    async function load() {
      setLoadingInspections(true);

      try {
        const result = await fetchApi<Inspection[]>(
          "/api/inspections",
          controller.signal
        );

        if (!Array.isArray(result)) {
          throw new Error("Invalid inspection list.");
        }

        if (controller.signal.aborted) return;

        setInspections(result);

        setSelectedId((previous) =>
          result.some((item) => item.id === previous)
            ? previous
            : result[0]?.id ?? ""
        );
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

    void load();

    return () => controller.abort();
  }, []);

  // ========================================
  // 2. LOAD WORKFLOW STATUS
  // ========================================

  useEffect(() => {
    if (!selectedId) {
      setWorkflow(null);
      return;
    }

    const controller = new AbortController();

    async function loadWorkflow() {
      setLoadingWorkflow(true);
      setWorkflow(null);
      setError(null);

      try {
        const result =
          await fetchApi<WorkflowSnapshot>(
            `/api/inspections/${selectedId}/workflow`,
            controller.signal
          );

        if (
          typeof result.currentStage !== "string" ||
          !Array.isArray(result.blockingReasons)
        ) {
          throw new Error(
            "Invalid workflow response."
          );
        }

        if (!controller.signal.aborted) {
          setWorkflow(result);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Workflow could not be loaded."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingWorkflow(false);
        }
      }
    }

    void loadWorkflow();

    return () => controller.abort();
  }, [selectedId, refreshKey]);

  // ========================================
  // 3. RUN AGENT 1 → AGENT 2
  // ========================================

  async function runInitialWorkflow() {
    if (
      !selectedId ||
      !workflow ||
      workflow.photographCount < 1 ||
      running
    ) {
      return;
    }

    const confirmed = window.confirm(
      "Run the AutoOps initial AI workflow?\n\n" +
      "Agent 1 will analyze the inspection evidence. " +
      "Agent 2 will assess its findings when permitted.\n\n" +
      "Gemini API requests may consume quota. " +
      "No repair will be automatically approved."
    );

    if (!confirmed) return;

    setRunning(true);
    setError(null);
    setExecution(null);

    try {
      // Get CSRF token.

      const csrf = await fetchApi<{
        requestToken: string;
      }>("/api/auth/csrf");

      if (!csrf.requestToken) {
        throw new Error(
          "CSRF request token unavailable."
        );
      }

      // Run the backend orchestrator.

      const response = await fetch(
        `/api/inspections/${selectedId}/workflow/run-initial-analysis`,
        {
          method: "POST",
          credentials: "include",

          headers: {
            "X-CSRF-TOKEN": csrf.requestToken,
          },
        }
      );

      const data = await readJson(response);

      const result =
        data && typeof data === "object"
          ? (data as ExecutionResult)
          : {};

      // Display even expected 409 results.
      // AlreadyAnalyzed is not an AI failure.

      setExecution({
        httpStatus: response.status,
        result,
      });

      if (
        !response.ok &&
        ![
          "AlreadyAnalyzed",
          "AwaitingEvidence",
          "ApprovalGate",
          "AlreadyRunning",
        ].includes(result.outcome ?? "")
      ) {
        setError(
          result.message ||
            `Workflow returned HTTP ${response.status}.`
        );
      }

      // Refresh real saved state.

      setRefreshKey((value) => value + 1);
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : "Initial workflow execution failed."
      );
    } finally {
      setRunning(false);
    }
  }

  // ========================================
  // 4. AGENT CARDS
  // ========================================

  const agents = [
    {
      number: "01",
      title: "Damage Vision",
      description: "Photographic evidence analysis",
      Icon: Camera,
      run: workflow?.agent1Vision,
    },
    {
      number: "02",
      title: "Damage Triage",
      description: "Evidence and risk evaluation",
      Icon: ShieldCheck,
      run: workflow?.agent2Triage,
    },
    {
      number: "03",
      title: "Repair Estimator",
      description: "Repair recommendations",
      Icon: Wrench,
      run: workflow?.agent3Estimator,
    },
    {
      number: "04",
      title: "Workshop Coordinator",
      description: "Technician scheduling — planned",
      Icon: CalendarClock,
      run: workflow?.agent4Coordinator,
    },
  ];

  const isFinal =
    workflow?.inspectionStatus === "Approved" ||
    workflow?.inspectionStatus === "Rejected";

  const canAttemptInitial =
    !!workflow &&
    workflow.photographCount >= 1 &&
    workflow.photographCount <= 3 &&
    !isFinal &&
    !running &&
    !loadingWorkflow;

  const outcome =
    execution?.result.outcome ?? "";

  const isExpectedHold = [
    "AlreadyAnalyzed",
    "AwaitingEvidence",
    "ApprovalGate",
    "AlreadyRunning",
  ].includes(outcome);

  // ========================================
  // 5. USER INTERFACE
  // ========================================

  return (
    <section className="space-y-6 rounded-2xl border border-cyan-400/20 bg-[#10253A] p-5 text-white sm:p-6">

      {/* HEADER */}

      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.18em] text-cyan-400">
            <BrainCircuit size={18} />
            AUTOOPS INTELLIGENCE / ORCHESTRATION
          </p>

          <h2 className="mt-3 text-2xl font-bold">
            Multi-Agent Workflow
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Real workflow state and controlled
            AI execution through ASP.NET Core.
          </p>
        </div>

        <button
          type="button"
          onClick={() =>
            setRefreshKey((value) => value + 1)
          }
          disabled={running || loadingWorkflow}
          className="flex items-center gap-2 rounded-xl border border-cyan-400/30 px-4 py-2.5 text-sm text-cyan-200 disabled:opacity-50"
        >
          <RefreshCw size={17} />
          Refresh Workflow
        </button>
      </div>

      {/* INSPECTION SELECTOR */}

      <div>
        <label
          htmlFor="workflow-inspection"
          className="mb-2 block text-sm font-semibold"
        >
          Select Vehicle Inspection
        </label>

        <select
          id="workflow-inspection"
          value={selectedId}
          disabled={loadingInspections || running}
          onChange={(event) => {
            setSelectedId(event.target.value);
            setExecution(null);
            setError(null);
          }}
          className="w-full rounded-xl border border-cyan-400/30 bg-[#091A2B] px-4 py-3 text-sm text-white"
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
              {item.vehicleMake ?? "Unknown"}
              {" "}
              {item.vehicleModel ?? ""}
              {" — "}
              {item.damageArea ?? "Inspection"}
            </option>
          ))}
        </select>
      </div>

      {/* ERROR */}

      {error && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
        >
          <AlertCircle size={18} className="shrink-0" />
          {error}
        </div>
      )}

      {/* CURRENT STAGE */}

      {workflow && (
        <div className="rounded-xl border border-cyan-400/20 bg-[#091A2B] p-5">

          <div className="flex flex-wrap items-center justify-between gap-3">

            <div>
              <p className="text-xs font-bold uppercase tracking-wider text-slate-400">
                Current Workflow Stage
              </p>

              <h3 className="mt-2 text-2xl font-bold">
                {readable(workflow.currentStage)}
              </h3>
            </div>

            <span
              className={`rounded-full border px-3 py-1.5 text-xs font-semibold ${
                workflow.canRunAgent3
                  ? "border-emerald-400/30 bg-emerald-400/10 text-emerald-300"
                  : "border-amber-400/30 bg-amber-400/10 text-amber-300"
              }`}
            >
              {workflow.canRunAgent3
                ? "Estimation eligible"
                : "Estimation restricted"}
            </span>
          </div>

          <p className="mt-4 text-sm text-slate-400">
            Vehicle:{" "}
            <span className="font-semibold text-white">
              {workflow.registrationNumber}
            </span>
            {" · "}
            {workflow.inspectionStatus}
          </p>

          <p className="mt-3 flex items-center gap-2 text-sm text-slate-300">
            <Camera size={17} />
            {workflow.photographCount} photograph(s)
          </p>
        </div>
      )}

      {/* FOUR AGENTS */}

      <div className="grid gap-4 md:grid-cols-2">

        {agents.map((agent) => {
          const status =
            agent.run?.status ?? "NotStarted";

          const Icon = agent.Icon;

          return (
            <article
              key={agent.number}
              className="rounded-xl border border-white/10 bg-[#091A2B] p-5"
            >

              <div className="flex flex-wrap items-start justify-between gap-3">

                <div className="flex items-center gap-3">

                  <div className="rounded-xl bg-cyan-400/10 p-3 text-cyan-400">
                    <Icon size={21} />
                  </div>

                  <div>
                    <p className="text-xs font-bold text-cyan-400">
                      AGENT {agent.number}
                    </p>

                    <h4 className="mt-1 font-semibold">
                      {agent.title}
                    </h4>
                  </div>
                </div>

                <span
                  className={`rounded-full border px-3 py-1 text-xs ${statusClasses(
                    status
                  )}`}
                >
                  {readable(status)}
                </span>
              </div>

              <p className="mt-4 text-sm text-slate-400">
                {agent.description}
              </p>

              {agent.run && (
                <p className="mt-3 text-xs text-slate-500">
                  Last run:{" "}
                  {new Date(
                    agent.run.createdAtUtc
                  ).toLocaleString()}
                </p>
              )}
            </article>
          );
        })}

      </div>

      {/* ORCHESTRATION EXECUTION */}

      <div className="rounded-xl border border-cyan-400/20 bg-[#091A2B] p-5">

        <h3 className="flex items-center gap-2 text-lg font-bold">
          <Play size={19} className="text-cyan-400" />
          Initial Agent Orchestration
        </h3>

        <p className="mt-3 text-sm leading-6 text-slate-400">
          Run Agent 1 and Agent 2 in sequence.
          The backend prevents repeated analysis
          of unchanged evidence and stops at
          human-review or evidence gates.
        </p>

        <button
          type="button"
          disabled={!canAttemptInitial}
          onClick={() => void runInitialWorkflow()}
          className="mt-5 flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#061B2C] hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-40"
        >
          {running ? (
            <RefreshCw
              size={18}
              className="animate-spin"
            />
          ) : (
            <Play size={18} />
          )}

          {running
            ? "Executing AI Workflow..."
            : "Run / Resume Initial Analysis"}
        </button>

        {workflow?.photographCount === 0 && (
          <p className="mt-3 text-xs text-amber-300">
            Upload inspection photographs first.
          </p>
        )}

        {workflow &&
          workflow.photographCount > 3 && (
            <p className="mt-3 text-xs text-amber-300">
              Current execution supports a maximum
              of three photographs.
            </p>
          )}

        {running && (
          <p
            role="status"
            className="mt-3 text-sm text-cyan-300"
          >
            AutoOps is processing the workflow.
            Do not submit another run.
          </p>
        )}

        {/* EXECUTION RESULT */}

        {execution && (
          <div
            className={`mt-5 rounded-xl border p-4 ${
              execution.httpStatus === 200
                ? "border-emerald-400/30 bg-emerald-400/10"
                : isExpectedHold
                ? "border-amber-400/30 bg-amber-400/10"
                : "border-rose-400/30 bg-rose-400/10"
            }`}
          >
            <div className="flex items-center gap-2">

              {execution.httpStatus === 200 ? (
                <CheckCircle2
                  size={19}
                  className="text-emerald-300"
                />
              ) : (
                <AlertTriangle
                  size={19}
                  className="text-amber-300"
                />
              )}

              <p className="font-semibold">
                {readable(
                  execution.result.outcome ??
                    "Workflow Result"
                )}
              </p>
            </div>

            <p className="mt-3 text-sm leading-6 text-slate-200">
              {execution.result.message ??
                `HTTP ${execution.httpStatus}`}
            </p>

            <div className="mt-4 grid gap-2 text-xs text-slate-300 sm:grid-cols-2">

              <p>
                Vision:{" "}
                {execution.result.visionStatus ??
                  "Not started"}
              </p>

              <p>
                Triage:{" "}
                {execution.result.triageStatus ??
                  "Not started"}
              </p>

              {execution.result.visionRunId && (
                <p className="break-all">
                  Vision Run:{" "}
                  {execution.result.visionRunId}
                </p>
              )}

              {execution.result.triageRunId && (
                <p className="break-all">
                  Triage Run:{" "}
                  {execution.result.triageRunId}
                </p>
              )}

            </div>

            {outcome === "AlreadyAnalyzed" && (
              <p className="mt-4 text-sm text-amber-200">
                These photographs were already
                assessed. Add new supporting evidence
                before attempting reanalysis.
              </p>
            )}
          </div>
        )}

      </div>

      {/* NEXT REQUIRED ACTION */}

      {workflow && (
        <div className="rounded-xl border border-cyan-400/20 bg-cyan-400/5 p-5">

          <h3 className="flex items-center gap-2 font-bold text-cyan-200">
            <ArrowRight size={19} />
            Next Required Action
          </h3>

          <p className="mt-3 text-sm leading-7 text-slate-200">
            {workflow.nextAction}
          </p>

        </div>
      )}

      {/* HUMAN REVIEW */}

      {workflow && (
        <div className="rounded-xl border border-white/10 bg-[#091A2B] p-5">

          <h3 className="flex items-center gap-2 font-semibold">
            <FileCheck2
              size={19}
              className="text-cyan-400"
            />
            Human Review & Audit
          </h3>

          <p className="mt-3 text-sm text-slate-300">
            Latest decision:{" "}
            <strong>
              {workflow.latestHumanDecision ??
                "Not reviewed"}
            </strong>
          </p>

          <p className="mt-2 text-sm text-slate-400">
            Saved active estimate:{" "}
            {workflow.latestEstimateId ? "Yes" : "No"}
          </p>

        </div>
      )}

      {/* BLOCKING REASONS */}

      {workflow &&
        workflow.blockingReasons.length > 0 && (
          <div className="rounded-xl border border-amber-400/25 bg-amber-400/5 p-5">

            <h3 className="flex items-center gap-2 font-semibold text-amber-200">
              <AlertTriangle size={19} />
              Workflow Blockers (
              {workflow.blockingReasons.length})
            </h3>

            <ul className="mt-4 list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
              {workflow.blockingReasons.map(
                (reason, index) => (
                  <li key={`${index}-${reason}`}>
                    {reason}
                  </li>
                )
              )}
            </ul>

          </div>
        )}

      {/* SAFETY FOOTER */}

      {workflow && (
        <div className="flex flex-wrap gap-5 rounded-xl border border-white/10 bg-[#091A2B] p-4 text-sm text-slate-300">

          <p className="flex items-center gap-2">
            <ShieldCheck
              size={17}
              className="text-cyan-400"
            />
            Agent 3:{" "}
            {workflow.canRunAgent3
              ? "Eligible"
              : "Restricted"}
          </p>

          <p className="flex items-center gap-2">
            <Clock3
              size={17}
              className="text-cyan-400"
            />
            Scheduling:{" "}
            {workflow.canScheduleRepair
              ? "Available"
              : "Not authorized"}
          </p>

        </div>
      )}

      <p className="text-xs text-slate-500">
        Agent execution, approvals and restrictions
        are enforced by the backend. This screen
        cannot override inspection safety decisions.
      </p>

    </section>
  );
}
