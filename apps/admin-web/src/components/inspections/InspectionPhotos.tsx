
import {
  useEffect,
  useState,
  type FormEvent,
} from "react";

import {
  ImagePlus,
  RefreshCw,
  AlertCircle,
  CheckCircle2,
  ExternalLink,
  Images,
  Upload,
  X,
} from "lucide-react";

import {
  getInspectionImages,
  uploadInspectionImage,
  MAX_IMAGE_SIZE,
  type InspectionImage,
} from "../../services/inspectionImages";

interface InspectionPhotosProps {
  inspectionId: string;
  registrationNumber: string;
}

export default function InspectionPhotos({
  inspectionId,
  registrationNumber,
}: InspectionPhotosProps) {
  const [images, setImages] = useState<InspectionImage[]>([]);
  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);

  const [file, setFile] = useState<File | null>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);

  const [error, setError] = useState<string | null>(null);
  const [uploadError, setUploadError] =
    useState<string | null>(null);

  const [success, setSuccess] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  // ========================================
  // 1. LOAD SAVED PHOTOS
  // ========================================

  useEffect(() => {
    let active = true;

    async function loadImages() {
      setLoading(true);
      setError(null);

      try {
        const data = await getInspectionImages(inspectionId);

        if (active) {
          setImages(data);
        }
      } catch (err) {
        if (active) {
          setError(
            err instanceof Error
              ? err.message
              : "Unable to load inspection photos."
          );
        }
      } finally {
        if (active) {
          setLoading(false);
        }
      }
    }

    void loadImages();

    return () => {
      active = false;
    };
  }, [inspectionId, reloadKey]);

  // ========================================
  // 2. CREATE LOCAL PREVIEW
  // ========================================

  useEffect(() => {
    if (!file) {
      setPreviewUrl(null);
      return;
    }

    const objectUrl = URL.createObjectURL(file);
    setPreviewUrl(objectUrl);

    return () => {
      URL.revokeObjectURL(objectUrl);
    };
  }, [file]);

  // ========================================
  // 3. SELECT IMAGE
  // ========================================

  function handleFileChange(
    selectedFile: File | null
  ) {
    setUploadError(null);
    setSuccess(null);
    setFile(null);

    if (!selectedFile) {
      return;
    }

    if (
      selectedFile.type !== "image/jpeg" &&
      selectedFile.type !== "image/png"
    ) {
      setUploadError(
        "Only JPEG and PNG photographs are supported."
      );
      return;
    }

    if (
      selectedFile.size === 0 ||
      selectedFile.size > MAX_IMAGE_SIZE
    ) {
      setUploadError(
        "The photograph must be smaller than 5 MB."
      );
      return;
    }

    setFile(selectedFile);
  }

  // ========================================
  // 4. UPLOAD IMAGE
  // ========================================

  async function handleUpload(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault();

    if (!file || uploading) {
      return;
    }

    setUploading(true);
    setUploadError(null);
    setSuccess(null);

    try {
      await uploadInspectionImage(
        inspectionId,
        file
      );

      setFile(null);

      setSuccess(
        "Photograph uploaded and saved successfully."
      );

      // Reload the saved-photo gallery.
      setReloadKey((value) => value + 1);
    } catch (err) {
      setUploadError(
        err instanceof Error
          ? err.message
          : "Unable to upload photograph."
      );
    } finally {
      setUploading(false);
    }
  }

  // ========================================
  // 5. UI
  // ========================================

  return (
    <div className="space-y-6">
      {/* UPLOAD CARD */}
      <div className="rounded-2xl border border-cyan-400/15 bg-[#10263A] p-5 sm:p-6">
        <div className="mb-5 flex items-center gap-3">
          <div className="rounded-xl bg-cyan-400/10 p-3">
            <ImagePlus
              size={24}
              className="text-cyan-400"
            />
          </div>

          <div>
            <h3 className="text-lg font-bold text-white">
              Upload Damage Photograph
            </h3>

            <p className="mt-1 text-xs text-slate-400">
              {registrationNumber} · JPEG or PNG · Maximum 5 MB
            </p>
          </div>
        </div>

        <form
          onSubmit={(event) => void handleUpload(event)}
          className="space-y-5"
          aria-busy={uploading}
        >
          <label
            htmlFor="inspection-image-file"
            className="block rounded-2xl border border-dashed border-cyan-400/30 bg-[#0B1A2A] p-6 text-center transition-colors hover:border-cyan-400/60"
          >
            <Upload
              size={28}
              className="mx-auto text-cyan-400"
            />

            <p className="mt-3 text-sm font-semibold text-slate-200">
              Choose a damage photograph
            </p>

            <p className="mt-1 text-xs text-slate-500">
              Images are associated with this inspection report.
            </p>

            <input
              id="inspection-image-file"
              type="file"
              accept="image/jpeg,image/png"
              disabled={uploading}
              onChange={(event) => {
                handleFileChange(
                  event.currentTarget.files?.[0] ?? null
                );

                // Allows selecting the same file again.
                event.currentTarget.value = "";
              }}
              className="mt-5 block w-full cursor-pointer text-xs text-slate-300 file:mr-4 file:cursor-pointer file:rounded-lg file:border-0 file:bg-cyan-400 file:px-4 file:py-2 file:font-semibold file:text-[#071422]"
            />
          </label>

          {/* LOCAL IMAGE PREVIEW */}
          {previewUrl && file && (
            <div className="rounded-2xl border border-cyan-400/20 bg-[#0B1A2A] p-4">
              <div className="mb-3 flex items-center justify-between gap-3">
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold text-white">
                    {file.name}
                  </p>

                  <p className="mt-1 text-xs text-slate-400">
                    {(file.size / 1024 / 1024).toFixed(2)} MB
                  </p>
                </div>

                <button
                  type="button"
                  disabled={uploading}
                  onClick={() => setFile(null)}
                  aria-label="Remove selected photograph"
                  className="rounded-lg p-2 text-slate-400 hover:bg-white/10 hover:text-white disabled:opacity-50"
                >
                  <X size={19} />
                </button>
              </div>

              <img
                src={previewUrl}
                alt="Preview of selected damage photograph"
                className="max-h-72 w-full rounded-xl bg-[#071422] object-contain"
              />
            </div>
          )}

          {/* UPLOAD ERROR */}
          {uploadError && (
            <div
              role="alert"
              className="flex items-start gap-3 rounded-xl border border-rose-400/30 bg-rose-400/10 p-4 text-sm text-rose-200"
            >
              <AlertCircle
                size={19}
                className="shrink-0"
              />

              {uploadError}
            </div>
          )}

          {/* SUCCESS MESSAGE */}
          {success && (
            <div
              role="status"
              className="flex items-center gap-3 rounded-xl border border-emerald-400/25 bg-emerald-400/10 p-4 text-sm text-emerald-300"
            >
              <CheckCircle2 size={19} />
              {success}
            </div>
          )}

          <button
            type="submit"
            disabled={!file || uploading || images.length >= 10}
            className="flex w-full items-center justify-center gap-2 rounded-xl bg-cyan-400 px-5 py-3 text-sm font-bold text-[#071422] transition-colors hover:bg-cyan-300 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {uploading ? (
              <>
                <RefreshCw
                  size={18}
                  className="animate-spin"
                />
                Uploading...
              </>
            ) : (
              <>
                <Upload size={18} />
                Upload Photograph
              </>
            )}
          </button>
        </form>
      </div>

      {/* SAVED PHOTO GALLERY */}
      <div className="rounded-2xl border border-cyan-400/15 bg-[#10263A] p-5 sm:p-6">
        <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <Images
              size={23}
              className="text-cyan-400"
            />

            <div>
              <h3 className="text-lg font-bold text-white">
                Saved Photographs
              </h3>

              <p className="mt-1 text-xs text-slate-400">
                {loading
                  ? "Loading..."
                  : `${images.length} of 10 photos`}
              </p>
            </div>
          </div>

          <button
            type="button"
            onClick={() =>
              setReloadKey((value) => value + 1)
            }
            disabled={loading}
            className="flex items-center gap-2 rounded-lg border border-cyan-400/25 px-4 py-2 text-xs font-semibold text-cyan-300 hover:bg-cyan-400/10 disabled:opacity-50"
          >
            <RefreshCw
              size={15}
              className={loading ? "animate-spin" : ""}
            />
            Refresh Photos
          </button>
        </div>

        {error && (
          <p
            role="alert"
            className="mb-4 rounded-xl bg-rose-400/10 p-4 text-sm text-rose-300"
          >
            {error}
          </p>
        )}

        {loading ? (
          <div
            role="status"
            className="py-12 text-center text-sm text-slate-400"
          >
            Loading saved photographs...
          </div>
        ) : !error && images.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-slate-600/60 p-10 text-center">
            <Images
              size={36}
              className="mx-auto text-slate-500"
            />

            <p className="mt-3 text-sm text-slate-400">
              No photographs uploaded yet.
            </p>
          </div>
        ) : !error ? (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {images.map((image, index) => (
              <article
                key={image.id}
                className="overflow-hidden rounded-2xl border border-white/10 bg-[#0B1A2A]"
              >
                <img
                  src={image.imageUrl}
                  alt={`Damage photograph ${index + 1} for ${registrationNumber}`}
                  loading="lazy"
                  className="aspect-[4/3] w-full bg-[#071422] object-cover"
                />

                <div className="space-y-3 p-4">
                  <p className="text-sm font-semibold text-white">
                    Photograph {index + 1}
                  </p>

                  <p className="text-xs text-slate-400">
                    {(image.fileSizeBytes / 1024 / 1024).toFixed(2)} MB
                  </p>

                  <a
                    href={image.imageUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex items-center gap-2 text-xs font-semibold text-cyan-400 hover:text-cyan-300"
                  >
                    View Full Size
                    <ExternalLink size={14} />
                  </a>
                </div>
              </article>
            ))}
          </div>
        ) : null}
      </div>
    </div>
  );
}
