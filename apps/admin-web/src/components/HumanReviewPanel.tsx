
import { useEffect, useState, type FormEvent } from "react";

import {
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  ClipboardCheck,
  Clock3,
  RefreshCw,
  Send,
  ShieldCheck,
} from "lucide-react";

// ============================================
// TYPES
// ============================================

type HumanDecision =
  | "RequestMoreEvidence"
  | "Reject"
  | "Approve";

type HumanReview = {
  id: string;
  reviewedByUserId: string;
  decision: HumanDecision;
  reason: string;
  sourceVisionRunId: string | null;
  sourceTriageRunId: string | null;
  createdAtUtc: string;
};

type Props = {
  inspectionId: string;
  visionRunId: string | null;
  triageRunId: string | null;
  approvalBlocked: boolean;
  approvalBlockReason: string;
};

// ============================================
// API ERROR HANDLING
// ============================================

async function readError(response: Response): Promise<string> {
  try {
    const body: unknown = await response.json();

    if (
      body &&
      typeof body === "object" &&
      "message" in body
    ) {
      const message = (body as { message?: unknown }).message;

      if (typeof message === "string") {
        return message;
      }
    }
  } catch {
    // The server response may not be JSON.
  }

  return `Request failed (HTTP ${response.status}).`;
}

// ============================================
// DECISION LABELS
// ============================================

function decisionName(value: HumanDecision): string {
  switch (value) {
    case "RequestMoreEvidence":
      return "Request more evidence";

    case "Reject":
      return "Reject inspection";

    case "Approve":
      return "Approve inspection";
  }
}

function decisionColor(value: HumanDecision): string {
  switch (value) {
    case "RequestMoreEvidence":
      return "border-amber-400/25 bg-amber-400/10 text-amber-200";

    case "Reject":
      return "border-rose-400/25 bg-rose-400/10 text-rose-200";

    case "Approve":
      return "border-emerald-400/25 bg-emerald-400/10 text-emerald-200";
  }
}

// ============================================
// HUMAN REVIEW PANEL
// ============================================

