import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  ApiError,
  login,
  register,
  searchCandidates,
  type Candidate,
  type SearchFilters,
} from './api'
import './App.css'

const EDUCATION_OPTIONS = ['B.Tech', 'M.Tech', 'MBA', 'MCA', 'PhD']
const PAGE_SIZE = 20

function App() {
  const [token, setToken] = useState(() => localStorage.getItem('candidate-search-token'))

  const signOut = useCallback(() => {
    localStorage.removeItem('candidate-search-token')
    setToken(null)
  }, [])

  const authenticate = (accessToken: string) => {
    localStorage.setItem('candidate-search-token', accessToken)
    setToken(accessToken)
  }

  return token ? (
    <CandidateSearch token={token} onUnauthorized={signOut} onSignOut={signOut} />
  ) : (
    <AuthScreen onAuthenticated={authenticate} />
  )
}

function AuthScreen({ onAuthenticated }: { onAuthenticated: (token: string) => void }) {
  const [mode, setMode] = useState<'login' | 'register'>('login')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    setNotice('')
    setBusy(true)

    try {
      if (mode === 'register') {
        await register({ email, password })
        setNotice('Account created. Signing you in...')
      }

      const result = await login({ email, password })
      onAuthenticated(result.token)
    } catch (requestError) {
      setError(
        requestError instanceof ApiError && requestError.status === 401
          ? 'Email or password is incorrect.'
          : requestError instanceof Error
            ? requestError.message
            : 'Could not connect to the API.',
      )
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="auth-layout">
      <section className="auth-card" aria-labelledby="auth-title">
        <div className="brand-mark" aria-hidden="true">CS</div>
        <p className="eyebrow">CANDIDATE SEARCH</p>
        <h1 id="auth-title">{mode === 'login' ? 'Welcome back' : 'Create your account'}</h1>
        <p className="muted">
          {mode === 'login'
            ? 'Sign in to discover candidate profiles.'
            : 'Register to start searching candidate profiles.'}
        </p>

        <form className="auth-form" onSubmit={handleSubmit}>
          <label>
            Email
            <input
              type="email"
              autoComplete="email"
              required
              maxLength={254}
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              placeholder="you@example.com"
            />
          </label>
          <label>
            Password
            <input
              type="password"
              autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
              required
              minLength={mode === 'register' ? 12 : undefined}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              placeholder={mode === 'register' ? '12+ characters, mixed case and a symbol' : 'Your password'}
            />
          </label>
          {error && <p className="message error-message" role="alert">{error}</p>}
          {notice && <p className="message success-message" role="status">{notice}</p>}
          <button className="primary-button full-width" type="submit" disabled={busy}>
            {busy ? 'Please wait...' : mode === 'login' ? 'Sign in' : 'Create account'}
          </button>
        </form>

        <p className="auth-switch">
          {mode === 'login' ? 'New to Candidate Search?' : 'Already have an account?'}
          {' '}
          <button
            className="text-button"
            type="button"
            onClick={() => {
              setMode(mode === 'login' ? 'register' : 'login')
              setError('')
              setNotice('')
            }}
          >
            {mode === 'login' ? 'Create account' : 'Sign in'}
          </button>
        </p>
      </section>
    </main>
  )
}

