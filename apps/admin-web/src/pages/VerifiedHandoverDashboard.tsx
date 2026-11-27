
import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type FormEvent,
} from "react";

import {
  AlertTriangle,
  Camera,
  CameraOff,
  CarFront,
  CheckCircle2,
  ClipboardCheck,
  LoaderCircle,
  RefreshCw,
  ShieldCheck,
} from "lucide-react";

// ============================================
// VEHICLE HANDOVER — TYPES
// ============================================

type Stage = "Pickup" | "Return";

const VIEWS = [
  {
    key: "Front",
    name: "Front",
    help: "Show the whole front, bumper and headlights.",
  },
  {
    key: "FrontLeft",
    name: "Front left",
    help: "Show the front-left corner and nearby bodywork.",
  },
  {
    key: "Left",
    name: "Left side",
    help: "Show the doors, windows and left-side panels.",
  },
  {
    key: "RearLeft",
    name: "Rear left",
    help: "Show the rear-left corner and bumper edge.",
  },
  {
    key: "Rear",
    name: "Rear",
    help: "Show the whole rear, bumper and tail lights.",
  },
  {
    key: "RearRight",
    name: "Rear right",
    help: "Show the rear-right corner and bumper edge.",
  },
  {
    key: "Right",
    name: "Right side",
    help: "Show the doors, windows and right-side panels.",
  },
  {
    key: "FrontRight",
    name: "Front right",
    help: "Show the front-right corner and nearby bodywork.",
  },
  {
    key: "Interior",
    name: "Interior",
    help: "Show the dashboard, seats and main cabin.",
  },
  {
    key: "Odometer",
    name: "Mileage",
    help: "Show the mileage display clearly.",
  },
] as const;

type ViewKey = (typeof VIEWS)[number]["key"];

type Booking = {
  id: string;
  vehicleName: string;
  registrationNumber: string;
  customerReference: string;
  status: string;
};

type HandoverPhoto = {
  id: string;
  view: ViewKey;
  capturedAtUtc: string;
  photoUrl: string;
};

type HandoverSession = {
  id: string;
  stage: Stage;
  progress: "InProgress" | "StaffRecorded";
  completedAtUtc: string | null;
  completedViewCount: number;
  photos: HandoverPhoto[];
  conditionNotes: string | null;
  odometerReading: number | null;
  fuelLevelPercent: number | null;
};

type HandoverData = {
  reservationId: string;
  vehicleName: string;
  registrationNumber: string;
  customerReference: string;
  isDemo: boolean;
  bookingStatus: string;
  sessions: HandoverSession[];
};

type ErrorPayload = {
  message?: string;
  title?: string;
};

// ============================================
// HTTP HELPERS
// ============================================

async function requestJson<T>(
  url: string,
  options: RequestInit = {}
): Promise<T> {
  const response = await fetch(url, {
    credentials: "include",
    cache: "no-store",
    ...options,
  });

  const raw = await response.text();

  let data: unknown = null;

  try {
    data = raw ? JSON.parse(raw) : null;
  } catch {
    throw new Error(
      "We couldn't read the response. Please try again."
    );
  }

  if (!response.ok) {
    const error = data as ErrorPayload | null;

    throw new Error(
      error?.message ??
      error?.title ??
      "We couldn't complete your request."
    );
  }

  return data as T;
}

async function sendPost<T>(
  url: string,
  data: object
): Promise<T> {
  const { requestToken } = await requestJson<{
    requestToken: string;
  }>("/api/auth/csrf");

  return requestJson<T>(url, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": requestToken,
    },
    body: JSON.stringify(data),
  });
}

async function getCsrf(): Promise<string> {
  const response = await requestJson<{
    requestToken: string;
  }>("/api/auth/csrf");

  return response.requestToken;
}

// ============================================
// UI STYLES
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
  "transition hover:bg-cyan-300 " +
  "disabled:cursor-not-allowed disabled:opacity-50";

// ============================================
// MAIN COMPONENT
// ============================================

