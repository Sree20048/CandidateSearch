# Candidate Search

A candidate-search assessment implementation using ASP.NET Core, PostgreSQL, EF Core, JWT, and React with TypeScript.

## Requirements

- .NET SDK 11
- PostgreSQL 18 (other supported PostgreSQL versions should also work)
- Node.js 24 and npm
- `psql` available on `PATH` for tenant verification and benchmarking

## Local setup

From the `CandidateSearch` directory, create the database if it does not already exist:

```powershell
psql -U postgres -d postgres -c "CREATE DATABASE candidate_search_db;"
```

In the API project directory, store the database connection string in User Secrets. Enter the same password that works when connecting with `psql`; do not type the placeholder literally and do not commit credentials.

```powershell
cd CandidateSearch.API
dotnet user-secrets init
$securePassword = Read-Host "PostgreSQL password" -AsSecureString
$plainPassword = [System.Net.NetworkCredential]::new("", $securePassword).Password
$connectionString = "Host=localhost;Port=5432;Database=candidate_search_db;Username=postgres;Password=$plainPassword"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" $connectionString
Remove-Variable securePassword, plainPassword, connectionString
```

Generate and store a private JWT signing key in User Secrets:

```powershell
$bytes = New-Object byte[] 64
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes))
$rng.Dispose()
Remove-Variable bytes, rng
```

Install the EF migration tool if it is not installed, apply migrations, and run the API:

```powershell
dotnet tool install --global dotnet-ef --version 11.0.1
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5275`. Development intentionally allows HTTP so the local Vite app can call the API without an HTTPS redirect-port warning. HTTPS redirection remains enabled outside Development. The migrations create `tenants`, `users`, and `candidates`, and seed tenant IDs 1 (`Default`) and 2 (`Tenant Two`).

In a second terminal:

```powershell
cd CandidateSearch\CandidateSearch.Web
npm install
Copy-Item .env.example .env.local
npm run dev
```

Open `http://localhost:5173`. The Vite app uses `VITE_API_BASE_URL` from `.env.local`; the default is `http://localhost:5275`. API CORS allows the two local Vite origins in `appsettings.json`. Set `Cors:AllowedOrigins` appropriately for any other deployment origin.

For PostgreSQL SQL-file syntax support in VS Code, install the recommended extensions shown when opening this workspace. The workspace associates `.sql` files with the PostgreSQL language mode so PostgreSQL-specific syntax is not checked by a generic SQL parser. Configure any database-connection settings in your personal VS Code settings; do not commit passwords.

### Add demo profiles

With the API running and the database connection saved in User Secrets, run this from the `CandidateSearch` directory:

```powershell
.\scripts\seed-demo-candidates.ps1
```

The script registers five sample accounts in tenant 1 with randomly generated passwords, then fills in their profile fields using the local database connection. It does not print or save those passwords; the accounts are only for search demos. The script is safe to rerun and refreshes the same profiles. Sign in with your own account, then search with filters such as `Female`, `Kochi`, and `M.Tech` to see a match. Clear the filters to see all five profiles. The search API excludes the signed-in candidate.

## API usage

Register at `POST /api/auth/register`:

```json
{
  "email": "user@example.com",
  "password": "Password@123"
}
```

Passwords need at least 12 characters, including uppercase and lowercase letters, a number, and a symbol. Passwords are stored as ASP.NET Core Identity hashes. Registration assigns the account to the configured default tenant (`Tenancy:DefaultTenantId`, default 1).

Log in at `POST /api/auth/login` with the same email and password. The response includes a one-hour JWT and `expiresIn: 3600`. The token carries candidate and tenant claims. Candidate search requires `Authorization: Bearer <token>`.

Example:

```text
GET /api/candidates/search?page=1&pageSize=20&minAge=25&maxAge=32&gender=Female&location=Kochi&education=B.Tech,M.Tech,MBA&createdFrom=2026-09-01&createdTo=2026-09-22&lastLoginFrom=2026-09-01&lastLoginTo=2026-09-22&sortBy=lastLoginAt&sortOrder=desc
```

Filters, count, sorting, and pagination are applied by the PostgreSQL query. A last-login date filter excludes candidates whose `last_login_at` is null. The authenticated candidate and tenant are read from validated JWT claims; a request parameter cannot select another tenant.

The React app provides login/registration, age/gender/location/education/date filters, sorting, pagination, loading and error feedback, an explicit empty state, and clears stored credentials after a 401. It stores the access token in local storage for this assessment; a production app should consider a secure, HttpOnly cookie and a suitable CSRF strategy.

## Tenant isolation verification

Keep the API running with the default tenant configuration, then run this from the `CandidateSearch` directory:

```powershell
.\scripts\verify-tenant-isolation.ps1
```

The script creates temporary accounts, moves the second pair to the seeded second tenant using the local database admin connection, logs both callers in, and searches with deliberately conflicting `tenantId` query parameters. It verifies that each signed tenant claim returns only its tenant's test candidate, then removes the temporary accounts. The registration contract has no tenant selector, so registrations use the configured default tenant; tenant assignment for provisioning/imports is an administrative operation.

To verify imports running concurrently for both tenants while searches are in flight:

```powershell
.\scripts\verify-concurrent-tenant-imports.ps1 -RowsPerTenant 500 -SearchConcurrencyPerTenant 2
```

This helper creates temporary login accounts for both tenants, starts two PostgreSQL seed processes concurrently, runs authenticated searches for each tenant, verifies that each API token sees exactly its own imported batch and zero records from the other batch, and cleans up the test data.

## Scalability benchmarking

