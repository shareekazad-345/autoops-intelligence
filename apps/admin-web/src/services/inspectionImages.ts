
export interface InspectionImage {
  id: string;
  inspectionReportId: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAtUtc: string;
  imageUrl: string;
}

export const MAX_IMAGE_SIZE = 5 * 1024 * 1024;

async function getErrorMessage(
  response: Response
): Promise<string> {
  if (response.status === 401) {
    return "Your session has expired. Please sign in again.";
  }

  if (response.status === 403) {
    return "You do not have permission to access these photos.";
  }

  try {
    const data = await response.json();

    if (typeof data.message === "string") {
      return data.message;
    }

    if (typeof data.title === "string") {
      return data.title;
    }
  } catch {
    // No JSON response.
  }

  return `Image request failed (HTTP ${response.status}).`;
}

// ========================================
// GET SAVED PHOTOS
// ========================================

export async function getInspectionImages(
  inspectionId: string
): Promise<InspectionImage[]> {
  const response = await fetch(
    `/api/inspections/${inspectionId}/images`,
    {
      credentials: "include",
      cache: "no-store",
    }
  );

  if (!response.ok) {
    throw new Error(await getErrorMessage(response));
  }

  return (await response.json()) as InspectionImage[];
}

// ========================================
// UPLOAD A NEW PHOTO
// ========================================

export async function uploadInspectionImage(
  inspectionId: string,
  file: File
): Promise<InspectionImage> {
  if (
    file.type !== "image/jpeg" &&
    file.type !== "image/png"
  ) {
    throw new Error("Only JPEG and PNG images are allowed.");
  }

  if (file.size === 0 || file.size > MAX_IMAGE_SIZE) {
    throw new Error(
      "Select an image larger than 0 bytes and no more than 5 MB."
    );
  }

  // Fetch token for the authenticated session.
  const csrfResponse = await fetch("/api/auth/csrf", {
    credentials: "include",
    cache: "no-store",
  });

  if (!csrfResponse.ok) {
    throw new Error(
      "Unable to initialize secure image uploading."
    );
  }

  const csrf: { requestToken: string } =
    await csrfResponse.json();

  // Browser sets multipart Content-Type itself.
  const formData = new FormData();
  formData.append("file", file);

  const response = await fetch(
    `/api/inspections/${inspectionId}/images`,
    {
      method: "POST",
      credentials: "include",

      headers: {
        "X-CSRF-TOKEN": csrf.requestToken,
      },

      body: formData,
    }
  );

  if (!response.ok) {
    throw new Error(await getErrorMessage(response));
  }

  return (await response.json()) as InspectionImage;
}
