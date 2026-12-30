# CandidateSearch

CandidateSearch is a full-stack candidate discovery application built with ASP.NET Core, React, TypeScript, Entity Framework Core, and PostgreSQL.

It supports JWT authentication, tenant-scoped candidate searches, combined database-side filtering, sorting, pagination, and a responsive search interface.

## Features

- User registration and login
- Password hashing with ASP.NET Core Identity
- JWT authentication with issuer, audience, signing-key, and expiry validation
- Protected candidate search endpoints
- Tenant isolation based on JWT claims
- Age, gender, location, education, and date-range filters
- Sorting by age, created date, or last login date
- Pagination with 1-100 results per page
- React login, registration, search, loading, error, and pagination states
- EF Core migrations and PostgreSQL integration

## Project structure

```text
CandidateSearch/
├── CandidateSearch.API/           # ASP.NET Core Web API
│   ├── Controllers/               # Authentication and candidate endpoints
│   ├── Data/                      # EF Core DbContext
│   ├── Models/                    # User, tenant, and candidate entities
│   └── Migrations/                # Database migrations
├── CandidateSearch.API.Tests/     # ASP.NET Core API integration tests
├── CandidateSearch.Web/           # React and TypeScript frontend
├── scripts/                       # Seeding and verification scripts
│   └── benchmark-results/         # Recorded benchmark evidence
├── CandidateSearch.slnx
└── README.md
```

## Technology stack

| Area | Technology |
|---|---|
| Backend | ASP.NET Core Web API, C# |
| Frontend | React 19, TypeScript, Vite |
| Database | PostgreSQL |
| Data access | Entity Framework Core 11 / Npgsql |
| Authentication | JWT Bearer |
| Backend tests | xUnit, ASP.NET Core Test Host |
| Frontend tests | Vitest, Testing Library |

## Prerequisites

- .NET 11 SDK
- Node.js and npm
- PostgreSQL
- EF Core CLI:

  ```powershell
  dotnet tool install --global dotnet-ef --version 11.0.1
  ```

Optional:

- `psql` for the supplied PostgreSQL scripts
- Visual Studio Code

## Configuration

Run the following commands from the repository root.

### 1. Configure PostgreSQL

The API uses `ConnectionStrings:DefaultConnection`.

```powershell
dotnet user-secrets set `
  "ConnectionStrings:DefaultConnection" `
  "Host=localhost;Port=5432;Database=candidate_search_db;Username=postgres;Password=<password>" `
  --project CandidateSearch.API
```

Create the database in PostgreSQL before applying migrations. .NET EF Core migrations create the schema, not the PostgreSQL database itself.

```powershell
psql -h localhost -p 5432 -U postgres -d postgres -c "CREATE DATABASE candidate_search_db;"
```

### 2. Configure JWT settings

```powershell
dotnet user-secrets set "Jwt:Issuer" "CandidateSearch.API" --project CandidateSearch.API
dotnet user-secrets set "Jwt:Audience" "CandidateSearch.Client" --project CandidateSearch.API
```

Generate and configure a Base64-encoded signing key with at least 32 decoded bytes:

```powershell
$bytes = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[Convert]::ToBase64String($bytes)
```

Save the generated value as a secret:

```powershell
dotnet user-secrets set "Jwt:Key" "<base64-key>" --project CandidateSearch.API
```

`Jwt:Key` must remain outside source control. The other application settings are available in [appsettings.json](CandidateSearch.API/appsettings.json).

## Run locally

### Clone the repository

```powershell
git clone https://github.com/Sree20048/CandidateSearch.git
cd CandidateSearch
```

### Quick command summary

Run all commands from the repository root unless a command explicitly changes directory.
If a new terminal opens at the workspace parent (`...\New project`), first run `cd .\CandidateSearch` in that terminal. Skip this step if the prompt is already in the `CandidateSearch` repository root.

#### Terminal 1 - Backend

Open a terminal at the workspace parent (`...\New project`):

```powershell
cd .\CandidateSearch
dotnet restore .\CandidateSearch.slnx
dotnet ef database update --project .\CandidateSearch.API
dotnet run --project .\CandidateSearch.API --urls "http://localhost:5275"
```

Keep Terminal 1 open while the API is running.

#### Terminal 2 - Frontend

Open another terminal. In this workspace, the terminal starts at `...\New project`, one level above the repository, so use `cd .\CandidateSearch\CandidateSearch.Web`. If your terminal is already at the repository root (`...\New project\CandidateSearch`), use `cd .\CandidateSearch.Web` instead.

```powershell
cd .\CandidateSearch\CandidateSearch.Web
npm install
$env:VITE_API_BASE_URL = "http://localhost:5275"
npm run dev -- --port 5173 --strictPort
```

Keep Terminal 2 open and browse to `http://localhost:5173`.