Create a login token for an account in the tenant to benchmark, then set it in the current PowerShell session. `PGPASSWORD` is used by `psql`; it is never stored in the repository.

```powershell
$env:CANDIDATE_API_URL = "http://localhost:5275"
$env:CANDIDATE_JWT = "paste-a-local-login-token-here"
$securePassword = Read-Host "PostgreSQL password" -AsSecureString
$env:PGPASSWORD = [System.Net.NetworkCredential]::new("", $securePassword).Password
node .\scripts\benchmark.mjs --rows 100000 --concurrency 8
```

`--rows` accepts 1 through 10,000,000. The script inserts linked users and profiles using PostgreSQL `generate_series`, runs concurrent authenticated searches with several filter/sort combinations, and reports insertion rate, search throughput, average and p95 latency, errors, and environment details as JSON. Benchmark rows are removed by default. Add `--keep-data` to retain them; each reported `batchIds[].batchId` can be removed later with `remove-benchmark-batch.sql` by setting `benchmark.batch_id` in the same PostgreSQL session.

The seed file is standard PostgreSQL SQL and defaults to 1,000 rows in tenant 1 with a generated batch ID. To override those defaults or remove a retained batch, run the configuration and file in the same `psql` session:

```powershell
$batchId = [guid]::NewGuid().ToString("N")
psql -X -h localhost -p 5432 -U postgres -d candidate_search_db -v ON_ERROR_STOP=1 `
  -c "SELECT set_config('benchmark.row_count', '1000', false);
      SELECT set_config('benchmark.tenant_id', '1', false);
      SELECT set_config('benchmark.batch_id', '$batchId', false);
      SELECT set_config('benchmark.location_mode', 'varied', false);
      SELECT set_config('benchmark.location_value', 'Kochi', false);" `
  -f .\scripts\seed-benchmark-candidates.sql
psql -X -h localhost -p 5432 -U postgres -d candidate_search_db -v ON_ERROR_STOP=1 `
  -c "SELECT set_config('benchmark.batch_id', '$batchId', false);" `
  -f .\scripts\remove-benchmark-batch.sql
```

The cleanup file requires `benchmark.batch_id` to be set in its session. The two-tenant mode is exercised by `verify-concurrent-tenant-imports.ps1`; each import has its own generated batch ID and JWT-scoped tenant.

### Observed smoke benchmark

Local benchmark runs inserted candidate records while issuing searches with four concurrent workers:

| Records | Insert duration / rate | Successful searches / throughput | Average / p95 search latency | Search errors |
|---:|---:|---:|---:|---:|
| 100,000 | 17.09 s / 5,850 rows/s | 9,293 / 542.65 requests/s | 7.35 ms / 16.66 ms | 0 |
| 1,000,000 | 737.71 s / 1,356 rows/s | 64,720 / 87.05 requests/s | 38 ms / 324.82 ms | 8 |

Environment: Windows 11 Home Single Language (build 26300), Intel Core i3-1215U, 8 logical processors, 7.68 GiB RAM, Samsung MZVL4512HBLU-00BH1 476.9 GiB SSD, PostgreSQL 18.7, .NET SDK 11.0.101, Node.js 24.14.0. These are local benchmark results, not a capacity claim. The 10M stage remains unrun. Search figures vary with warm-up, data size, indexes, and concurrent load.

The 1,000,000-row run took 743.47 seconds end to end. Eight search requests failed; the benchmark records the count but does not capture enough detail to classify their causes. Benchmark rows and the temporary login account were removed after the run. The 10,000,000-row stage was not run; the assessment permits documenting a lower maximum when system resources are a constraint.

The two-tenant concurrency check on the same machine imported 500 rows per tenant in parallel, with two search workers per tenant: 41 successful searches, 193.13 requests/s, 13.76 ms average latency, 30.13 ms p95, and zero request errors. Inserts measured 2,780 rows/s for tenant 1 and 2,522 rows/s for tenant 2. This was also a smoke test, not a large-scale capacity result.

## Design choices, troubleshooting, and remaining work

- Tenant ID is stored on both user and candidate rows. A composite foreign key keeps a candidate associated with the same tenant as its user. Search scopes by the validated JWT tenant claim and excludes the caller in SQL.
- The default registration tenant is configurable, while the two tenant rows are seeded by EF migrations. This keeps tenant selection out of the public registration payload; provisioning/imports must assign users to an authorized tenant.
- Age is derived from date of birth. Candidate names and profile fields can be null until a profile is supplied because the assessment's registration request contains only email and password.
- If PostgreSQL returns `28P01`, update the `DefaultConnection` User Secret with the actual password used by `psql`. If `dotnet ef` cannot be found, install the `dotnet-ef` tool above. Restart the API after changing secrets or configuration.
- Full 10-million-row performance testing and long-duration/concurrent-import stress testing have not been performed. There is no automated frontend test suite yet; frontend build/lint, API smoke checks, and the tenant PowerShell integration test were run.

## Assessment status and disclosure

- Tasks 1-12: implemented; auth, search, and frontend build/lint were verified locally.
- Task 13: generator and concurrent benchmark script are provided; 100,000-row and 1,000,000-row runs were measured. The 10M stage remains unrun; the 1M run recorded 8 search errors whose causes were not classified.
- Task 14: two tenants are seeded and query isolation is implemented; the integration script above passed locally.
- Task 15: setup, benchmark, isolation, design decisions, troubleshooting, and limitations are documented here; actual time spent still needs to be added.
- Time spent: add the actual duration before submission; it cannot be inferred from the repository.
- AI usage: AI assistance was used to implement and validate portions of the backend, frontend, scripts, and documentation. Review the generated changes and independently verify the final submission.
