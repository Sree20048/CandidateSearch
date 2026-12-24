const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5275').replace(/\/$/, '')

export interface Credentials {
  email: string
  password: string
}

export interface LoginResponse {
  token: string
  expiresIn: number
}

export interface Candidate {
  id: string
  name: string | null
  age: number | null
  gender: string | null
  education: string | null
  location: string | null
  createdAt: string
  lastLoginAt: string | null
}

export interface CandidatePage {
  page: number
  pageSize: number
  totalCount: number
  items: Candidate[]
}

export interface SearchFilters {
  minAge: string
  maxAge: string
  gender: string
  location: string
  education: string[]
  createdFrom: string
  createdTo: string
  lastLoginFrom: string
  lastLoginTo: string
  sortBy: string
  sortOrder: string
}

export class ApiError extends Error {
  public readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

async function request<T>(
  path: string,
  options: RequestInit = {},
  token?: string,
  onUnauthorized?: () => void,
): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      ...options,
      headers: {
        ...(options.body ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...options.headers,
      },
    })
  } catch {
    throw new Error('Cannot reach the API. Check that the backend is running.')
  }

  if (response.status === 401) {
    onUnauthorized?.()
    throw new ApiError('Your session expired. Please sign in again.', 401)
  }

  if (!response.ok) {
    const body: unknown = await response.json().catch(() => null)
    throw new ApiError(readErrorMessage(body) || `Request failed (${response.status}).`, response.status)
  }

  return response.json() as Promise<T>
}

function readErrorMessage(body: unknown): string | null {
  if (!body || typeof body !== 'object') return null
  const problem = body as { title?: unknown; detail?: unknown; errors?: Record<string, string[]> }
  if (problem.errors) {
    const validationMessages = Object.values(problem.errors).flat()
    if (validationMessages.length > 0) return validationMessages.join(' ')
  }
  if (typeof problem.detail === 'string') return problem.detail
  if (typeof problem.title === 'string') return problem.title
  return null
}

export function register(credentials: Credentials): Promise<{ candidateId: string; email: string }> {
  return request('/api/auth/register', {
    method: 'POST',
    body: JSON.stringify(credentials),
  })
}

export function login(credentials: Credentials): Promise<LoginResponse> {
  return request('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify(credentials),
  })
}

export function searchCandidates(
  token: string,
  filters: SearchFilters,
  page: number,
  pageSize: number,
  onUnauthorized: () => void,
): Promise<CandidatePage> {
  const query = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
    sortBy: filters.sortBy,
    sortOrder: filters.sortOrder,
  })
  const optionalValues: Array<[string, string]> = [
    ['minAge', filters.minAge],
    ['maxAge', filters.maxAge],
    ['gender', filters.gender],
    ['location', filters.location.trim()],
    ['createdFrom', filters.createdFrom],
    ['createdTo', filters.createdTo],
    ['lastLoginFrom', filters.lastLoginFrom],
    ['lastLoginTo', filters.lastLoginTo],
  ]
  for (const [key, value] of optionalValues) {
    if (value) query.set(key, value)
  }
  if (filters.education.length > 0) query.set('education', filters.education.join(','))

  return request(`/api/candidates/search?${query}`, {}, token, onUnauthorized)
}