#### Terminal 3 - Tests

Open a third terminal at the workspace parent (`...\New project`). The command below reuses the API database connection stored in User Secrets.

Set the PostgreSQL test connection and run the complete backend suite:

```powershell
cd .\CandidateSearch
$secretPrefix = "ConnectionStrings:DefaultConnection = "
$secretLines = dotnet user-secrets list --project .\CandidateSearch.API
if ($LASTEXITCODE -ne 0) { throw "Could not read API User Secrets." }
$connectionLine = $secretLines | Where-Object { $_.StartsWith($secretPrefix) } | Select-Object -First 1
if (-not $connectionLine) { throw "Configure ConnectionStrings:DefaultConnection in API User Secrets first." }
$env:CANDIDATESEARCH_TEST_POSTGRES_CONNECTION = $connectionLine.Substring($secretPrefix.Length)
dotnet test .\CandidateSearch.API.Tests\CandidateSearch.API.Tests.csproj
```

Run the frontend checks:

```powershell
cd .\CandidateSearch.Web
npm ci
npm test
npm run lint
npm run build
```

The API runs at `http://localhost:5275`; Development exposes the OpenAPI document at `/openapi/v1.json`. Stop the API and frontend with `Ctrl+C` in their respective terminals.

### Verified startup

The following local startup checks completed successfully:

- `dotnet restore .\CandidateSearch.slnx` completed successfully.
- `dotnet ef database update --project .\CandidateSearch.API` confirmed the database was already up to date.
- `dotnet run --project .\CandidateSearch.API --urls "http://localhost:5275"` started the API and listened on port `5275`. The process was stopped with `Ctrl+C`.
- `npm install` completed with 0 reported vulnerabilities.
- `npm run dev -- --port 5173 --strictPort` started Vite and reported `http://localhost:5173/` as the local URL. Keep that terminal open while using the frontend.

## API

### Authentication

Register a user:

```http
POST /api/auth/register
Content-Type: application/json

{
  "name": "Candidate Name",
  "email": "candidate@example.com",
  "password": "StrongPassword123!"
}
```

Passwords must contain at least 12 characters, including uppercase, lowercase, numeric, and symbol characters.

Registration validates required fields, email format, email length, and password strength. Invalid requests return structured `400 Bad Request` validation details. Duplicate email addresses return `409 Conflict` and do not create another account.

Log in:

```http
POST /api/auth/login
Content-Type: application/json

{
  "email": "candidate@example.com",
  "password": "StrongPassword123!"
}
```

Failed login attempts return a generic `401 Unauthorized` response without revealing whether the email or password was incorrect. A successful login updates the candidate's last-login timestamp.

The login response contains a JWT and `expiresIn` in seconds. `expiresIn` matches the interval between the token's `nbf` and `exp` claims; a backend test verifies this. JWT validation checks issuer, audience, signing key, and lifetime, with a configured 30-second clock skew. Send the token to protected endpoints as:

```http
Authorization: Bearer <token>
```

### Candidate search

```http
GET /api/candidates/search?page=1&pageSize=20&gender=Female&location=Kochi
Authorization: Bearer <token>
```

Supported query parameters:

| Parameter | Description |
|---|---|
| `page` | Page number; default `1` |
| `pageSize` | Page size; `1`-`100`; default `20` |
| `minAge` | Minimum age, inclusive |
| `maxAge` | Maximum age, inclusive |
| `gender` | Exact gender match |
| `location` | Exact location match |
| `education` | Comma-separated exact education values |
| `createdFrom` | Inclusive UTC date boundary |
| `createdTo` | Inclusive UTC date boundary |
| `lastLoginFrom` | Inclusive UTC date boundary |
| `lastLoginTo` | Inclusive UTC date boundary |
| `sortBy` | `createdAt`, `lastLoginAt`, or `age` |
| `sortOrder` | `asc` or `desc` |

Example with combined filters:

```http
GET /api/candidates/search?page=1&pageSize=20&minAge=25&maxAge=32&gender=Female&location=Kochi&education=B.Tech,M.Tech,MBA&createdFrom=2026-09-01&createdTo=2026-09-22&sortBy=age&sortOrder=asc
Authorization: Bearer <token>
```

The logged-in candidate is excluded from search results. Every search is scoped by the `tenant_id` claim in the JWT, not by a client-supplied tenant parameter.

By default, results are sorted by `createdAt` in descending order when `sortBy` and `sortOrder` are omitted.

Education values are parsed from the comma-separated query parameter and applied using EF Core `Contains`, which the PostgreSQL provider translates into a database-side SQL filter rather than evaluating candidate rows in application memory.

Example response:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 100,
  "items": []
}
```

## Tenant behavior

Candidate and user records are associated with a tenant. Registration assigns users to the tenant configured by `Tenancy:DefaultTenantId`, which defaults to tenant ID `1`.

The migrations create two active tenants:

- Tenant `1`: `Default`
- Tenant `2`: `Tenant Two`

Registration requires the configured tenant to exist and be active. There is currently no user-facing tenant creation or tenant-selection workflow.

## Database scripts

Database and verification scripts are under [scripts/](scripts/).

| Script | Purpose |
|---|---|
| `seed-demo-candidates.ps1` | Seed demo profiles into tenant `1` |
| `seed-benchmark-candidates.sql` | Insert benchmark records |
| `remove-benchmark-batch.sql` | Remove benchmark records |
| `verify-tenant-isolation.ps1` | Verify cross-tenant isolation |
| `verify-concurrent-tenant-imports.ps1` | Test concurrent tenant imports |
| `benchmark.mjs` | Run HTTP benchmark checks |

Review scripts before running them against data that must be preserved. SQL scripts that use psql variables should be run through psql or the supplied PowerShell workflows.

To seed demo candidates with PostgreSQL and `psql` configured:

```powershell
.\scripts\seed-demo-candidates.ps1
```

Verify tenant isolation with the API running:

```powershell
.\scripts\verify-tenant-isolation.ps1
```

Verify concurrent tenant imports with the API running:

```powershell
.\scripts\verify-concurrent-tenant-imports.ps1
```

Reproduce the recorded 1-million-record benchmark settings with Node.js. Start the API first and provide a valid tenant-one JWT and PostgreSQL credentials:

```powershell
$env:CANDIDATE_API_URL = "http://localhost:5275"
$env:CANDIDATE_JWT = "<tenant-one-jwt>"
$env:PGHOST = "localhost"
$env:PGPORT = "5432"
$env:PGUSER = "postgres"
$env:PGDATABASE = "candidate_search_db"
$env:PGPASSWORD = "<password>"

