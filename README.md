# CandidateSearch

## 1. Project Overview

CandidateSearch is a full-stack candidate search application developed as part of a Machine Test Engineering Assessment.

The application provides a platform for searching and filtering candidate profiles using multiple criteria. It consists of an ASP.NET Core Web API, a React-based frontend, and a PostgreSQL database.

The primary objective is to implement secure authentication, efficient database-level searching, flexible filtering, sorting, pagination, and a user-friendly interface.

## 2. Technology Stack

| Component | Technology |
|---|---|
| Backend | ASP.NET Core Web API |
| Programming Language | C# |
| Frontend | React |
| Frontend Language | TypeScript |
| Database | PostgreSQL |
| Database Query Language | SQL |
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
├── CandidateSearch.Web/
│   ├── src/
│   └── package.json
│
├── scripts/
│   ├── benchmark.mjs
│   ├── seed-benchmark-candidates.sql
│   ├── remove-benchmark-batch.sql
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
- Token expiration validation.
- Issuer and audience validation.
- Protected candidate endpoints.
- Unauthorized access handling.
- User identification through JWT claims.

Example authorization header:

```http
Authorization: Bearer <JWT_TOKEN>
```

**Implementation and verification:** The API validates the JWT signature, issuer, audience, and expiration. Candidate search requires authentication. Login and authenticated search were exercised in the browser smoke check; dedicated negative-token automated tests are not included.

### 4.3 Candidate Search

The candidate search functionality retrieves candidate profiles through the API.

Example:

```http
GET /api/candidates/search?page=1&pageSize=20
```

The logged-in candidate is excluded from their own search results.

### 4.4 Search Filters

The application supports the following assessment search criteria:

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
GET /api/candidates/search?education=BTech,MTech,MBA
```

**Created Date Filter**

```http
GET /api/candidates/search?createdFrom=2026-09-01&createdTo=2026-09-22
```

**Last Login Date Filter**

```http
GET /api/candidates/search?lastLoginFrom=2026-09-01&lastLoginTo=2026-09-22
```

Optional filters are combined when multiple criteria are supplied.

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

### 4.6 Pagination

Pagination is used to retrieve candidate records in manageable pages.

Example:

```http
GET /api/candidates/search?page=1&pageSize=20
```

Response structure:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 100,
  "items": []
}
```

Pagination controls provide:

- Previous page navigation.
- Next page navigation.
- Disabling Previous on the first page.
- Disabling Next on the last page.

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
- Search and Reset buttons.
- Candidate results table.
- Pagination controls.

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
- Supporting candidate search operations.
- Applying search filters.
- Sorting candidate records.
- Pagination and record counting.

Database scripts are maintained in the `scripts/` directory.

SQL scripts were tested against the local PostgreSQL database. Temporary test records were inserted successfully and removed during cleanup.

## 6. Performance and Benchmark Testing

Benchmark testing was performed to evaluate the database-related operations and identify errors.

### Initial Benchmark

- Initial benchmark execution reported 8 errors.
- The cause remains unknown; these errors were not reproduced in the diagnostic rerun.
- The initial run did not preserve per-status or request-error-type counts, so the original failures cannot be classified retrospectively.

### Subsequent Benchmark

- Diagnostic 1M run: 1,000,000 rows imported in 1,519 seconds (658 rows/second).
- Search phase: 43,131 successful requests, 28.34 requests/second, 141.08 ms average latency, 581 ms p95 latency, and 0 errors.

### Tenant Concurrency and UI Checks

- Two tenants with 500 imported rows each: 606 successful searches, 549.13 requests/second, 6.82 ms average latency, 9.71 ms p95 latency, and 0 errors.
- Tenant isolation passed: a tenant's search returned only its own candidates, including when a conflicting `tenantId` query parameter was supplied.
- Browser smoke check passed for login/logout, pagination boundaries/navigation, age sorting, age/gender/location/education/date filters, and empty results using 25 temporary profiles.

Evidence:

- [1M benchmark results](./scripts/benchmark-results/benchmark-1m-2026-12-24.json)
- [Tenant concurrency results](./scripts/benchmark-results/tenant-concurrent-2026-12-24.json)
- [Tenant isolation check](./scripts/benchmark-results/tenant-isolation-2026-12-24.log)
- [UI smoke-check results](./scripts/benchmark-results/ui-smoke-2026-12-24.json)

### 10 Million Records Benchmark

The largest dataset tested was 1 million candidates. The optional 10-million-record benchmark was not performed.

### Benchmark Limitations

- The cause of the initial 8 errors is unknown because the errors did not recur.
- The benchmark script now records HTTP status and request-error-type counts to help classify any future reproduction.
- The optional 10M record test was not performed.

## 7. Multi-Tenancy

Multi-tenancy is an assessment requirement intended to ensure that multiple organizations can use the application independently.

Expected requirements:

- Support at least two tenants.
- Associate users with their respective tenants.
- Associate candidate records with tenants.
- Restrict candidate searches to the authenticated user's tenant.
- Prevent cross-tenant data access.
- Verify isolation during concurrent imports.

