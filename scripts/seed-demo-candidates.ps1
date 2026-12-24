param(
    [string]$ApiBaseUrl = "http://localhost:5275"
)

$ErrorActionPreference = "Stop"
$rootDirectory = Join-Path $PSScriptRoot ".."
$projectFile = Join-Path $rootDirectory "CandidateSearch.API\CandidateSearch.API.csproj"
$originalPgPassword = $env:PGPASSWORD
$databaseSettings = $null
$demoEmails = @(
    "demo-anjali@example.test",
    "demo-rahul@example.test",
    "demo-meera@example.test",
    "demo-arjun@example.test",
    "demo-aisha@example.test"
)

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

try {
    $null = Invoke-WebRequest -Uri "$ApiBaseUrl/weatherforecast" -UseBasicParsing -TimeoutSec 5

    foreach ($email in $demoEmails) {
        $body = @{
            email = $email
            password = "Demo!Aa1$([guid]::NewGuid().ToString('N'))"
        } | ConvertTo-Json

        try {
            $null = Invoke-RestMethod `
                -Uri "$ApiBaseUrl/api/auth/register" `
                -Method Post `
                -ContentType "application/json" `
                -Body $body
        }
        catch {
            if (-not $_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne 409) {
                throw
            }
        }
    }

    $databaseSettings = Get-ConnectionSetting
    $env:PGPASSWORD = $databaseSettings["Password"]

    $sql = @'
WITH demo_profiles(email, name, date_of_birth, gender, location, education, created_at, last_login_at) AS (
    VALUES
        ('demo-anjali@example.test', 'Anjali', DATE '1998-09-10', 'Female', 'Kochi', 'M.Tech', TIMESTAMPTZ '2026-09-10 10:00:00+00', TIMESTAMPTZ '2026-09-21 12:00:00+00'),
        ('demo-rahul@example.test', 'Rahul', DATE '1996-03-01', 'Male', 'Kochi', 'MBA', TIMESTAMPTZ '2026-09-12 10:00:00+00', TIMESTAMPTZ '2026-09-22 12:00:00+00'),
        ('demo-meera@example.test', 'Meera', DATE '1999-06-18', 'Female', 'Bengaluru', 'B.Tech', TIMESTAMPTZ '2026-09-15 10:00:00+00', NULL),
        ('demo-arjun@example.test', 'Arjun', DATE '1994-11-02', 'Male', 'Chennai', 'MCA', TIMESTAMPTZ '2026-09-18 10:00:00+00', TIMESTAMPTZ '2026-09-20 12:00:00+00'),
        ('demo-aisha@example.test', 'Aisha', DATE '2000-01-15', 'Female', 'Kochi', 'PhD', TIMESTAMPTZ '2026-09-20 10:00:00+00', TIMESTAMPTZ '2026-09-22 08:00:00+00')
)
UPDATE candidates AS candidate
SET "Name" = demo.name,
    "DateOfBirth" = demo.date_of_birth,
    "Gender" = demo.gender,
    "Location" = demo.location,
    "Education" = demo.education,
    created_at = demo.created_at,
    last_login_at = demo.last_login_at
FROM users AS account
JOIN demo_profiles AS demo ON demo.email = account."Email"
WHERE candidate."UserId" = account."Id"
  AND candidate."TenantId" = 1;
'@

    $sql | & psql `
        -h $databaseSettings["Host"] `
        -p $databaseSettings["Port"] `
        -U $databaseSettings["Username"] `
        -d $databaseSettings["Database"] `
        -v ON_ERROR_STOP=1
    if ($LASTEXITCODE -ne 0) {
        throw "Could not populate demo candidate profiles."
    }

    Write-Output "Demo profiles are ready in tenant 1. Repeat this script safely to refresh them."
}
finally {
    if ($null -eq $originalPgPassword) {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    else {
        $env:PGPASSWORD = $originalPgPassword
    }
}