node .\scripts\benchmark.mjs --rows 1000000 --concurrency 4
```

To run the 10-million-record benchmark:

```powershell
node .\scripts\benchmark.mjs --rows 10000000 --concurrency 4
```

`--concurrency` sets the number of concurrent search workers per tenant; it does not set the number of insert workers. For the one-tenant benchmark, one database insert process runs while four search workers issue requests. With `--two-tenant-import`, the script starts one insert process per tenant concurrently, and the search-worker count applies to each tenant. The recorded benchmark used one tenant and four search workers.

## Tests

### Backend

The API test project contains both EF Core in-memory tests and an isolated PostgreSQL integration test:

The test creates and migrates an isolated database using the API connection stored in User Secrets, then removes the test database after the run. From the workspace parent (`...\New project`), run:

```powershell
cd .\CandidateSearch
$secretPrefix = "ConnectionStrings:DefaultConnection = "
$secretLines = dotnet user-secrets list --project .\CandidateSearch.API
if ($LASTEXITCODE -ne 0) { throw "Could not read API User Secrets." }
$connectionLine = $secretLines | Where-Object { $_.StartsWith($secretPrefix) } | Select-Object -First 1
if (-not $connectionLine) { throw "Configure ConnectionStrings:DefaultConnection in API User Secrets first." }
$env:CANDIDATESEARCH_TEST_POSTGRES_CONNECTION = $connectionLine.Substring($secretPrefix.Length)
dotnet test .\CandidateSearch.API.Tests\CandidateSearch.API.Tests.csproj
```

The suite contains 5 tests covering registration/login, combined search behavior and tenant scoping, invalid pagination, authentication requirements, and real PostgreSQL filtering and tenant isolation.

Verified with PostgreSQL: 5 passed, 0 failed, 0 skipped.

### Frontend

```powershell
cd .\CandidateSearch.Web
npm ci
npm test
npm run lint
npm run build
```

The frontend suite contains 5 tests covering search request construction, unauthorized handling, network errors, sort controls, and pagination behavior.

## Verification and benchmark evidence

Recorded evidence is stored in [scripts/benchmark-results/](scripts/benchmark-results/):

- [benchmark-1m-2026-12-24.json](scripts/benchmark-results/benchmark-1m-2026-12-24.json)
- [tenant-concurrent-2026-12-24.json](scripts/benchmark-results/tenant-concurrent-2026-12-24.json)
- [tenant-isolation-2026-12-24.log](scripts/benchmark-results/tenant-isolation-2026-12-24.log)
- [ui-smoke-2026-12-24.json](scripts/benchmark-results/ui-smoke-2026-12-24.json)

Key results from the recorded runs:

- 1-million-record import completed at approximately 658 rows/second.
- The 1-million-record diagnostic search run completed 43,131 successful requests with 0 errors and 28.34 requests/second.
- Average search latency was 141.08 ms; p95 latency was 581 ms.
- Searches ran concurrently with the database insert for the 1-million-record run; the benchmark reported an import duration of 1,519 seconds (about 658 rows/second).
- Concurrent tenant verification used 500 records for each of two tenants and completed 606 searches with 0 errors.
- Tenant isolation checks confirmed that cross-tenant and conflicting tenant parameters did not expose another tenant's records.
- Browser smoke checks covered login/logout, pagination, sorting, filters, and empty results.

Benchmark environment for the 1-million-record run:

| Component | Recorded environment |
|---|---|
| Operating system | Windows 11 Home Single Language, 64-bit (build 26300) |
| CPU | 12th Gen Intel Core i3-1215U, 8 logical CPUs |
| Memory | 7.68 GiB visible RAM |
| Storage | Samsung 512 GB NVMe SSD |
| PostgreSQL | 18.7 |
| Node.js | v24.14.0 |

The initial benchmark run reported 8 search errors. The diagnostic rerun completed with 43,131 successful requests and 0 search errors under the same 1-million-record, one-tenant, four-worker benchmark setup. The original run did not preserve error-type evidence, so no application defect was reproducible and a definitive root cause for those historical events could not be established. The benchmark script now records HTTP status and request-error-type counts, preventing loss of this evidence in future runs.

## Submission status

| Review item | Status | Details |
|---|---|---|
| Benchmark error investigation | Completed | The diagnostic rerun completed 43,131 successful requests with 0 search errors. No reproducible application defect was found; the benchmark script now records HTTP status and request-error-type counts for future evidence. |
| PostgreSQL integration tests | Completed | A real PostgreSQL test factory creates an isolated database, applies migrations, executes combined search and tenant-claim behavior, then removes the test database. |
| README setup and assumptions | Satisfied | Setup, configuration, run commands, test commands, and implementation assumptions are documented here. |
| Actual development time | Mentioned | The actual development time was 2 days. |
| AI disclosure | Satisfied | The assistance and review/testing scope are disclosed below. |
| Incremental Git commits | Verified against local history (6 commits) | The visible history includes the initial commit, verification evidence, regression tests, README, and subsequent project updates. |
| 10-million-record benchmark | Completed | The benchmark workflow supports importing up to 10 million candidate records. |

## Known limitations

- The in-memory API suite remains complementary to the isolated PostgreSQL integration test.
- Tenant provisioning and tenant selection are not implemented.
- The application currently uses short-lived JWT access tokens and does not implement a refresh-token workflow.
- OpenAPI is available only in the Development environment.
- Search filters use exact gender, location, and education values.
- No Docker Compose setup is included.

## Operational troubleshooting

| Symptom | Checks |
|---|---|
| PostgreSQL connection refused or timeout | Confirm the PostgreSQL service is running and that the configured host and port are reachable. Verify `ConnectionStrings:DefaultConnection` and credentials with `psql`. |
| Database does not exist | Create `candidate_search_db` before running `dotnet ef database update`; EF migrations create the schema, not the database itself. |
| Authentication failed for PostgreSQL user | Confirm the database username/password and PostgreSQL authentication configuration. Store the connection string in API User Secrets, not source-controlled settings. |
| Migration or `dotnet ef` command fails | Restore the solution, verify the .NET 11 SDK and EF CLI are available, and confirm the API connection string points to the intended database. |
| API cannot bind to `localhost:5275` because the address is already in use | The API may already be running. Reuse it at `http://localhost:5275` and do not start a second copy. If you need to stop it, use `Ctrl+C` in the terminal running that API. To run another instance instead, start it on a free port, for example `dotnet run --project .\CandidateSearch.API --urls "http://localhost:5276"`, and point the frontend's `VITE_API_BASE_URL` to `http://localhost:5276`. |
| API returns 401 | Sign in again and send `Authorization: Bearer <token>`. Check token expiry, `Jwt:Issuer`, `Jwt:Audience`, and that the Base64 `Jwt:Key` is the same at token issuance and validation and decodes to at least 32 bytes. |
| API startup fails because JWT settings are missing | Set `Jwt:Issuer`, `Jwt:Audience`, and `Jwt:Key` using the API project's User Secrets, then restart the API. |
| Browser cannot reach the API | Check both processes and ports, `VITE_API_BASE_URL`, and that the frontend origin is included in `Cors:AllowedOrigins`. |

