
import {
  useCallback,
  useEffect,
  useState,
  type ChangeEvent,
  type FormEvent,
} from "react";

import {
  AlertTriangle,
  Bot,
  Camera,
  CarFront,
  CheckCircle2,
  ClipboardCheck,
  ImagePlus,
  LoaderCircle,
  RefreshCw,
  ShieldCheck,
  Sparkles,
} from "lucide-react";

// ============================================
// AUTOOPS — RENTAL CONDITION DASHBOARD
// ============================================

type Reservation = {
  id: string;
  vehicleName: string;
  registrationNumber: string;
  customerReference: string;
  status: string;
  startsAtUtc: string;
  endsAtUtc: string;
};

type ConditionPhoto = {
  id: string;
  stage: "Pickup" | "Return";
  contentType: string;
  fileSizeBytes: number;
  uploadedAtUtc: string;
  fileUrl: string;
};

type ComparisonFindings = {
  comparisonStatus: string;
  summary: string;
  potentialChanges: string[];
  evidenceLimitations: string[];
  recommendedAction: string;
};

type ConditionAssessment = {
  id: string;
  status: string;
  provider: string;
  modelName: string;
  promptVersion: string;
  createdAtUtc: string;
  evidenceIsCurrent: boolean;
  findings: ComparisonFindings | null;
};

type ConditionReview = {
  id: string;
  decision: string;
  notes: string;
  reviewedAtUtc: string;
  isCurrent: boolean;
};

type ConditionData = {
  reservationId: string;
  reservationStatus: string;
  vehicleName: string;
  registrationNumber: string;
  isDemo: boolean;
  photos: ConditionPhoto[];
  pickupCount: number;
  returnCount: number;
  latestAssessment: ConditionAssessment | null;
  latestReview: ConditionReview | null;
  requiresNewAssessment: boolean;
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

  const result: unknown = await response.json();

  if (!response.ok) {
    const error = result as ApiError;

    throw new Error(
      error.message ??
      error.title ??
      `HTTP ${response.status}`
    );
  }

  return result as T;
}

async function csrfToken(): Promise<string> {
  const result = await getJson<{
    requestToken: string;
  }>("/api/auth/csrf");

  return result.requestToken;
}

async function postJson<T>(
  url: string,
  body: object
): Promise<T> {
  const response = await fetch(url, {
    method: "POST",
    credentials: "include",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": await csrfToken(),
    },
    body: JSON.stringify(body),
  });

  const result: unknown = await response.json();

  if (!response.ok) {
    const error = result as ApiError;

    throw new Error(
      error.message ??
      error.title ??
      `HTTP ${response.status}`
    );
  }

  return result as T;
}

