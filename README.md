# CandidateSearch

## 1. Project Overview

CandidateSearch is a full-stack candidate search application developed as part of a Machine Test Engineering Assessment.

The application provides a platform for searching and filtering candidate profiles using multiple criteria. It consists of an ASP.NET Core Web API, a React-based frontend, and a PostgreSQL database.

The primary objective is to implement secure authentication, efficient database-level searching, flexible filtering, sorting, pagination, multi-tenant data isolation, and a user-friendly interface.

## 2. Technology Stack

| Component | Technology |
|---|---|
| Backend | ASP.NET Core Web API |
| Programming Language | C# |
| Frontend | React |
| Frontend Language | TypeScript |
| Database | PostgreSQL |
| Database Query Language | SQL |
| ORM | Entity Framework Core |
| Authentication | JWT |
| Version Control | Git |
| Repository Hosting | GitHub |

## 3. Project Structure

```text
CandidateSearch/
│
├── CandidateSearch.API/
│   ├── Controllers/
│   ├── Models/
│   ├── Data/
│   ├── Migrations/
│   ├── Properties/
│   ├── Program.cs
│   └── CandidateSearch.API.csproj
│
├── CandidateSearch.API.Tests/
│   └── CandidatesApiTests.cs
│
├── CandidateSearch.Web/
│   ├── src/
│   └── package.json
│
├── scripts/
│   ├── benchmark.mjs
│   ├── seed-benchmark-candidates.sql
│   ├── seed-demo-candidates.ps1
│   ├── remove-benchmark-batch.sql
│   ├── verify-tenant-isolation.ps1
│   ├── verify-concurrent-tenant-imports.ps1
│   └── benchmark-results/
│
├── .gitignore
├── CandidateSearch.slnx
├── README.md
└── .vscode/
```

## 4. Core Features

### 4.1 User Registration and Login

The application includes user registration and login functionality.

Implemented behavior:

- User registration using email and password.
- Email uniqueness validation.
- Secure password hashing.
- Login credential validation.
- JWT token generation after successful authentication.
- Login failure handling.

### 4.2 JWT Authentication and Authorization

JWT (JSON Web Token) is used as the authentication mechanism required by the assessment.

Implemented security behavior:

- Bearer token authentication.
- Token signature validation.
- Token expiration validation.
- Issuer and audience validation.
- Protected candidate endpoints.
- Unauthorized access handling.
- User identification through JWT claims.

Example authorization header:

```http
Authorization: Bearer <JWT_TOKEN>
```

**Implementation and verification:**

The API validates the JWT signature, issuer, audience, and expiration. Candidate search requires authentication.

Automated API tests cover registration, login, search filtering and tenant scoping, invalid pagination, and authentication requirements. The API regression suite currently has 4 tests.

### 4.3 Candidate Search

The candidate search functionality retrieves candidate profiles through the API.

Example:

```http
GET /api/candidates/search?page=1&pageSize=20
```

The logged-in candidate is excluded from their own search results.

Candidate search is scoped to the authenticated user's tenant.

### 4.4 Search Filters

The application supports the following assessment search criteria.

**Age Filter**

```http
GET /api/candidates/search?minAge=25&maxAge=32
```

**Gender Filter**

```http
GET /api/candidates/search?gender=Female
```

**Location Filter**

```http
GET /api/candidates/search?location=Kochi
```

**Education Multi-Select Filter**

```http
GET /api/candidates/search?education=B.Tech,M.Tech,MBA
```

**Created Date Filter**

```http
GET /api/candidates/search?createdFrom=2026-09-01&createdTo=2026-09-22
```

**Last Login Date Filter**

```http
GET /api/candidates/search?lastLoginFrom=2026-09-01&lastLoginTo=2026-09-22
```

Optional filters can be combined when multiple criteria are supplied.

**Last Login null handling:**

- When a last-login date filter is supplied, candidates with `lastLoginAt = null` are excluded.
- When no last-login date filter is supplied, candidates with a null last-login value remain eligible for the search.
- When sorting by last login date, null values are placed last.

### 4.5 Sorting

Candidate records can be sorted based on supported fields.

Supported assessment sorting fields:

- Age
- Created Date
- Last Login Date

Example:

```http
GET /api/candidates/search?sortBy=lastLoginAt&sortOrder=desc
```

Default sorting:

```text
sortBy = createdAt
sortOrder = desc
```