function CandidateSearch({
  token,
  onUnauthorized,
  onSignOut,
}: {
  token: string
  onUnauthorized: () => void
  onSignOut: () => void
}) {
  const [filters, setFilters] = useState<SearchFilters>({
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
  })
  const [page, setPage] = useState(1)
  const [result, setResult] = useState<{ page: number; pageSize: number; totalCount: number; items: Candidate[] } | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')

  const runSearch = useCallback(async (requestedPage: number, activeFilters: SearchFilters) => {
    setLoading(true)
    setError('')
    try {
      const response = await searchCandidates(token, activeFilters, requestedPage, PAGE_SIZE, onUnauthorized)
      setResult(response)
      setPage(requestedPage)
    } catch (requestError) {
      setResult(null)
      setError(requestError instanceof Error ? requestError.message : 'Could not load candidates.')
    } finally {
      setLoading(false)
    }
  }, [onUnauthorized, token])

  useEffect(() => {
    void Promise.resolve().then(() => runSearch(1, {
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
    }))
  }, [runSearch])

  function updateFilter<K extends keyof SearchFilters>(key: K, value: SearchFilters[K]) {
    setFilters((current) => ({ ...current, [key]: value }))
  }

  function updateSort(key: 'sortBy' | 'sortOrder', value: string) {
    const nextFilters = { ...filters, [key]: value }
    setFilters(nextFilters)
    void runSearch(1, nextFilters)
  }

  function toggleEducation(value: string) {
    setFilters((current) => ({
      ...current,
      education: current.education.includes(value)
        ? current.education.filter((item) => item !== value)
        : [...current.education, value],
    }))
  }

  function handleSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void runSearch(1, filters)
  }

  function resetFilters() {
    const emptyFilters: SearchFilters = {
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
    }
    setFilters(emptyFilters)
    void runSearch(1, emptyFilters)
  }

  const lastPage = result ? Math.max(1, Math.ceil(result.totalCount / PAGE_SIZE)) : 1

  return (
    <main className="app-shell">
      <header className="topbar">
        <a className="wordmark" href="/" aria-label="Candidate Search home">
          <span className="brand-mark small" aria-hidden="true">CS</span>
          <span>Candidate<span className="wordmark-light">Search</span></span>
        </a>
        <button className="secondary-button" type="button" onClick={onSignOut}>Sign out</button>
      </header>

      <section className="page-heading">
        <div>
          <p className="eyebrow">TALENT DISCOVERY</p>
          <h1>Find your next great hire</h1>
          <p className="muted">Narrow the talent pool with focused profile filters.</p>
        </div>
        <div className="heading-note"><span className="status-dot" /> Profiles are searchable</div>
      </section>

      <form className="filter-card" onSubmit={handleSearch}>
        <div className="filter-card-heading">
          <div>
            <h2>Search filters</h2>
            <p className="muted">Combine any filters to refine your results.</p>
          </div>
          <div className="filter-actions">
            <button className="secondary-button" type="button" onClick={resetFilters} disabled={loading}>Reset</button>
            <button className="primary-button" type="submit" disabled={loading}>
              {loading ? 'Searching...' : 'Search candidates'}
            </button>
          </div>
        </div>

        <div className="filter-grid">
          <fieldset className="filter-group">
            <legend>Age range</legend>
            <div className="inline-inputs">
              <label className="visually-hidden" htmlFor="minAge">Minimum age</label>
              <input id="minAge" type="number" min="0" max="130" placeholder="Min" value={filters.minAge}
                onChange={(event) => updateFilter('minAge', event.target.value)} />
              <span className="range-separator">to</span>
              <label className="visually-hidden" htmlFor="maxAge">Maximum age</label>
              <input id="maxAge" type="number" min="0" max="130" placeholder="Max" value={filters.maxAge}
                onChange={(event) => updateFilter('maxAge', event.target.value)} />
            </div>
          </fieldset>

          <label className="filter-group">
            Gender
            <select value={filters.gender} onChange={(event) => updateFilter('gender', event.target.value)}>
              <option value="">Any gender</option>
              <option value="Female">Female</option>
              <option value="Male">Male</option>
              <option value="Other">Other</option>
            </select>
          </label>

          <label className="filter-group">
            Location
            <input type="text" maxLength={150} placeholder="e.g. Kochi" value={filters.location}
              onChange={(event) => updateFilter('location', event.target.value)} />
          </label>

          <fieldset className="filter-group education-group">
            <legend>Education</legend>
            <div className="checkbox-list">
              {EDUCATION_OPTIONS.map((education) => (
                <label className="checkbox-option" key={education}>
                  <input
                    type="checkbox"
                    checked={filters.education.includes(education)}
                    onChange={() => toggleEducation(education)}
                  />
                  <span>{education}</span>
                </label>
              ))}
            </div>
          </fieldset>

          <fieldset className="filter-group date-group">
            <legend>Profile created</legend>
            <div className="date-inputs">
              <label>From<input type="date" value={filters.createdFrom}
                onChange={(event) => updateFilter('createdFrom', event.target.value)} /></label>
              <label>To<input type="date" value={filters.createdTo}
                onChange={(event) => updateFilter('createdTo', event.target.value)} /></label>
            </div>
          </fieldset>

          <fieldset className="filter-group date-group">
            <legend>Last login</legend>
            <div className="date-inputs">
              <label>From<input type="date" value={filters.lastLoginFrom}
                onChange={(event) => updateFilter('lastLoginFrom', event.target.value)} /></label>
              <label>To<input type="date" value={filters.lastLoginTo}
                onChange={(event) => updateFilter('lastLoginTo', event.target.value)} /></label>
            </div>
          </fieldset>

          <label className="filter-group">
            Sort by
            <select value={filters.sortBy} onChange={(event) => updateSort('sortBy', event.target.value)}>
              <option value="createdAt">Profile created</option>
              <option value="lastLoginAt">Last login</option>
              <option value="age">Age</option>
            </select>
          </label>

          <label className="filter-group">
            Order
            <select value={filters.sortOrder} onChange={(event) => updateSort('sortOrder', event.target.value)}>
              <option value="desc">{filters.sortBy === 'age' ? 'Age: High to Low' : 'Newest first'}</option>
              <option value="asc">{filters.sortBy === 'age' ? 'Age: Low to High' : 'Oldest first'}</option>
            </select>
          </label>
        </div>
      </form>

      <section className="results-section" aria-live="polite">
        <div className="results-heading">
          <div>
            <h2>Candidate profiles</h2>
            <p className="muted">{result ? `${result.totalCount} matching profiles` : 'Search to see matching profiles'}</p>
          </div>
          {result && result.totalCount > 0 && (
            <span className="page-indicator">Page {page} of {lastPage}</span>
          )}
        </div>

        {error && <div className="message error-message" role="alert">{error}</div>}
        {loading && <div className="loading-panel"><span className="spinner" /> Loading candidates...</div>}
        {!loading && result?.items.length === 0 && (
          <div className="empty-panel">
            <div className="empty-icon" aria-hidden="true">?</div>
            <h3>No candidates match your filters</h3>
            <p className="muted">Try broadening your criteria and search again.</p>
          </div>
        )}
        {!loading && result && result.items.length > 0 && (
          <>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Name</th><th>Age</th><th>Gender</th><th>Education</th><th>Location</th><th>Created</th><th>Last login</th>
                  </tr>
                </thead>
                <tbody>
                  {result.items.map((candidate) => (
                    <tr key={candidate.id}>
                      <td><span className="candidate-avatar">{candidate.name?.charAt(0).toUpperCase() || '?'}</span>{candidate.name || 'Profile incomplete'}</td>
                      <td>{candidate.age ?? '—'}</td>
                      <td>{candidate.gender || '—'}</td>
                      <td>{candidate.education || '—'}</td>
                      <td>{candidate.location || '—'}</td>
                      <td>{candidate.createdAt}</td>
                      <td>{candidate.lastLoginAt || 'Never'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <nav className="pagination" aria-label="Candidate result pages">
              <button className="secondary-button" type="button" disabled={loading || page <= 1}
                onClick={() => void runSearch(page - 1, filters)}>Previous</button>
              <span>Page {page} of {lastPage}</span>
              <button className="secondary-button" type="button" disabled={loading || page >= lastPage}
                onClick={() => void runSearch(page + 1, filters)}>Next</button>
            </nav>
          </>
        )}
      </section>
      <footer className="footer">Candidate Search <span>Secure, tenant-scoped talent discovery</span></footer>
    </main>
  )
}

export default App
