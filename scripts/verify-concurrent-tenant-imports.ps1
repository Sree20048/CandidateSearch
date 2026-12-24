param(
    [string]$ApiBaseUrl = "http://localhost:5275",
    [int]$RowsPerTenant = 1000,
    [int]$SearchConcurrencyPerTenant = 2
)

$ErrorActionPreference = "Stop"
$rootDirectory = Join-Path $PSScriptRoot ".."
$projectFile = Join-Path $rootDirectory "CandidateSearch.API\CandidateSearch.API.csproj"
$originalEnvironment = @{
    PGPASSWORD = $env:PGPASSWORD
    CANDIDATE_API_URL = $env:CANDIDATE_API_URL
    CANDIDATE_JWT = $env:CANDIDATE_JWT
    CANDIDATE_JWT_SECOND = $env:CANDIDATE_JWT_SECOND
    PGHOST = $env:PGHOST
    PGPORT = $env:PGPORT
    PGUSER = $env:PGUSER
    PGDATABASE = $env:PGDATABASE
}
$testEmails = @(
    "tenant-import-$([guid]::NewGuid().ToString('N'))-one@example.test",
    "tenant-import-$([guid]::NewGuid().ToString('N'))-two@example.test"
)
$testPassword = "TenantImport@2026"
$databaseSettings = $null

function Get-ConnectionSetting {
    $secretOutput = & dotnet user-secrets list --project $projectFile
    if ($LASTEXITCODE -ne 0) {
        throw "Could not read API User Secrets."
    }

    $prefix = "ConnectionStrings:DefaultConnection = "
    $line = $secretOutput | Where-Object { $_.StartsWith($prefix) } | Select-Object -First 1
    if (-not $line) {
        throw "ConnectionStrings:DefaultConnection is missing from User Secrets."
    }

    $settings = @{}
    foreach ($segment in $line.Substring($prefix.Length).Split(";")) {
        $pair = $segment.Split("=", 2)
        if ($pair.Length -eq 2) {
            $settings[$pair[0].Trim()] = $pair[1].Trim()
        }
    }

    return $settings
}

function Invoke-DatabaseSql([string]$Sql) {
    $Sql | & psql `
        -h $databaseSettings["Host"] `
        -p $databaseSettings["Port"] `
        -U $databaseSettings["Username"] `
        -d $databaseSettings["Database"] `
        -v ON_ERROR_STOP=1

    if ($LASTEXITCODE -ne 0) {
        throw "Concurrent tenant import database operation failed."
    }
}

function Register-TestUser([string]$Email) {
    $body = @{ email = $Email; password = $testPassword } | ConvertTo-Json
    return Invoke-RestMethod `
        -Uri "$ApiBaseUrl/api/auth/register" `
        -Method Post `
        -ContentType "application/json" `
        -Body $body
}

function Get-TestToken([string]$Email) {
    $body = @{ email = $Email; password = $testPassword } | ConvertTo-Json
    $response = Invoke-RestMethod `
        -Uri "$ApiBaseUrl/api/auth/login" `
        -Method Post `
        -ContentType "application/json" `
        -Body $body
    return $response.token
}

try {
    $databaseSettings = Get-ConnectionSetting
    $env:PGPASSWORD = $databaseSettings["Password"]
    $env:PGHOST = $databaseSettings["Host"]
    $env:PGPORT = $databaseSettings["Port"]
    $env:PGUSER = $databaseSettings["Username"]
    $env:PGDATABASE = $databaseSettings["Database"]

    $null = Invoke-WebRequest -Uri "$ApiBaseUrl/weatherforecast" -UseBasicParsing -TimeoutSec 5
    foreach ($email in $testEmails) {
        $null = Register-TestUser $email
    }

    $tenantTwoEmail = $testEmails[1]
    $moveUserSql = @"
BEGIN;
DELETE FROM candidates AS candidate
USING users AS account
WHERE candidate."UserId" = account."Id"
  AND account."Email" = '$tenantTwoEmail';

UPDATE users
SET "TenantId" = 2
WHERE "Email" = '$tenantTwoEmail';

INSERT INTO candidates ("Id", "UserId", "TenantId", created_at)
SELECT gen_random_uuid(), "Id", 2, NOW()
FROM users
WHERE "Email" = '$tenantTwoEmail';
COMMIT;
"@
    Invoke-DatabaseSql $moveUserSql

    $env:CANDIDATE_API_URL = $ApiBaseUrl
    $env:CANDIDATE_JWT = Get-TestToken $testEmails[0]
    $env:CANDIDATE_JWT_SECOND = Get-TestToken $testEmails[1]

    Push-Location $rootDirectory
    try {
        node .\scripts\benchmark.mjs `
            --rows $RowsPerTenant `
            --concurrency $SearchConcurrencyPerTenant `
            --two-tenant-import

        if ($LASTEXITCODE -ne 0) {
            throw "Concurrent tenant import benchmark failed."
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    if (-not $databaseSettings) {
        try {
            $databaseSettings = Get-ConnectionSetting
            $env:PGPASSWORD = $databaseSettings["Password"]
        }
        catch {
            $databaseSettings = $null
        }
    }

    if ($databaseSettings) {
        $emailList = "'" + ($testEmails -join "', '") + "'"
        $cleanupSql = "DELETE FROM users WHERE `"Email`" IN ($emailList);"
        $cleanupSql | & psql `
            -h $databaseSettings["Host"] `
            -p $databaseSettings["Port"] `
            -U $databaseSettings["Username"] `
            -d $databaseSettings["Database"] `
            -v ON_ERROR_STOP=1 | Out-Null
    }

    foreach ($name in $originalEnvironment.Keys) {
        $value = $originalEnvironment[$name]
        if ($null -eq $value) {
            Remove-Item "Env:$name" -ErrorAction SilentlyContinue
        }
        else {
            Set-Item "Env:$name" $value
        }
    }
}