Both ascending and descending sorting are supported for the implemented sorting fields.

### 4.6 Pagination

Pagination is used to retrieve candidate records in manageable pages.

Example:

```http
GET /api/candidates/search?page=1&pageSize=20
```

Example response structure:

```json
{
&#x20; "page": 1,
&#x20; "pageSize": 20,
&#x20; "totalCount": 100,
&#x20; "items": []
}
```

Pagination controls provide:

- Previous page navigation.
- Next page navigation.
- Disabling Previous on the first page.
- Disabling Next on the last page.
- Display of paginated candidate results.

### 4.7 Frontend Functionality

The frontend provides the user interface for interacting with the candidate search API.

Implemented screens and controls:

- Login screen.
- Candidate search screen.
- Age range selection.
- Gender selection.
- Location search.
- Education multi-select.
- Created date range.
- Last login date range.
- Sorting controls.
- Search and Reset buttons.
- Candidate results table.
- Pagination controls.
- Loading and error states.
- Empty search result handling.

### 4.8 API Error Handling

The frontend handles:

- Loading states.
- API errors.
- Network failures.
- Unauthorized responses (401).
- Empty search results.
- Invalid or expired JWT tokens.

## 5. Database Integration

PostgreSQL is used as the application's relational database.

Database responsibilities include:

- Storing candidate information.
- Maintaining user information.
- Maintaining tenant information.
- Supporting candidate search operations.
- Applying search filters.
- Sorting candidate records.
- Pagination and record counting.
- Maintaining tenant-specific candidate data.

Entity Framework Core is used for database access and migrations.

Search filtering, sorting, and pagination are performed through database queries rather than retrieving the entire candidate dataset into application memory.

Database scripts are maintained in the `scripts/` directory.

SQL scripts were tested against the local PostgreSQL database. Temporary test records were inserted successfully and removed during cleanup.

## 6. Performance and Benchmark Testing

Benchmark testing was performed to evaluate database-related operations, search performance, concurrent requests, and error handling.

### 6.1 Test Environment

The benchmark environment included:

| Component | Configuration |
|---|---|
| Operating System | Windows 11 Home Single Language, 64-bit |
| Processor | 12th Gen Intel Core i3-1215U |
| Visible RAM | 7.68 GiB |
| Storage | Samsung NVMe SSD, 512 GB |
| Database | PostgreSQL 18.7 |
| Backend | ASP.NET Core Web API |
| Benchmark Script | Node.js |

### 6.2 Initial Benchmark

- Initial benchmark execution reported 8 errors.
- The cause remains unknown.
- These errors were not reproduced in the subsequent diagnostic rerun.
- The initial run did not preserve per-status or request-error-type counts, so the original failures cannot be classified retrospectively.

### 6.3 Subsequent 1-Million-Record Benchmark

The diagnostic benchmark tested a dataset containing 1,000,000 candidate records.

**Data import results:**

| Metric | Result |
|---|---:|
| Records imported | 1,000,000 |
| Import duration | 1,519 seconds |
| Import rate | Approximately 658 rows/second |

**Search performance results:**

| Metric | Result |
|---|---:|
| Successful search requests | 43,131 |
| Throughput | 28.34 requests/second |
| Average latency | 141.08 ms |
| p95 latency | 581 ms |
| Errors | 0 |

### 6.4 Tenant Concurrency and UI Checks

A concurrent tenant test was performed using two tenants with 500 imported candidate records each.

| Metric | Result |
|---|---:|
| Tenants tested | 2 |
| Records per tenant | 500 |
| Successful searches | 606 |
| Throughput | 549.13 requests/second |
| Average latency | 6.82 ms |
| p95 latency | 9.71 ms |
| Errors | 0 |

**Tenant isolation verification:**

- A tenant's search returned only its own candidate records.
- A conflicting `tenantId` query parameter did not allow access to another tenant's records.
- The tenant isolation check passed.

**Browser smoke testing:**

The following operations were tested:

- Login and logout.
- Pagination boundaries and navigation.
- Age sorting.
- Age filtering.
- Gender filtering.
- Location filtering.
- Education filtering.
- Date filtering.
- Empty search results using 25 temporary profiles.

### 6.5 Benchmark Evidence

The following evidence files are maintained in the repository:

- [1M benchmark results](./scripts/benchmark-results/benchmark-1m-2026-12-24.json)
- [Tenant concurrency results](./scripts/benchmark-results/tenant-concurrent-2026-12-24.json)
- [Tenant isolation check](./scripts/benchmark-results/tenant-isolation-2026-12-24.log)
- [UI smoke-check results](./scripts/benchmark-results/ui-smoke-2026-12-24.json)

### 6.6 Benchmark Scope

The 1-million-record benchmark is the selected performance test for this
submission. A 10-million-record benchmark was not run and is not planned.

### 6.7 Benchmark Limitations

- The cause of the initial 8 benchmark errors remains unknown.
- The diagnostic 1M rerun completed with 0 errors.
- The benchmark script was updated to record HTTP status and request-error-type counts to help classify future failures.

## 7. Multi-Tenancy

Multi-tenancy is an assessment requirement intended to ensure that multiple organizations can use the application independently.

### 7.1 Requirements

- Support at least two tenants.
- Associate users with their respective tenants.
- Associate candidate records with tenants.
- Restrict candidate searches to the authenticated user's tenant.
- Prevent cross-tenant data access.
- Verify isolation during concurrent imports.

### 7.2 Implementation

Users and candidates carry tenant IDs.

Candidate search operations are scoped using the tenant identity obtained from the authenticated user rather than trusting a tenant ID supplied by the client.

This prevents a user from accessing another tenant's candidate records by changing a request parameter.

### 7.3 Verification

The following checks were performed:

- Two tenants were used for concurrent import and search testing.
- Each tenant imported its own candidate records.
- Search results were checked for tenant-specific isolation.
- A conflicting `tenantId` query parameter was tested.
- The concurrent tenant import/search check completed with 0 errors.

The corresponding evidence files are linked in Section 6.5.

### 7.4 Current Limitation

Registration currently assigns the configured default tenant.

A user-facing tenant provisioning or tenant-selection workflow is not implemented.

## 8. Operational Runbook

This section explains how to configure, run, test, and verify the application.

### 8.1 Prerequisites

Install the following development tools:

- .NET 11 SDK (the projects target `net11.0`).
- Node.js and npm.
- PostgreSQL.
- The `dotnet-ef` command-line tool, version 11.0.1 or compatible.
- PostgreSQL command-line tools (`psql`) if using the demo seed script.
- Visual Studio Code.
- Git.

### 8.2 Clone the Repository

```bash
git clone https://github.com/Sree20048/CandidateSearch.git
```

Navigate into the project:

```bash
cd CandidateSearch
```

### 8.3 Database Configuration

1. Start PostgreSQL.
2. Create the required database.
3. Configure the database connection string.
4. Configure JWT issuer, audience, and signing key.
5. Apply Entity Framework Core migrations.
6. Verify database connectivity.

The application uses the following configuration keys:

```text
ConnectionStrings:DefaultConnection
Jwt:Issuer
Jwt:Audience
Jwt:Key
```

Keep database passwords and JWT signing secrets outside source control.

For local development, .NET user secrets can be configured from the repository root.
The API project already defines a User Secrets ID. Replace the placeholders below
with values for your local PostgreSQL instance; the JWT key must be Base64-encoded
and decode to at least 32 bytes.

Example:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=<your-database>;Username=postgres;Password=<your-password>" --project CandidateSearch.API

dotnet user-secrets set "Jwt:Issuer" "CandidateSearch.API" --project CandidateSearch.API

dotnet user-secrets set "Jwt:Audience" "CandidateSearch.Client" --project CandidateSearch.API

dotnet user-secrets set "Jwt:Key" "<base64-encoded-random-key-of-at-least-32-bytes>" --project CandidateSearch.API
```

The JWT key must be Base64-encoded and decode to at least 32 bytes.

Do not commit actual credentials or signing keys.

Install the EF Core command-line tool if it is not already available:

```powershell
dotnet tool install --global dotnet-ef --version 11.0.1
```

### 8.4 Run the Backend

Open a PowerShell terminal in the directory containing the `CandidateSearch` folder.

Run:

```powershell
cd .\CandidateSearch

dotnet restore .\CandidateSearch.slnx

dotnet ef database update --project .\CandidateSearch.API

dotnet build .\CandidateSearch.slnx