export default function HumanReviewPanel({
  inspectionId,
  visionRunId,
  triageRunId,
  approvalBlocked,
  approvalBlockReason,
}: Props) {
  const [decision, setDecision] =
    useState<HumanDecision>("RequestMoreEvidence");

  const [reason, setReason] = useState("");

  const [history, setHistory] =
    useState<HumanReview[]>([]);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const [refreshKey, setRefreshKey] = useState(0);

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  // ==========================================
  // RESET FORM WHEN INSPECTION CHANGES
  // ==========================================

  useEffect(() => {
    setDecision("RequestMoreEvidence");
    setReason("");
    setNotice(null);
  }, [inspectionId]);

  // ==========================================
  // LOAD SAVED HUMAN REVIEW HISTORY
  // ==========================================

  useEffect(() => {
    const controller = new AbortController();

    setLoading(true);
    setHistory([]);
    setError(null);

    async function loadHistory() {
      try {
        const response = await fetch(
          `/api/inspections/${inspectionId}/reviews`,
          {
            credentials: "include",
            signal: controller.signal,
          }
        );

        if (!response.ok) {
          throw new Error(await readError(response));
        }

        const data: unknown = await response.json();

        if (!Array.isArray(data)) {
          throw new Error(
            "Invalid human review history response."
          );
        }

        if (!controller.signal.aborted) {
          setHistory(data as HumanReview[]);
        }
      } catch (cause) {
        if (!controller.signal.aborted) {
          setError(
            cause instanceof Error
              ? cause.message
              : "Unable to load human review history."
          );
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      }
    }

    if (inspectionId) {
      void loadHistory();
    } else {
      setLoading(false);
    }

    return () => controller.abort();
  }, [inspectionId, refreshKey]);

  // ==========================================
  // SUBMIT HUMAN REVIEW TO ASP.NET CORE
  // ==========================================

  async function submitReview(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (saving || !inspectionId) return;

    const cleanReason = reason.trim();

    setError(null);
    setNotice(null);

    if (
      cleanReason.length < 10 ||
      cleanReason.length > 2000
    ) {
      setError(
        "Review reason must contain 10 to 2000 characters."
      );
      return;
    }

    // Frontend safeguard.
    // Backend performs the authoritative check.

    if (decision === "Approve" && approvalBlocked) {
      setError(
        approvalBlockReason ||
        "Approval is blocked by unresolved evidence."
      );
      return;
    }

    const confirmed = window.confirm(
      `Confirm: ${decisionName(decision)}?\n\n` +
      "This records an audit entry and updates the official inspection status."
    );

    if (!confirmed) return;

    setSaving(true);

    try {
      // 1. Obtain CSRF token.

      const csrfResponse = await fetch(
        "/api/auth/csrf",
        {
          credentials: "include",
          cache: "no-store",
        }
      );

      if (!csrfResponse.ok) {
        throw new Error(await readError(csrfResponse));
      }

      const csrf: { requestToken?: string } =
        await csrfResponse.json();

      if (!csrf.requestToken) {
        throw new Error(
          "Backend did not provide a CSRF token."
        );
      }

      // 2. Submit real human decision.
      // Reviewer identity comes from the backend session.

      const response = await fetch(
        `/api/inspections/${inspectionId}/reviews`,
        {
          method: "POST",
          credentials: "include",
          headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": csrf.requestToken,
          },
          body: JSON.stringify({
            decision,
            reason: cleanReason,
            sourceVisionRunId: visionRunId,
            sourceTriageRunId: triageRunId,
          }),
        }
      );

      if (!response.ok) {
        throw new Error(await readError(response));
      }

      const result: {
        inspectionStatus?: string;
      } = await response.json();

      setNotice(
        `Human review recorded. Inspection status: ${
          result.inspectionStatus ?? "updated"
        }.`
      );

      // Clear input but preserve chosen inspection.

      setReason("");

      // Reload real audit history from PostgreSQL.

      setRefreshKey((value) => value + 1);
    } catch (cause) {
      setError(
        cause instanceof Error
          ? cause.message
          : "Human review could not be saved."
      );
    } finally {
      setSaving(false);
    }
  }

  // ==========================================
  // USER INTERFACE
  // ==========================================

  return (
    <section className="rounded-2xl border border-cyan-400/20 bg-[#10253A] p-5 text-white sm:p-6">

      {/* HEADER */}

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.18em] text-cyan-400">
            <ShieldCheck size={18} />
            Human-in-the-Loop / Decision Control
          </p>

          <h2 className="mt-3 text-xl font-bold">
            Human Review & Audit
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Record an authorized decision with a mandatory explanation.
          </p>
        </div>

        <button
          type="button"
          onClick={() =>
            setRefreshKey((value) => value + 1)
          }
          disabled={saving || loading || !inspectionId}
          className="flex items-center gap-2 rounded-xl border border-white/20 px-4 py-2 text-sm text-cyan-200 hover:bg-white/5 disabled:opacity-50"
        >
          <RefreshCw
            size={16}
            className={loading ? "animate-spin" : ""}
          />
          Refresh History
        </button>
      </div>

      {/* APPROVAL SAFETY WARNING */}

      <div className="mt-5 flex items-start gap-3 rounded-xl border border-amber-400/25 bg-amber-400/10 p-4 text-sm text-amber-100">
        <AlertTriangle
          size={19}
          className="mt-0.5 shrink-0"
        />

        <div>
          <p className="font-semibold">
            {approvalBlocked
              ? "Approval Currently Blocked"
              : "Approval Requires Human Verification"}
          </p>

          <p className="mt-1 text-amber-100/80">
            {approvalBlocked
              ? approvalBlockReason
              : "The backend checks AI results and evidence freshness before accepting approval. AI output is not a safety certification."}
          </p>
        </div>
      </div>

      {/* HUMAN REVIEW FORM */}

      <form
        onSubmit={(event) => void submitReview(event)}
        className="mt-5 space-y-4"
      >
        {/* DECISION */}

        <div>
          <label
            htmlFor="human-decision"
            className="mb-2 block text-sm font-semibold"
          >
            Human Decision
          </label>

          <select
            id="human-decision"
            value={decision}
            onChange={(event) =>
              setDecision(
                event.target.value as HumanDecision
              )
            }
            disabled={saving || !inspectionId}
            className="w-full rounded-xl border border-slate-600 bg-[#091A2B] px-4 py-3 text-sm text-white outline-none focus:border-cyan-400 disabled:opacity-50"
          >
            <option value="RequestMoreEvidence">
              Request More Evidence
            </option>

            <option value="Reject">
              Reject Inspection
            </option>

            <option
              value="Approve"
              disabled={approvalBlocked}
            >
              Approve Inspection
            </option>
          </select>
        </div>

        {/* MANDATORY REASON */}

        <div>
          <label
            htmlFor="human-reason"
            className="mb-2 block text-sm font-semibold"
          >
            Reason (Required)
          </label>

          <textarea
            id="human-reason"
            rows={4}
            maxLength={2000}
            required
            value={reason}
            onChange={(event) =>
              setReason(event.target.value)
            }
            disabled={saving || !inspectionId}
            placeholder="Explain the evidence reviewed, discrepancies identified, and any next steps..."
            className="w-full resize-y rounded-xl border border-slate-600 bg-[#091A2B] px-4 py-3 text-sm leading-6 text-white outline-none placeholder:text-slate-500 focus:border-cyan-400 disabled:opacity-50"
          />

          <p className="mt-1 text-right text-xs text-slate-400">
            {reason.length}/2000 characters · Minimum 10
          </p>
        </div>

        {/* ERROR */}

        {error && (
          <p
            role="alert"
            className="flex items-start gap-2 rounded-xl border border-rose-400/30 bg-rose-400/10 p-3 text-sm text-rose-200"
          >
            <AlertCircle size={18} className="shrink-0" />
            {error}
          </p>
        )}

        {/* SUCCESS */}

        {notice && (
          <p
            role="status"
            className="flex items-start gap-2 rounded-xl border border-emerald-400/30 bg-emerald-400/10 p-3 text-sm text-emerald-200"
          >
            <CheckCircle2 size={18} className="shrink-0" />
            {notice}
          </p>
        )}

        {/* SUBMIT BUTTON */}

        <button
          type="submit"
          disabled={
            saving ||
            !inspectionId ||
            reason.trim().length < 10 ||
            (decision === "Approve" && approvalBlocked)
          }
          className="flex items-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#061B2C] hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-50"
        >
          {saving ? (
            <RefreshCw
              size={17}
              className="animate-spin"
            />
          ) : (
            <Send size={17} />
          )}

          {saving
            ? "Saving Review..."
            : "Record Human Decision"}
        </button>
      </form>

      {/* HUMAN REVIEW AUDIT HISTORY */}

      <div className="mt-8 border-t border-white/10 pt-5">
        <h3 className="flex items-center gap-2 text-base font-bold">
          <ClipboardCheck
            size={19}
            className="text-cyan-400"
          />

          Human Review History
        </h3>

        <p className="mt-1 text-xs text-slate-400">
          Real decisions saved against the selected inspection.
        </p>

        {loading ? (
          <p className="mt-4 flex items-center gap-2 text-sm text-slate-400">
            <RefreshCw
              size={16}
              className="animate-spin"
            />
            Loading audit history...
          </p>
        ) : history.length === 0 ? (
          <p className="mt-4 rounded-xl border border-dashed border-white/15 p-5 text-sm text-slate-400">
            No human review decisions recorded for this inspection.
          </p>
        ) : (
          <div className="mt-4 space-y-3">
            {history.map((item) => (
              <article
                key={item.id}
                className="rounded-xl border border-white/10 bg-[#091B2C] p-4"
              >
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <span
                    className={`rounded-full border px-3 py-1 text-xs font-semibold ${decisionColor(
                      item.decision
                    )}`}
                  >
                    {decisionName(item.decision)}
                  </span>

                  <span className="flex items-center gap-1 text-xs text-slate-400">
                    <Clock3 size={14} />

                    {new Date(
                      item.createdAtUtc
                    ).toLocaleString()}
                  </span>
                </div>

                <p className="mt-3 text-sm leading-6 text-slate-200">
                  {item.reason}
                </p>

                <p
                  className="mt-3 break-all text-xs text-slate-500"
                  title={item.reviewedByUserId}
                >
                  Reviewer ID: {item.reviewedByUserId}
                  {" · "}
                  Vision: {item.sourceVisionRunId?.slice(0, 8) ?? "None"}
                  {" · "}
                  Triage: {item.sourceTriageRunId?.slice(0, 8) ?? "None"}
                </p>
              </article>
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
