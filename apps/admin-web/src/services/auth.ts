
export interface AuthUser {
  id: string
  displayName: string
  email: string
  roles: string[]
}

export interface LoginCredentials {
  email: string
  password: string
  rememberMe: boolean
}

async function getCsrfToken(): Promise<string> {
  const response = await fetch('/api/auth/csrf', {
    credentials: 'include',
    cache: 'no-store',
  })

  if (!response.ok) {
    throw new Error('Could not initialize secure authentication.')
  }

  const data: { requestToken: string } =
    await response.json()

  return data.requestToken
}

async function getErrorMessage(
  response: Response,
): Promise<string> {
  try {
    const data = await response.json()
    return data.message || 'The request failed.'
  } catch {
    return `Request failed: HTTP ${response.status}`
  }
}

// Sign in and create an authentication cookie.
export async function login(
  credentials: LoginCredentials,
): Promise<AuthUser> {
  const csrfToken = await getCsrfToken()

  const response = await fetch('/api/auth/login', {
    method: 'POST',
    credentials: 'include',

    headers: {
      'Content-Type': 'application/json',
      'X-CSRF-TOKEN': csrfToken,
    },

    body: JSON.stringify(credentials),
  })

  if (!response.ok) {
    throw new Error(await getErrorMessage(response))
  }

  return (await response.json()) as AuthUser
}

// Restore the user's session after page refresh.
export async function getCurrentUser():
  Promise<AuthUser | null> {
  const response = await fetch('/api/auth/me', {
    credentials: 'include',
    cache: 'no-store',
  })

  if (response.status === 401) {
    return null
  }

  if (!response.ok) {
    throw new Error(await getErrorMessage(response))
  }

  return (await response.json()) as AuthUser
}

// End the authenticated session.
export async function logout(): Promise<void> {
  // Request a fresh token under the current identity.
  const csrfToken = await getCsrfToken()

  const response = await fetch('/api/auth/logout', {
    method: 'POST',
    credentials: 'include',

    headers: {
      'X-CSRF-TOKEN': csrfToken,
    },
  })

  if (!response.ok) {
    throw new Error(await getErrorMessage(response))
  }
}