dotnet run --project .\CandidateSearch.API --urls "http://localhost:5275"
```

The backend runs at:

```text
http://localhost:5275
```

Leave this terminal open while using the application.

If port 5275 is already in use, check whether the API is already running before starting another instance.

### 8.5 Run the Frontend

Open a second PowerShell terminal in the directory containing the `CandidateSearch` folder.

Run:

```powershell
cd .\CandidateSearch\CandidateSearch.Web

npm install

$env:VITE_API_BASE_URL = "http://localhost:5275"

npm run dev -- --port 5173 --strictPort
```

Open the frontend in a browser:

```text
http://localhost:5173
```

Keep both the backend and frontend terminals open while using the application.

The API CORS configuration allows the frontend origin at `localhost:5173`.

### 8.6 Database Script Execution

Database scripts are maintained in:

```text
CandidateSearch/scripts/
```

Available scripts include:

| Script | Purpose |
|---|---|
| `seed-demo-candidates.ps1` | Demo candidate seeding workflow |
| `seed-benchmark-candidates.sql` | Benchmark candidate data |
| `remove-benchmark-batch.sql` | Benchmark data cleanup |
| `verify-tenant-isolation.ps1` | Tenant isolation verification |
| `verify-concurrent-tenant-imports.ps1` | Concurrent tenant import verification |
| `benchmark.mjs` | Benchmark execution script |

Use the appropriate script for the intended operation and the configured PostgreSQL connection.

**Important:** Some SQL scripts use `psql`-specific variables. They should be executed using the intended PostgreSQL command-line workflow rather than pasted directly into a generic SQL editor.

The migrations create two active tenants (`Default` and `Tenant Two`); they do not
create candidate profiles. Demo candidate data is optional. With PostgreSQL
configured, the API running locally, and `psql` on `PATH`, run the demo seeding
workflow from the repository root:

```powershell
.\scripts\seed-demo-candidates.ps1
```

The script uses the API's `ConnectionStrings:DefaultConnection` User Secret and
populates demo profiles in tenant 1. Review the script before running it against
any database containing data you need to preserve.

After seeding or cleanup, verify:

- Successful database connection.
- Successful script execution.
- Correct insertion of test records.
- Correct tenant association.
- Correct cleanup of temporary records.

### 8.7 Run Regression Tests

**Backend API tests**

From the repository root:

```powershell
dotnet test .\CandidateSearch.API.Tests\CandidateSearch.API.Tests.csproj
```

The API regression tests use an isolated EF Core in-memory database and do not require a PostgreSQL connection.

Verified on 2026-12-28:

```text
Passed: 4
Failed: 0
```

**Frontend tests and checks**

From the repository root:

```powershell
cd .\CandidateSearch.Web

npm ci

npm test

npm run lint