function displayDate(value: string): string {
  return new Date(value).toLocaleString("en-LK", {
    timeZone: "Asia/Colombo",
    year: "numeric",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

// ============================================
// STYLES
// ============================================

const panel =
  "rounded-2xl border border-cyan-400/15 bg-[#11253A]";

const field =
  "w-full rounded-xl border border-slate-600/60 " +
  "bg-[#091B2D] px-4 py-3 text-sm text-white " +
  "outline-none focus:border-cyan-400";

const primary =
  "inline-flex items-center justify-center gap-2 " +
  "rounded-xl bg-cyan-400 px-5 py-3 " +
  "text-sm font-bold text-[#071827] " +
  "hover:bg-cyan-300 disabled:opacity-50 " +
  "disabled:cursor-not-allowed";

// ============================================
// RENTAL CONDITION DASHBOARD
// ============================================

export default function RentalConditionDashboard() {
  const [reservations, setReservations] =
    useState<Reservation[]>([]);

  const [reservationId, setReservationId] =
    useState("");

  const [condition, setCondition] =
    useState<ConditionData | null>(null);

  const [loading, setLoading] =
    useState(true);

  const [working, setWorking] =
    useState(false);

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  const [allowExternalProcessing, setAllowExternalProcessing] =
    useState(false);

  const [reviewDecision, setReviewDecision] =
    useState("MoreEvidenceRequired");

  const [reviewNotes, setReviewNotes] =
    useState("");

  // ==========================================
  // LOAD RESERVATIONS
  // ==========================================

  const loadReservations = useCallback(async () => {
    try {
      const data = await getJson<Reservation[]>(
        "/api/rentals/reservations"
      );

      setReservations(data);

      setReservationId((previous) => {
        if (previous && data.some(
          (item) => item.id === previous
        )) {
          return previous;
        }

        return data[0]?.id ?? "";
      });
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to load reservations."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  // ==========================================
  // LOAD CONDITION RECORD
  // ==========================================

  const loadCondition = useCallback(
    async (id: string) => {
      if (!id) {
        setCondition(null);
        return;
      }

      try {
        const data = await getJson<ConditionData>(
          `/api/rentals/reservations/${id}/condition`
        );

        setCondition(data);
      } catch (err) {
        setCondition(null);

        setError(
          err instanceof Error
            ? err.message
            : "Unable to load condition evidence."
        );
      }
    },
    []
  );

  useEffect(() => {
    void loadReservations();
  }, [loadReservations]);

  useEffect(() => {
    setCondition(null);
    setError(null);
    setNotice(null);
    setAllowExternalProcessing(false);

    void loadCondition(reservationId);
  }, [reservationId, loadCondition]);

  // ==========================================
  // UPLOAD PHOTO
  // ==========================================

  async function uploadPhoto(
    stage: "Pickup" | "Return",
    event: ChangeEvent<HTMLInputElement>
  ) {
    const file = event.target.files?.[0];

    event.target.value = "";

    if (!file || !reservationId || working) {
      return;
    }

    if (
      !["image/jpeg", "image/png"].includes(file.type) ||
      file.size === 0 ||
      file.size > 2 * 1024 * 1024
    ) {
      setError(
        "Select a JPEG or PNG photo no larger than 2 MB."
      );
      return;
    }

    setWorking(true);
    setError(null);
    setNotice(null);

    try {
      const form = new FormData();

      form.append("stage", stage);
      form.append("photo", file);

      const response = await fetch(
        `/api/rentals/reservations/${reservationId}/condition/photos`,
        {
          method: "POST",
          credentials: "include",
          headers: {
            "X-CSRF-TOKEN": await csrfToken(),
          },
          body: form,
        }
      );

      const data = await response.json() as ApiError;

      if (!response.ok) {
        throw new Error(
          data.message ??
          `Upload failed: HTTP ${response.status}`
        );
      }

      setNotice(
        `${stage} photograph saved in private storage.`
      );

      await loadCondition(reservationId);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Photo upload failed."
      );
    } finally {
      setWorking(false);
    }
  }

  // ==========================================
  // RUN GEMINI COMPARISON
  // ==========================================

  async function comparePhotos() {
    if (!reservationId || working) {
      return;
    }

    if (!allowExternalProcessing) {
      setError(
        "Confirm that external AI processing of these photographs is authorized."
      );
      return;
    }

    setWorking(true);
    setError(null);
    setNotice(null);

    try {
      await postJson(
        `/api/rentals/reservations/${reservationId}/condition/compare`,
        {
          consentToExternalImageProcessing: true,
        }
      );

      setNotice(
        "Gemini comparison saved. Human review is required."
      );

      await loadCondition(reservationId);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "AI condition comparison failed."
      );
    } finally {
      setWorking(false);
    }
  }

  // ==========================================
  // HUMAN REVIEW
  // ==========================================

  async function submitReview(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    const assessment = condition?.latestAssessment;

    if (!assessment || !reservationId || working) {
      return;
    }

    setWorking(true);
    setError(null);
    setNotice(null);

    try {
      await postJson(
        `/api/rentals/reservations/${reservationId}/condition/reviews`,
        {
          assessmentId: assessment.id,
          decision: reviewDecision,
          notes: reviewNotes.trim(),
        }
      );

      setNotice(
        "Human condition review recorded successfully."
      );

      setReviewNotes("");

      await loadCondition(reservationId);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Unable to save human review."
      );
    } finally {
      setWorking(false);
    }
  }

  // ==========================================
  // RENDER PHOTO GROUP
  // ==========================================

  function photoGroup(
    stage: "Pickup" | "Return",
    title: string
  ) {
    const photos = (condition?.photos ?? [])
      .filter((item) => item.stage === stage);

    const isActive =
      condition?.reservationStatus === "Reserved";

    const canUpload =
      isActive &&
      photos.length < 2 &&
      !(stage === "Pickup" &&
        (condition?.returnCount ?? 0) > 0) &&
      !(stage === "Return" &&
        (condition?.pickupCount ?? 0) === 0);

    return (
      <div className={`${panel} p-5 md:p-6`}>
        <div className="flex items-start justify-between gap-3">
          <div>
            <h3 className="flex items-center gap-2 text-lg font-bold">
              <Camera
                size={20}
                className="text-cyan-300"
              />
              {title}
            </h3>

            <p className="mt-2 text-xs text-slate-400">
              {photos.length} / 2 photos uploaded
            </p>
          </div>

          <span className="rounded-full border border-slate-600 px-3 py-1 text-xs text-slate-300">
            {stage}
          </span>
        </div>

        <div className="mt-5 grid grid-cols-2 gap-3">
          {photos.map((photo) => (
            <div
              key={photo.id}
              className="overflow-hidden rounded-xl border border-slate-700 bg-[#091B2D]"
            >
              <img
                src={photo.fileUrl}
                alt={`${stage} vehicle condition evidence`}
                className="h-40 w-full object-cover"
              />

              <div className="p-3">
                <p className="text-xs text-slate-400">
                  {displayDate(photo.uploadedAtUtc)}
                </p>
              </div>
            </div>
          ))}
        </div>

        {photos.length === 0 && (
          <div className="mt-5 flex min-h-40 flex-col items-center justify-center rounded-xl border border-dashed border-slate-600 p-5 text-center">
            <Camera
              size={28}
              className="text-slate-500"
            />

            <p className="mt-3 text-sm text-slate-400">
              No {stage.toLowerCase()} photographs yet
            </p>
          </div>
        )}

        {canUpload && (
          <label
            className={
              "mt-5 flex cursor-pointer items-center " +
              "justify-center gap-2 rounded-xl " +
              "border border-cyan-400/30 px-4 py-3 " +
              "text-sm font-semibold text-cyan-300 " +
              "hover:bg-cyan-400/10"
            }
          >
            <ImagePlus size={18} />

            Upload {stage} Photo

            <input
              type="file"
              accept="image/jpeg,image/png"
              className="hidden"
              disabled={working}
              onChange={(event) => {
                void uploadPhoto(stage, event);
              }}
            />
          </label>
        )}

        <p className="mt-3 text-xs leading-5 text-slate-500">
          Maximum 2 MB per photo. JPEG or PNG.
          Evidence is stored privately and can be
          accessed only through authenticated APIs.
        </p>
      </div>
    );
  }

  const assessment = condition?.latestAssessment;

  const review = condition?.latestReview;

  const canCompare =
    condition?.reservationStatus === "Reserved" &&
    (condition.pickupCount ?? 0) > 0 &&
    (condition.returnCount ?? 0) > 0 &&
    condition.requiresNewAssessment;

  // ==========================================
  // MAIN UI
  // ==========================================

  return (
    <main className="min-h-screen bg-[#0B1625] px-4 py-8 text-white md:px-8">
      <div className="mx-auto max-w-[1400px] space-y-6">

        {/* HEADER */}

        <header className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <p className="flex items-center gap-2 text-xs font-bold uppercase tracking-[0.2em] text-cyan-400">
              <Sparkles size={17} />
              AutoOps Intelligence / Rental Inspection
            </p>

            <h1 className="mt-3 text-3xl font-bold">
              Rental Condition Intelligence
            </h1>

            <p className="mt-2 max-w-3xl text-sm leading-7 text-slate-400">
              Compare pickup and return vehicle evidence
              using Gemini, then record a human review.
              AI findings are advisory and never establish
              customer liability or automatic charges.
            </p>
          </div>

          <button
            type="button"
            onClick={() => {
              setError(null);
              setNotice(null);

              void loadReservations();

              if (reservationId) {
                void loadCondition(reservationId);
              }
            }}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200 hover:bg-cyan-400/10"
          >
            <RefreshCw size={17} />
            Refresh
          </button>
        </header>

        {/* STATUS MESSAGES */}

        {error && (
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-red-400/30 bg-red-400/10 p-4 text-sm text-red-200"
          >
            <AlertTriangle
              size={20}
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
              size={20}
              className="shrink-0"
            />

            {notice}
          </div>
        )}

        {/* RESERVATION SELECTOR */}

        <section className={`${panel} p-5 md:p-6`}>
          <h2 className="flex items-center gap-2 text-xl font-bold">
            <CarFront
              size={22}
              className="text-cyan-300"
            />
            Select a Rental Reservation
          </h2>

          <p className="mt-2 text-sm text-slate-400">
            Each condition inspection belongs to a
            real reservation in PostgreSQL.
          </p>

          <select
            className={`${field} mt-5`}
            value={reservationId}
            onChange={(event) =>
              setReservationId(event.target.value)
            }
            disabled={loading || working}
          >
            {reservations.length === 0 && (
              <option value="">
                No rental reservations found
              </option>
            )}

            {reservations.map((reservation) => (
              <option
                key={reservation.id}
                value={reservation.id}
              >
                {reservation.vehicleName}
                {" — "}
                {reservation.customerReference}
                {" — "}
                {reservation.status}
              </option>
            ))}
          </select>

          {condition && (
            <div className="mt-5 flex flex-wrap gap-3 text-xs">
              <span className="rounded-full border border-cyan-400/20 px-3 py-2 text-cyan-300">
                {condition.vehicleName}
              </span>

              <span className="rounded-full border border-slate-600 px-3 py-2 text-slate-300">
                {condition.registrationNumber}
              </span>

              {condition.isDemo && (
                <span className="rounded-full border border-amber-400/30 px-3 py-2 text-amber-300">
                  DEMO VEHICLE
                </span>
              )}
            </div>
          )}
        </section>

        {/* EVIDENCE COLLECTION */}

        {condition && (
          <>
            <div className="grid gap-5 lg:grid-cols-2">
              {photoGroup(
                "Pickup",
                "Pickup Condition"
              )}

              {photoGroup(
                "Return",
                "Return Condition"
              )}
            </div>

            {/* AI COMPARISON */}

            <section className={`${panel} p-5 md:p-6`}>
              <h2 className="flex items-center gap-2 text-xl font-bold">
                <Bot
                  size={22}
                  className="text-cyan-300"
                />
                AI Condition Comparison
              </h2>

              <p className="mt-3 text-sm leading-7 text-slate-400">
                Gemini will receive the uploaded pickup
                and return photographs, not customer
                booking references. Photographs may
                themselves contain identifying information.
              </p>

              <label className="mt-5 flex items-start gap-3 text-sm leading-6 text-slate-200">
                <input
                  type="checkbox"
                  checked={allowExternalProcessing}
                  onChange={(event) =>
                    setAllowExternalProcessing(
                      event.target.checked
                    )
                  }
                  className="mt-1 accent-cyan-400"
                />

                I confirm that external AI processing of
                these vehicle photographs is authorized,
                with appropriate notice and consent where
                required.
              </label>

              <div className="mt-5">
                <button
                  type="button"
                  onClick={() => {
                    void comparePhotos();
                  }}
                  disabled={
                    working ||
                    !canCompare ||
                    !allowExternalProcessing
                  }
                  className={primary}
                >
                  {working ? (
                    <LoaderCircle
                      size={18}
                      className="animate-spin"
                    />
                  ) : (
                    <Sparkles size={18} />
                  )}

                  Run Gemini Comparison
                </button>
              </div>

              {!canCompare && (
                <p className="mt-3 text-xs leading-6 text-amber-300">
                  Add both pickup and return evidence,
                  or review the existing saved assessment.
                  Repeated analysis of unchanged evidence
                  is prevented.
                </p>
              )}
            </section>

            {/* SAVED AI FINDINGS */}

            {assessment && (
              <section className={`${panel} p-5 md:p-6`}>
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <h2 className="flex items-center gap-2 text-xl font-bold">
                    <ClipboardCheck
                      size={21}
                      className="text-cyan-300"
                    />
                    Saved AI Assessment
                  </h2>

                  <span className="rounded-full border border-amber-400/25 px-3 py-1 text-xs text-amber-300">
                    {assessment.evidenceIsCurrent
                      ? assessment.status
                      : "Outdated Evidence"}
                  </span>
                </div>

                <p className="mt-3 text-xs text-slate-500">
                  {assessment.provider}
                  {" · "}
                  {assessment.modelName}
                  {" · "}
                  {displayDate(
                    assessment.createdAtUtc
                  )}
                </p>

                {assessment.findings && (
                  <div className="mt-5 space-y-5">
                    <div className="rounded-xl bg-[#091B2D] p-5">
                      <p className="text-sm font-semibold text-cyan-300">
                        {assessment.findings.comparisonStatus}
                      </p>

                      <p className="mt-3 text-sm leading-7 text-slate-200">
                        {assessment.findings.summary}
                      </p>
                    </div>

                    <div>
                      <h3 className="font-semibold">
                        Potential Visible Changes
                      </h3>

                      {assessment.findings.potentialChanges.length === 0 ? (
                        <p className="mt-2 text-sm text-slate-400">
                          No specific visible changes listed.
                        </p>
                      ) : (
                        <ul className="mt-3 list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                          {assessment.findings.potentialChanges.map(
                            (item, index) => (
                              <li key={index}>
                                {item}
                              </li>
                            )
                          )}
                        </ul>
                      )}
                    </div>

                    <div>
                      <h3 className="font-semibold">
                        Evidence Limitations
                      </h3>

                      <ul className="mt-3 list-disc space-y-2 pl-5 text-sm leading-6 text-slate-300">
                        {assessment.findings.evidenceLimitations.map(
                          (item, index) => (
                            <li key={index}>
                              {item}
                            </li>
                          )
                        )}
                      </ul>
                    </div>

                    <div className="rounded-xl border border-cyan-400/20 bg-cyan-400/5 p-4">
                      <p className="font-semibold text-cyan-300">
                        Recommended Next Action
                      </p>

                      <p className="mt-2 text-sm leading-6 text-slate-200">
                        {assessment.findings.recommendedAction}
                      </p>
                    </div>
                  </div>
                )}
              </section>
            )}

            {/* HUMAN REVIEW */}

            {assessment?.evidenceIsCurrent && (
              <section className={`${panel} p-5 md:p-6`}>
                <h2 className="flex items-center gap-2 text-xl font-bold">
                  <ShieldCheck
                    size={21}
                    className="text-cyan-300"
                  />
                  Human Review & Audit
                </h2>

                {review?.isCurrent && (
                  <div className="mt-5 rounded-xl border border-emerald-400/25 bg-emerald-400/5 p-4">
                    <p className="font-semibold text-emerald-300">
                      Latest Review: {review.decision}
                    </p>

                    <p className="mt-2 text-sm leading-6 text-slate-200">
                      {review.notes}
                    </p>

                    <p className="mt-2 text-xs text-slate-500">
                      {displayDate(review.reviewedAtUtc)}
                    </p>
                  </div>
                )}

                <p className="mt-4 text-sm leading-7 text-slate-400">
                  Authorized staff may record a decision.
                  This records evidence review only:
                  it cannot establish legal liability,
                  charge the customer, or close the rental.
                </p>

                <form
                  onSubmit={submitReview}
                  className="mt-5 space-y-4"
                >
                  <label className="block space-y-2 text-sm">
                    <span className="text-slate-300">
                      Review Decision
                    </span>

                    <select
                      className={field}
                      value={reviewDecision}
                      onChange={(event) =>
                        setReviewDecision(event.target.value)
                      }
                    >
                      <option value="MoreEvidenceRequired">
                        More Evidence Required
                      </option>

                      <option value="PossibleChangeRecorded">
                        Possible Visible Change Recorded
                      </option>

                      <option value="NoVisibleChangeConfirmed">
                        No Visible Change Confirmed by Staff
                      </option>
                    </select>
                  </label>

                  <label className="block space-y-2 text-sm">
                    <span className="text-slate-300">
                      Reviewer Notes
                    </span>

                    <textarea
                      className={field}
                      value={reviewNotes}
                      onChange={(event) =>
                        setReviewNotes(event.target.value)
                      }
                      rows={4}
                      minLength={10}
                      maxLength={1000}
                      required
                      placeholder="Describe what was personally verified and any unresolved concerns."
                    />
                  </label>

                  <button
                    type="submit"
                    disabled={
                      working ||
                      reviewNotes.trim().length < 10
                    }
                    className={primary}
                  >
                    Save Human Review
                  </button>
                </form>
              </section>
            )}
          </>
        )}

        {!condition && !loading && (
          <div className={`${panel} p-8 text-center`}>
            <Camera
              size={34}
              className="mx-auto text-cyan-400"
            />

            <p className="mt-4 text-sm text-slate-400">
              Select a rental reservation to inspect
              its pickup and return evidence.
            </p>
          </div>
        )}

        <footer className="py-5 text-center text-xs text-slate-500">
          AutoOps Intelligence · Rental Condition Intelligence ·
          Human-Controlled Vehicle Inspection
        </footer>
      </div>
    </main>
  );
}
