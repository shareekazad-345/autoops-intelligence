
export interface InspectionReport {
  id: string;
  vehicleId: string;
  registrationNumber: string;
  vehicleMake: string;
  vehicleModel: string;
  damageArea: string;
  description: string;
  status: string;
  createdByUserId: string;
  createdByDisplayName: string;
  createdAtUtc: string;
}

export interface CreateInspectionRequest {
  vehicleId: string;
  damageArea: string;
  description: string;
}

async function getErrorMessage(
  response: Response
): Promise<string> {
  if (response.status === 401) {
    return "Your session has expired. Please sign in again.";
  }

  if (response.status === 403) {
    return "You do not have permission to manage inspections.";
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
    // The server did not return a JSON error.
  }

  return `Inspection request failed (HTTP ${response.status}).`;
}

// ========================================
// GET ALL INSPECTIONS
// ========================================

export async function getInspections():
  Promise<InspectionReport[]> {
  const response = await fetch("/api/inspections", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
  });

  if (!response.ok) {
    throw new Error(await getErrorMessage(response));
  }

  return (await response.json()) as InspectionReport[];
}

// ========================================
// CREATE A NEW INSPECTION
// ========================================

export async function createInspection(
  request: CreateInspectionRequest
): Promise<InspectionReport> {
  // Obtain a CSRF token under the current identity.
  const csrfResponse = await fetch("/api/auth/csrf", {
    credentials: "include",
    cache: "no-store",
  });

  if (!csrfResponse.ok) {
    throw new Error(
      "Unable to initialize secure inspection submission."
    );
  }

  const csrf: { requestToken: string } =
    await csrfResponse.json();

  // Submit to ASP.NET Core.
  const response = await fetch("/api/inspections", {
    method: "POST",
    credentials: "include",

    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrf.requestToken,
    },

    body: JSON.stringify({
      vehicleId: request.vehicleId,
      damageArea: request.damageArea.trim(),
      description: request.description.trim(),
    }),
  });

  if (!response.ok) {
    throw new Error(await getErrorMessage(response));
  }

  return (await response.json()) as InspectionReport;
}