npm run build
```

Verified on 2026-12-28:

- Frontend tests: 5 passed.
- Lint: passed.
- Production build: passed.

PostgreSQL-specific integration testing remains an area for additional verification. Passing in-memory API tests does not replace provider-specific PostgreSQL integration tests.

### 8.8 Troubleshooting

| Issue | Recommended investigation |
|---|---|
| Database connection failure | Verify PostgreSQL service, host, port, database and credentials. |
| API startup failure | Check the installed .NET SDK and application configuration. |
| Frontend startup failure | Verify Node.js, npm and frontend dependencies. |
| JWT authorization failure | Check token validity, issuer, audience and signing-key configuration. |
| Search returns no records | Verify filters, tenant association and database records. |
| Pagination issues | Check page and pageSize values and the total result count. |
| Port already in use | Check whether an existing API or frontend process is running. |
| Benchmark errors | Inspect benchmark JSON evidence, request status counts and database state. |
| SQL variable syntax errors | Run psql-specific scripts through the intended psql workflow. |

## Submission Status and Assumptions

### Completion status

| Area | Status | Notes |
|---|---|---|
| Candidate search API and React frontend | Completed | Authentication, search filters, sorting, pagination, and the search UI are implemented. |
| Tenant isolation | Completed with a limitation | Search is scoped to the authenticated tenant; registration uses the configured default tenant and there is no tenant provisioning/selection flow. |
| Automated checks | Partially completed | The recorded API and frontend checks are listed in Section 8.7. API tests use EF Core InMemory; PostgreSQL-specific integration tests are still needed. |
| Performance verification | Completed at the selected scale | The 1-million-record benchmark and tenant checks are recorded above. The initial benchmark's 8 errors were not reproduced in the diagnostic rerun; their root cause remains unknown. No 10-million-record run is planned. |
| OpenAPI | Completed, basic | Development exposes the generated document at `/openapi/v1.json`; a Swagger UI is not configured. |
| Search query tests | Partially completed | The API tests cover combined filters, sorting, pagination, and tenant scoping, but do not exhaustively cover query edge cases. |
| Docker Compose, refresh tokens, debounced search, and URL-synced filters | Not attempted | These optional bonus features are not present. |

### Assumptions

- Candidate age is derived from date of birth using the current UTC date; supplied minimum and maximum ages are inclusive.
- Date-only filter boundaries are interpreted as UTC calendar dates, with both ends of each range inclusive.
- Gender, location, and education filters use exact values; location substring matching is not implemented.
- Since tenant onboarding requirements are not defined, new registrations are assigned to `Tenancy:DefaultTenantId` (default `1`). The authenticated tenant claim, not a client-supplied tenant query parameter, controls search scope.
- Migrations provision tenants but not candidate records. Demo records are optional and can be loaded with the script above.
- The OpenAPI document is available only in the Development environment.

## 9. Technical Decisions and Trade-offs

### 9.1 Backend

ASP.NET Core Web API provides a structured approach to building HTTP endpoints and separating application responsibilities.

It supports authentication, authorization, request handling, and integration with Entity Framework Core.

### 9.2 Database

PostgreSQL provides relational data storage and supports filtering, sorting, and pagination at the database level.

Database-level query execution avoids loading the complete candidate dataset into application memory for every search.

### 9.3 Frontend

React provides reusable UI components and state-based rendering for candidate search operations.

TypeScript helps maintain structured data handling between frontend components and API responses.

### 9.4 Authentication

JWT-based authentication provides stateless token-based access to protected API endpoints.

Token validation includes signature, issuer, audience, and expiration checks.

### 9.5 Multi-Tenancy

Tenant scoping is based on the authenticated user's tenant identity.

This approach prevents client-supplied tenant parameters from being treated as the authority for data access.

The current implementation uses a configured default tenant during registration. A complete tenant provisioning workflow remains a possible improvement.

### 9.6 Version Control

Git and GitHub are used to maintain source code and provide repository-based project submission.

## 10. Development Time

Actual time spent on development: **1 day**.

With more time, I would investigate the unreproduced initial benchmark errors and
add PostgreSQL-backed integration coverage. I would then consider the optional
refresh-token, debounced/URL-synced search, and Docker Compose work.

## 11. Current Limitations and Future Improvements

The following items remain or can be improved:

1. **Initial benchmark errors:** The original benchmark reported 8 errors. Their root cause remains unknown because they were not reproduced in the diagnostic rerun.

2. **Tenant provisioning:** Registration currently uses a configured default tenant. A user-facing tenant creation and selection workflow can be added.

3. **PostgreSQL integration tests:** Expand automated testing to cover provider-specific PostgreSQL behaviour, database query execution, and additional edge cases.

4. **Search test coverage:** Add further tests for combinations of filters, sorting, pagination boundaries, null values, and invalid inputs.

5. **Performance improvements:** Analyse the 1-million-record benchmark and consider query-plan analysis, indexing improvements, and database tuning where appropriate.

6. **Incremental Git history:** Continue maintaining meaningful commits as further development and verification are completed.

## 12. Repository

GitHub Repository:

[https://github.com/Sree20048/CandidateSearch](https://github.com/Sree20048/CandidateSearch)

Default branch:

```text
main
```

## 13. AI Usage Disclosure

AI assistance was used for development guidance, troubleshooting, debugging
support, and documentation preparation. I independently reviewed and tested the
application workflows and examined the reported test and benchmark results. The
API regression tests, frontend tests, lint checks, and production build were
executed successfully as reported. Some areas, including PostgreSQL-specific
integration testing and the root cause of the initial benchmark errors, remain
subject to further verification.

This README update was also AI-assisted; no application source code was changed
as part of this documentation update.

The reported test and benchmark results are based on the executions described in this README. The 1-million-record benchmark is the selected scale; no 10-million-record benchmark is planned.

---

**Project:** CandidateSearch

**Assessment:** Candidate Search Engineering Machine Test

**Status:** Backend and frontend implemented in separate projects; API and frontend checks passed; 1-million-record benchmark and tenant isolation checks completed; initial benchmark errors were not reproduced but their cause is unknown; PostgreSQL-specific integration testing remains.