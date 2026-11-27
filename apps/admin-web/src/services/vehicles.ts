
export interface Vehicle {
  id: string;
  registrationNumber: string;
  make: string;
  model: string;
  year: number;
  createdAtUtc: string;
}

export interface CreateVehicleRequest {
  registrationNumber: string;
  make: string;
  model: string;
  year: number;
}

// ========================================
// 1. FETCH REGISTERED VEHICLES
// ========================================

export async function getVehicles(): Promise<Vehicle[]> {
  const response = await fetch("/api/vehicles", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
    headers: {
      Accept: "application/json",
    },
  });

  if (response.status === 401) {
    throw new Error(
      "Your session has expired. Please sign in again."
    );
  }

  if (response.status === 403) {
    throw new Error(
      "You do not have permission to view vehicles."
    );
  }

  if (!response.ok) {
    throw new Error(
      "Unable to load vehicles. Please try again."
    );
  }

  return (await response.json()) as Vehicle[];
}

// ========================================
// 2. REGISTER A NEW VEHICLE
// ========================================

export async function createVehicle(
  vehicle: CreateVehicleRequest
): Promise<Vehicle> {

  // Get a fresh CSRF token for this session.
  const csrfResponse = await fetch("/api/auth/csrf", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
  });

  if (!csrfResponse.ok) {
    throw new Error(
      "Unable to initialize secure vehicle registration."
    );
  }

  const csrfData: { requestToken: string } =
    await csrfResponse.json();

  // Send the vehicle to ASP.NET Core.
  const response = await fetch("/api/vehicles", {
    method: "POST",
    credentials: "include",

    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrfData.requestToken,
    },

    body: JSON.stringify({
      registrationNumber:
        vehicle.registrationNumber.trim().toUpperCase(),
      make: vehicle.make.trim(),
      model: vehicle.model.trim(),
      year: vehicle.year,
    }),
  });

  // Handle common backend errors.
  if (response.status === 401) {
    throw new Error(
      "Your session has expired. Please sign in again."
    );
  }

  if (response.status === 403) {
    throw new Error(
      "You do not have permission to register vehicles."
    );
  }

  if (response.status === 409) {
    throw new Error(
      "A vehicle with this registration number already exists."
    );
  }

  if (response.status === 400) {
    throw new Error(
      "Vehicle information was rejected. Check the fields and try again."
    );
  }

  if (!response.ok) {
    throw new Error(
      "Unable to register vehicle. Please try again."
    );
  }

  return (await response.json()) as Vehicle;
}