export default function VerifiedHandoverDashboard() {
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [reservationId, setReservationId] = useState("");
  const [stage, setStage] = useState<Stage>("Pickup");

  const [data, setData] =
    useState<HandoverData | null>(null);

  const [selectedView, setSelectedView] =
    useState<ViewKey>("Front");

  const [cameraOpen, setCameraOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);

  const [error, setError] =
    useState<string | null>(null);

  const [notice, setNotice] =
    useState<string | null>(null);

  const [mileage, setMileage] = useState("");
  const [fuelLevel, setFuelLevel] = useState("100");
  const [conditionNotes, setConditionNotes] =
    useState("");

  const [registrationChecked, setRegistrationChecked] =
    useState(false);

  const [coverageChecked, setCoverageChecked] =
    useState(false);

  const [physicalChecked, setPhysicalChecked] =
    useState(false);

  const videoRef = useRef<HTMLVideoElement | null>(null);
  const streamRef = useRef<MediaStream | null>(null);

  // ==========================================
  // STOP CAMERA
  // ==========================================

  function stopCamera() {
    const stream = streamRef.current;

    stream?.getTracks().forEach((track) => track.stop());
    streamRef.current = null;

    if (videoRef.current) {
      videoRef.current.srcObject = null;
    }

    setCameraOpen(false);
  }

  useEffect(() => {
    return () => {
      streamRef.current?.getTracks()
        .forEach((track) => track.stop());
    };
  }, []);

  // ==========================================
  // LOAD BOOKINGS
  // ==========================================

  const loadBookings = useCallback(async () => {
    try {
      const result = await requestJson<Booking[]>(
        "/api/rentals/reservations"
      );

      setBookings(result);

      setReservationId((current) => {
        if (current && result.some(
          (x) => x.id === current
        )) {
          return current;
        }

        return result[0]?.id ?? "";
      });
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "We couldn't load your bookings."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  const loadHandover = useCallback(
    async (id: string) => {
      if (!id) {
        setData(null);
        return;
      }

      try {
        const result = await requestJson<HandoverData>(
          `/api/rentals/reservations/${id}/handover`
        );

        setData(result);
      } catch (err) {
        setError(
          err instanceof Error
            ? err.message
            : "We couldn't load the inspection."
        );
      }
    },
    []
  );

  useEffect(() => {
    void loadBookings();
  }, [loadBookings]);

  useEffect(() => {
    setData(null);
    setNotice(null);
    setError(null);

    if (reservationId) {
      void loadHandover(reservationId);
    }
  }, [reservationId, loadHandover]);

  // ==========================================
  // SELECTED SESSION
  // ==========================================

  const currentSession = data?.sessions.find(
    (x) => x.stage === stage
  );

  const pickupComplete = data?.sessions.some(
    (x) =>
      x.stage === "Pickup" &&
      x.progress === "StaffRecorded"
  ) ?? false;

  const completed = new Set(
    currentSession?.photos.map((x) => x.view) ?? []
  );

  const remaining = VIEWS.filter(
    (x) => !completed.has(x.key)
  );

  const allPhotosSaved =
    currentSession != null && remaining.length === 0;

  // ==========================================
  // START INSPECTION
  // ==========================================

  async function startInspection() {
    if (!reservationId || busy) return;

    setBusy(true);
    setError(null);
    setNotice(null);

    try {
      await sendPost(
        `/api/rentals/reservations/${reservationId}` +
        `/handover/${stage}/start`,
        {}
      );

      await loadHandover(reservationId);

      setNotice(
        "Inspection started. Follow the photo checklist."
      );
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "We couldn't start the inspection."
      );
    } finally {
      setBusy(false);
    }
  }

  // ==========================================
  // OPEN CAMERA
  // ==========================================

  async function openCamera() {
    setError(null);

    try {
      if (!navigator.mediaDevices?.getUserMedia) {
        throw new Error(
          "Camera access isn't available here. Open the secure website on a device with a camera."
        );
      }

      stopCamera();

      const stream =
        await navigator.mediaDevices.getUserMedia({
          audio: false,
          video: {
            facingMode: { ideal: "environment" },
            width: { ideal: 1280 },
            height: { ideal: 720 },
          },
        });

      streamRef.current = stream;

      if (videoRef.current) {
        videoRef.current.srcObject = stream;
        await videoRef.current.play();
      }

      setCameraOpen(true);
    } catch {
      stopCamera();
      setError(
        "We couldn't open the camera. Check camera permissions and try again."
      );
    }
  }

  // ==========================================
  // CAPTURE LIVE CAMERA PHOTO
  // ==========================================

  async function capturePhoto() {
    const video = videoRef.current;

    if (
      !video ||
      !cameraOpen ||
      !currentSession ||
      !streamRef.current ||
      busy
    ) {
      return;
    }

    if (
      video.videoWidth === 0 ||
      video.videoHeight === 0
    ) {
      setError(
        "The camera is still starting. Please try again."
      );
      return;
    }

    setBusy(true);
    setError(null);
    setNotice(null);

    try {
      const canvas = document.createElement("canvas");

      const scale = Math.min(
        1,
        1280 / video.videoWidth
      );

      canvas.width = Math.max(
        1,
        Math.floor(video.videoWidth * scale)
      );

      canvas.height = Math.max(
        1,
        Math.floor(video.videoHeight * scale)
      );

      const context = canvas.getContext("2d");

      if (!context) {
        throw new Error(
          "We couldn't capture the picture."
        );
      }

      context.drawImage(
        video,
        0,
        0,
        canvas.width,
        canvas.height
      );

      const blob = await new Promise<Blob>(
        (resolve, reject) => {
          canvas.toBlob(
            (result) => {
              if (result) {
                resolve(result);
              } else {
                reject(new Error(
                  "We couldn't save this picture."
                ));
              }
            },
            "image/jpeg",
            0.86
          );
        }
      );

      if (
        blob.size < 10000 ||
        blob.size > 2 * 1024 * 1024
      ) {
        throw new Error(
          "Please move closer, improve the lighting, and take the picture again."
        );
      }

      const challenge = await sendPost<{
        captureToken: string;
      }>(
        `/api/rentals/handover/sessions/` +
        `${currentSession.id}/challenge`,
        { view: selectedView }
      );

      const form = new FormData();

      form.append("view", selectedView);

      form.append(
        "captureToken",
        challenge.captureToken
      );

      form.append(
        "photo",
        new File(
          [blob],
          `${selectedView}.jpg`,
          { type: "image/jpeg" }
        )
      );

      const response = await fetch(
        `/api/rentals/handover/sessions/` +
        `${currentSession.id}/photos`,
        {
          method: "POST",
          credentials: "include",
          headers: {
            "X-CSRF-TOKEN": await getCsrf(),
          },
          body: form,
        }
      );

      const result = await response.json() as {
        message?: string;
      };

      if (!response.ok) {
        throw new Error(
          result.message ??
          "We couldn't save this picture."
        );
      }

      await loadHandover(reservationId);

      const next = VIEWS.find(
        (x) =>
          x.key !== selectedView &&
          !completed.has(x.key)
      );

      if (next) {
        setSelectedView(next.key);
      }

      setNotice(
        "Photo saved. Check the next required view."
      );
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Photo capture failed."
      );
    } finally {
      setBusy(false);
    }
  }

  // ==========================================
  // STAFF COMPLETION
  // ==========================================

  async function completeHandover(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (!currentSession || busy) return;

    setBusy(true);
    setError(null);
    setNotice(null);

    try {
      const result = await sendPost<{
        message: string;
      }>(
        `/api/rentals/handover/sessions/` +
        `${currentSession.id}/complete`,
        {
          odometerReading: Number(mileage),
          fuelLevelPercent: Number(fuelLevel),
          conditionNotes: conditionNotes.trim(),
          registrationConfirmed: registrationChecked,
          coverageConfirmed: coverageChecked,
          physicalChecksConfirmed: physicalChecked,
        }
      );

      stopCamera();

      await loadHandover(reservationId);

      setNotice(result.message);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "We couldn't complete the handover."
      );
    } finally {
      setBusy(false);
    }
  }

  // ==========================================
  // SELECT VIEW
  // ==========================================

  function chooseView(view: ViewKey) {
    if (completed.has(view)) return;

    setSelectedView(view);
    setError(null);
  }

  const selectedInstruction =
    VIEWS.find((x) => x.key === selectedView);

  // ==========================================
  // RENDER
  // ==========================================

  return (
    <main className="min-h-screen bg-[#0B1625] px-4 py-8 text-white md:px-8">
      <div className="mx-auto max-w-[1400px] space-y-6">

        <header className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <p className="text-xs font-bold uppercase tracking-[0.18em] text-cyan-300">
              AutoOps Intelligence
            </p>

            <h1 className="mt-3 text-3xl font-bold">
              Vehicle Pickup & Return
            </h1>

            <p className="mt-2 max-w-3xl text-sm leading-7 text-slate-400">
              Our team records your vehicle's condition
              using a guided photo inspection. Every
              required view must be checked before the
              handover can be completed.
            </p>
          </div>

          <button
            type="button"
            onClick={() => {
              setError(null);
              void loadBookings();

              if (reservationId) {
                void loadHandover(reservationId);
              }
            }}
            className="flex items-center gap-2 rounded-xl border border-cyan-400/25 px-4 py-3 text-sm text-cyan-200"
          >
            <RefreshCw size={17} />
            Refresh
          </button>
        </header>

        {error && (
          <div
            role="alert"
            className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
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

        {/* BOOKING SELECTION */}

        <section className={`${panel} p-5 md:p-6`}>
          <h2 className="flex items-center gap-2 text-xl font-bold">
            <CarFront className="text-cyan-300" size={21}/>
            Select a Vehicle Booking
          </h2>

          <select
            className={`${field} mt-5`}
            value={reservationId}
            disabled={loading || busy}
            onChange={(event) => {
              stopCamera();
              setStage("Pickup");
              setSelectedView("Front");
              setReservationId(event.target.value);
            }}
          >
            {bookings.length === 0 && (
              <option value="">
                No vehicle bookings found
              </option>
            )}

            {bookings.map((booking) => (
              <option key={booking.id} value={booking.id}>
                {booking.vehicleName}
                {" — "}
                {booking.customerReference}
                {" — "}
                {booking.status}
              </option>
            ))}
          </select>

          {data && (
            <div className="mt-4 flex flex-wrap gap-3 text-xs">
              <span className="rounded-full border border-cyan-400/25 px-3 py-2 text-cyan-300">
                {data.vehicleName}
              </span>

              <span className="rounded-full border border-slate-600 px-3 py-2">
                {data.registrationNumber}
              </span>

              {data.isDemo && (
                <span className="rounded-full border border-amber-400/30 px-3 py-2 text-amber-300">
                  Demonstration Vehicle
                </span>
              )}
            </div>
          )}
        </section>

        {/* STAGE TABS */}

        {data && (
          <>
            <div className="grid grid-cols-2 gap-3">
              {(["Pickup", "Return"] as Stage[]).map(
                (item) => {
                  const session = data.sessions.find(
                    (x) => x.stage === item
                  );

                  const active = stage === item;

                  return (
                    <button
                      key={item}
                      type="button"
                      onClick={() => {
                        stopCamera();
                        setStage(item);
                        setSelectedView("Front");
                        setError(null);
                        setNotice(null);
                      }}
                      className={
                        "rounded-xl border p-4 text-left transition " +
                        (active
                          ? "border-cyan-400 bg-cyan-400/10"
                          : "border-slate-700 bg-[#11253A]")
                      }
                    >
                      <p className="font-bold">
                        Vehicle {item}
                      </p>

                      <p className="mt-2 text-xs text-slate-400">
                        {session?.progress === "StaffRecorded"
                          ? "Staff inspection recorded"
                          : session
                            ? `${session.completedViewCount} of 10 photos`
                            : "Not started"}
                      </p>
                    </button>
                  );
                }
              )}
            </div>

            {!currentSession && (
              <section className={`${panel} p-7`}>
                <h2 className="text-xl font-bold">
                  Start {stage} Inspection
                </h2>

                <p className="mt-3 text-sm leading-7 text-slate-400">
                  An authorized team member will take the
                  required vehicle photographs and record
                  the vehicle's condition.
                </p>

                {stage === "Return" && !pickupComplete && (
                  <p className="mt-4 text-sm text-amber-300">
                    Please complete the pickup inspection
                    before starting the return inspection.
                  </p>
                )}

                <button
                  type="button"
                  onClick={() => void startInspection()}
                  disabled={
                    busy ||
                    (stage === "Return" && !pickupComplete) ||
                    data.bookingStatus !== "Reserved"
                  }
                  className={`${primary} mt-5`}
                >
                  Start Inspection
                </button>
              </section>
            )}

            {currentSession && (
              <>
                {/* PROGRESS AND PHOTO CHECKLIST */}

                <section className={`${panel} p-5 md:p-6`}>
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <h2 className="flex items-center gap-2 text-xl font-bold">
                      <ClipboardCheck
                        size={22}
                        className="text-cyan-300"
                      />
                      Vehicle Photo Checklist
                    </h2>

                    <span className="text-sm font-bold text-cyan-300">
                      {completed.size} / {VIEWS.length} completed
                    </span>
                  </div>

                  <p className="mt-3 text-sm leading-7 text-slate-400">
                    Select each vehicle view and take a
                    clear, well-lit picture. Include the
                    whole requested area in the frame.
                  </p>

                  <div className="mt-6 h-2 overflow-hidden rounded-full bg-[#091B2D]">
                    <div
                      className="h-full rounded-full bg-cyan-400 transition-all"
                      style={{
                        width: `${
                          completed.size / VIEWS.length * 100
                        }%`,
                      }}
                    />
                  </div>

                  <div className="mt-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
                    {VIEWS.map((view, index) => {
                      const saved = completed.has(view.key);
                      const selected =
                        selectedView === view.key;

                      return (
                        <button
                          key={view.key}
                          type="button"
                          disabled={
                            saved ||
                            currentSession.progress ===
                              "StaffRecorded"
                          }
                          onClick={() => chooseView(view.key)}
                          className={
                            "rounded-xl border p-4 text-left transition " +
                            (saved
                              ? "border-emerald-400/30 bg-emerald-400/10"
                              : selected
                                ? "border-cyan-400 bg-cyan-400/10"
                                : "border-slate-700 bg-[#091B2D]")
                          }
                        >
                          <div className="flex items-center justify-between">
                            <span className="text-xs text-slate-400">
                              View {index + 1}
                            </span>

                            {saved ? (
                              <CheckCircle2
                                size={18}
                                className="text-emerald-300"
                              />
                            ) : (
                              <Camera
                                size={17}
                                className="text-cyan-300"
                              />
                            )}
                          </div>

                          <p className="mt-3 text-sm font-semibold">
                            {view.name}
                          </p>

                          <p className="mt-2 text-xs text-slate-400">
                            {saved
                              ? "Saved"
                              : "Photo needed"}
                          </p>
                        </button>
                      );
                    })}
                  </div>
                </section>

                {/* LIVE CAMERA */}

                {currentSession.progress === "InProgress" && (
                  <section className={`${panel} p-5 md:p-6`}>
                    <h2 className="flex items-center gap-2 text-xl font-bold">
                      <Camera
                        className="text-cyan-300"
                        size={21}
                      />
                      Take Vehicle Photo
                    </h2>

                    <div className="mt-5 rounded-xl border border-cyan-400/25 bg-[#091B2D] p-5">
                      <p className="font-bold text-cyan-300">
                        {selectedInstruction?.name}
                      </p>

                      <p className="mt-2 text-sm leading-7 text-slate-300">
                        {selectedInstruction?.help}
                      </p>
                    </div>

                    <div className="mt-5 overflow-hidden rounded-xl border border-slate-700 bg-black">
                      <video
                        ref={videoRef}
                        autoPlay
                        muted
                        playsInline
                        className={
                          "aspect-video w-full object-contain " +
                          (cameraOpen ? "" : "hidden")
                        }
                      />

                      {!cameraOpen && (
                        <div className="flex aspect-video flex-col items-center justify-center gap-3">
                          <CameraOff
                            size={36}
                            className="text-slate-500"
                          />

                          <p className="text-sm text-slate-400">
                            Open the camera to take a photo.
                          </p>
                        </div>
                      )}
                    </div>

                    <div className="mt-5 flex flex-wrap gap-3">
                      {!cameraOpen ? (
                        <button
                          type="button"
                          onClick={() => void openCamera()}
                          className={primary}
                        >
                          <Camera size={18}/>
                          Open Camera
                        </button>
                      ) : (
                        <>
                          <button
                            type="button"
                            onClick={() => void capturePhoto()}
                            disabled={
                              busy ||
                              completed.has(selectedView)
                            }
                            className={primary}
                          >
                            {busy ? (
                              <LoaderCircle
                                size={18}
                                className="animate-spin"
                              />
                            ) : (
                              <Camera size={18}/>
                            )}
                            Take & Save Photo
                          </button>

                          <button
                            type="button"
                            onClick={stopCamera}
                            className="rounded-xl border border-slate-600 px-5 py-3 text-sm"
                          >
                            Close Camera
                          </button>
                        </>
                      )}
                    </div>

                    <p className="mt-4 text-xs leading-6 text-slate-400">
                      Take the photograph directly through
                      the camera. Make sure the vehicle is
                      visible and the picture is clear.
                    </p>
                  </section>
                )}

                {/* SAVED PHOTOGRAPHS */}

                {currentSession.photos.length > 0 && (
                  <section className={`${panel} p-5 md:p-6`}>
                    <h2 className="text-xl font-bold">
                      Saved Vehicle Photos
                    </h2>

                    <div className="mt-5 grid grid-cols-2 gap-3 md:grid-cols-5">
                      {currentSession.photos.map((photo) => (
                        <div
                          key={photo.id}
                          className="overflow-hidden rounded-xl border border-slate-700 bg-[#091B2D]"
                        >
                          <img
                            src={photo.photoUrl}
                            alt={`${photo.view} vehicle view`}
                            className="aspect-[4/3] w-full object-cover"
                          />

                          <p className="p-3 text-xs text-slate-300">
                            {VIEWS.find(
                              (x) => x.key === photo.view
                            )?.name ?? photo.view}
                          </p>
                        </div>
                      ))}
                    </div>
                  </section>
                )}

                {/* COMPLETION FORM */}

                {currentSession.progress === "InProgress" &&
                  allPhotosSaved && (
                    <section className={`${panel} p-5 md:p-6`}>
                      <h2 className="flex items-center gap-2 text-xl font-bold">
                        <ShieldCheck
                          className="text-cyan-300"
                          size={22}
                        />
                        Complete Staff Inspection
                      </h2>

                      <p className="mt-3 text-sm leading-7 text-slate-400">
                        All photographs have been saved.
                        Check the vehicle in person before
                        completing this record.
                      </p>

                      <form
                        onSubmit={completeHandover}
                        className="mt-6 space-y-5"
                      >
                        <div className="grid gap-4 md:grid-cols-2">
                          <label className="space-y-2 text-sm">
                            <span>Mileage reading</span>

                            <input
                              type="number"
                              min="0"
                              max="2000000"
                              step="1"
                              required
                              className={field}
                              value={mileage}
                              onChange={(event) =>
                                setMileage(event.target.value)
                              }
                              placeholder="Enter current mileage"
                            />
                          </label>

                          <label className="space-y-2 text-sm">
                            <span>Fuel level (%)</span>

                            <input
                              type="number"
                              min="0"
                              max="100"
                              step="1"
                              required
                              className={field}
                              value={fuelLevel}
                              onChange={(event) =>
                                setFuelLevel(event.target.value)
                              }
                            />
                          </label>
                        </div>

                        <label className="block space-y-2 text-sm">
                          <span>Vehicle condition notes</span>

                          <textarea
                            className={field}
                            rows={4}
                            minLength={10}
                            maxLength={2000}
                            required
                            value={conditionNotes}
                            onChange={(event) =>
                              setConditionNotes(event.target.value)
                            }
                            placeholder="Describe existing marks, damage, missing items or anything needing attention."
                          />
                        </label>

                        <div className="space-y-4 rounded-xl border border-slate-700 bg-[#091B2D] p-5">
                          <label className="flex items-start gap-3 text-sm">
                            <input
                              type="checkbox"
                              checked={registrationChecked}
                              onChange={(event) =>
                                setRegistrationChecked(
                                  event.target.checked
                                )
                              }
                              className="mt-1 accent-cyan-400"
                            />
                            I checked that the vehicle
                            registration matches this booking.
                          </label>

                          <label className="flex items-start gap-3 text-sm">
                            <input
                              type="checkbox"
                              checked={coverageChecked}
                              onChange={(event) =>
                                setCoverageChecked(
                                  event.target.checked
                                )
                              }
                              className="mt-1 accent-cyan-400"
                            />
                            I checked every saved photograph
                            and confirmed it shows the
                            requested vehicle area clearly.
                          </label>

                          <label className="flex items-start gap-3 text-sm">
                            <input
                              type="checkbox"
                              checked={physicalChecked}
                              onChange={(event) =>
                                setPhysicalChecked(
                                  event.target.checked
                                )
                              }
                              className="mt-1 accent-cyan-400"
                            />
                            I physically checked visible
                            tyres, glass, lights, bodywork,
                            roof and cabin, and recorded
                            any concerns in the notes.
                          </label>
                        </div>

                        <button
                          type="submit"
                          disabled={
                            busy ||
                            !mileage ||
                            !registrationChecked ||
                            !coverageChecked ||
                            !physicalChecked ||
                            conditionNotes.trim().length < 10
                          }
                          className={primary}
                        >
                          {busy
                            ? "Saving Inspection..."
                            : "Record Staff Inspection"}
                        </button>
                      </form>
                    </section>
                  )}

                {/* COMPLETED STATE */}

                {currentSession.progress === "StaffRecorded" && (
                  <section className="rounded-2xl border border-emerald-400/25 bg-emerald-400/5 p-6">
                    <h2 className="flex items-center gap-2 text-xl font-bold text-emerald-300">
                      <CheckCircle2 size={22}/>
                      Staff Inspection Recorded
                    </h2>

                    <p className="mt-3 text-sm leading-7 text-slate-300">
                      The vehicle condition, photographs,
                      mileage and fuel level have been
                      recorded by staff. Customer review
                      or acknowledgement may still be needed.
                    </p>

                    <p className="mt-4 text-sm text-slate-300">
                      Mileage:{" "}
                      <strong>{currentSession.odometerReading}</strong>
                      {" · "}
                      Fuel:{" "}
                      <strong>{currentSession.fuelLevelPercent}%</strong>
                    </p>

                    <p className="mt-3 text-sm text-slate-300">
                      {currentSession.conditionNotes}
                    </p>
                  </section>
                )}
              </>
            )}
          </>
        )}

        <footer className="py-5 text-center text-xs text-slate-500">
          AutoOps Intelligence · Vehicle Handover ·
          Staff-Recorded Condition Report
        </footer>
      </div>
    </main>
  );
}