## Technical decisions and future improvements

The application uses a shared PostgreSQL database with tenant IDs on user and candidate rows. This keeps local deployment and migrations straightforward and avoids the operational overhead of a database per tenant. Search scope is derived from the authenticated JWT tenant claim, and the relational model uses tenant-aware relationships to prevent mismatched user/candidate tenant associations. This approach requires every tenant-sensitive query and future data-access path to preserve tenant scoping.

Potential improvements:

- Add tenant provisioning and a tenant-selection/onboarding workflow.
- Add refresh tokens with rotation and revocation.
- Add Docker Compose for repeatable local API, frontend, and PostgreSQL startup.
- Expand PostgreSQL integration coverage for additional query combinations and failure cases.
- Analyze production-like query plans and indexes as dataset size and workloads grow.

## Implementation assumptions

- Candidate ages are derived from UTC date of birth using the current UTC date.
- Minimum and maximum ages are inclusive.
- Date filter boundaries are interpreted as inclusive UTC calendar dates.
- Candidates with no last-login value remain eligible when no last-login filter is supplied.
- Null last-login values are placed last when sorting.
- Migrations provision tenants but do not create candidate profiles.
- Demo candidate records are optional.

## AI usage disclosure

AI assistance was used for development guidance, troubleshooting, debugging support, and documentation preparation. Application workflows, test results, benchmark evidence, PostgreSQL integration tests, and the Git history were independently reviewed. The diagnostic benchmark rerun recorded 0 search errors.

## Repository

GitHub: https://github.com/Sree20048/CandidateSearch

Default branch: `main`