**Implementation and verification:** Users and candidates carry tenant IDs, and candidate searches scope results to the authenticated tenant. The cross-tenant request check and concurrent two-tenant import/search check passed (evidence linked above). Registration currently assigns the configured default tenant; tenant selection/provisioning is not exposed as a user-facing workflow.

## 8. Operational Runbook

### 8.1 Prerequisites

Install the following development tools:

- .NET SDK compatible with the project.
- Node.js and npm.
- PostgreSQL.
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

1. Start PostgreSQL and create the required database.
2. Configure `ConnectionStrings:DefaultConnection` using a local user secret or environment variable.
3. Configure `Jwt:Issuer`, `Jwt:Audience`, and `Jwt:Key`. `Jwt:Key` must be Base64-encoded and decode to at least 32 bytes.
4. After restoring the solution packages, apply EF Core migrations with `dotnet ef database update --project CandidateSearch.API` (see section 8.4).
5. Verify database connectivity.

Keep database passwords and JWT signing secrets outside source control. For local development, use .NET user secrets from the repository root, for example:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=<your-database>;Username=postgres;Password=<your-password>" --project CandidateSearch.API
dotnet user-secrets set "Jwt:Issuer" "CandidateSearch" --project CandidateSearch.API
dotnet user-secrets set "Jwt:Audience" "CandidateSearch" --project CandidateSearch.API
dotnet user-secrets set "Jwt:Key" "<base64-encoded-random-key-of-at-least-32-bytes>" --project CandidateSearch.API
```

### 8.4 Run the Backend

The following commands assume a new PowerShell terminal starts in `C:\Users\sreej\Downloads\Test`.

```powershell
cd .\CandidateSearch
dotnet restore .\CandidateSearch.slnx
dotnet ef database update --project .\CandidateSearch.API
dotnet build .\CandidateSearch.slnx
dotnet run --project .\CandidateSearch.API --urls "http://localhost:5275"
```

Leave this terminal open while using the application. If port 5275 is already in use, the API is already running; do not start a second instance.

### 8.5 Run the Frontend

Open a second PowerShell terminal, starting in `C:\Users\sreej\Downloads\Test`, and run:

```powershell
cd .\CandidateSearch\CandidateSearch.Web
npm install
$env:VITE_API_BASE_URL = "http://localhost:5275"
npm run dev -- --port 5173 --strictPort
```

Open `http://localhost:5173`. Keep both terminals open while using the application. If port 5173 is already in use, use the existing frontend instance; do not switch to another port because the API CORS policy allows `localhost:5173`.

### 8.6 Database Script Execution

Navigate to the scripts directory and execute the relevant SQL scripts using the configured PostgreSQL connection.

Verify:
- Successful database connection.
- Successful script execution.
- Correct insertion and cleanup of test records.

### 8.7 Run Regression Tests

From the repository root, run the API regression suite:

```powershell
dotnet test CandidateSearch.API.Tests\CandidateSearch.API.Tests.csproj
```

The API tests run with an isolated EF Core in-memory database; they do not require PostgreSQL.
Close a running API process before building tests on Windows if its executable is locked.

Run the frontend regression tests and checks:

```powershell
cd CandidateSearch.Web
npm ci
npm test
npm run lint
npm run build
```

### 8.8 Troubleshooting

| Issue | Recommended investigation |
|---|---|
| Database connection failure | Verify host, port, database and credentials |
| API startup failure | Check .NET SDK and application configuration |
| Frontend startup failure | Verify Node.js and npm dependencies |
| JWT authorization failure | Check token validity and configuration |
| Search returns no records | Verify filters and database records |
| Pagination issues | Check page and pageSize values |
| Benchmark errors | Inspect execution logs and database state |

## 9. Technical Decisions and Trade-offs

### Backend

ASP.NET Core Web API provides a structured approach to building HTTP endpoints and separating application responsibilities.

### Database

PostgreSQL provides relational data storage and supports filtering, sorting and pagination at the database level.

### Frontend

React provides reusable UI components and state-based rendering for candidate search operations.

### Version Control

Git and GitHub are used to maintain source code and provide repository-based project submission.

## 10. Development Time

Approximate development time: **2 hours**.

## 11. Current Limitations and Future Improvements

The following items remain:

1. The root cause of the original 8 benchmark errors is still unknown; a diagnostic rerun had 0 errors.
2. The optional 10-million-record benchmark was not performed.
3. Tenant registration uses a configured default tenant; there is no user-facing tenant provisioning or tenant-selection flow.
4. Expand automated coverage for provider-specific PostgreSQL behavior, additional JWT failures, and edge cases. Current tests use an isolated EF Core in-memory database for the API and cover the frontend API client and search screen.
5. Continue making incremental Git commits as development proceeds.

## 12. Repository

GitHub Repository:

https://github.com/Sree20048/CandidateSearch

Default branch: `main`

## 13. AI Usage Disclosure

AI assistance was used for selected development guidance, troubleshooting and documentation preparation.

The implementation, configuration, test results and remaining limitations should be independently reviewed and verified before submission.

---

**Project:** CandidateSearch

**Assessment:** Candidate Search Engineering Machine Test

**Status:** Core development and testing performed; additional verification and documentation improvements remain.