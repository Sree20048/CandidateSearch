import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, login, searchCandidates, type SearchFilters } from './api'

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('candidate API client', () => {
  it('sends auth and combined search filters with paging and sorting', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValue(
      new Response(JSON.stringify({ page: 2, pageSize: 5, totalCount: 0, items: [] }), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
    vi.stubGlobal('fetch', fetchMock)

    await searchCandidates(
      'test-token',
      makeFilters({
        minAge: '25',
        maxAge: '35',
        gender: 'Female',
        location: ' Kochi ',
        education: ['B.Tech', 'M.Tech'],
        createdFrom: '2026-09-01',
        lastLoginTo: '2026-09-30',
        sortBy: 'age',
        sortOrder: 'asc',
      }),
      2,
      5,
      vi.fn(),
    )

    const [requestUrl, requestInit] = fetchMock.mock.calls[0]!
    const url = new URL(String(requestUrl))
    expect(url.pathname).toBe('/api/candidates/search')
    expect(url.searchParams.get('page')).toBe('2')
    expect(url.searchParams.get('pageSize')).toBe('5')
    expect(url.searchParams.get('minAge')).toBe('25')
    expect(url.searchParams.get('gender')).toBe('Female')
    expect(url.searchParams.get('location')).toBe('Kochi')
    expect(url.searchParams.get('education')).toBe('B.Tech,M.Tech')
    expect(url.searchParams.get('createdFrom')).toBe('2026-09-01')
    expect(url.searchParams.get('lastLoginTo')).toBe('2026-09-30')
    expect(url.searchParams.get('sortBy')).toBe('age')
    expect(url.searchParams.get('sortOrder')).toBe('asc')
    expect(new Headers(requestInit?.headers).get('Authorization')).toBe('Bearer test-token')
  })

  it('clears the session on unauthorized search responses', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValue(new Response(null, { status: 401 }))
    const onUnauthorized = vi.fn()
    vi.stubGlobal('fetch', fetchMock)

    await expect(searchCandidates('expired-token', makeFilters(), 1, 20, onUnauthorized))
      .rejects.toBeInstanceOf(ApiError)

    expect(onUnauthorized).toHaveBeenCalledOnce()
  })

  it('surfaces a clear error when the API cannot be reached', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockRejectedValue(new TypeError('network down'))
    vi.stubGlobal('fetch', fetchMock)

    await expect(login({ email: 'candidate@example.test', password: 'TestPassword123!' }))
      .rejects.toThrow('Cannot reach the API. Check that the backend is running.')
  })
})

function makeFilters(overrides: Partial<SearchFilters> = {}): SearchFilters {
  return {
    minAge: '',
    maxAge: '',
    gender: '',
    location: '',
    education: [],
    createdFrom: '',
    createdTo: '',
    lastLoginFrom: '',
    lastLoginTo: '',
    sortBy: 'createdAt',
    sortOrder: 'desc',
    ...overrides,
  }
}
