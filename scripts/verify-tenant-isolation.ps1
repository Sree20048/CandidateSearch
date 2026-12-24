param(
    [string]$ApiBaseUrl = "http://localhost:5275"
)

$ErrorActionPreference = "Stop"
$projectFile = Join-Path $PSScriptRoot "..\CandidateSearch.API\CandidateSearch.API.csproj"
$originalPgPassword = $env:PGPASSWORD
$testEmails = @(
    "tenant-check-$([guid]::NewGuid().ToString('N'))-caller@example.test",
    "tenant-check-$([guid]::NewGuid().ToString('N'))-candidate@example.test",
    "tenant-check-$([guid]::NewGuid().ToString('N'))-caller@example.test",
    "tenant-check-$([guid]::NewGuid().ToString('N'))-candidate@example.test"
)
$scope = "tenant-check-$([guid]::NewGuid().ToString('N'))"
$testPassword = "TenantCheck@2026"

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
        throw "Tenant isolation test database operation failed."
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

    foreach ($email in $testEmails) {
        $null = Register-TestUser $email
    }

    $tenantTwoEmails = "'" + $testEmails[2] + "', '" + $testEmails[3] + "'"
    $callerTwoEmail = $testEmails[2]
    $candidateTwoEmail = $testEmails[3]
    $candidateOneEmail = $testEmails[1]
    $setupSql = @"
BEGIN;
DELETE FROM candidates AS candidate
USING users AS account
WHERE candidate."UserId" = account."Id"
  AND account."Email" IN ($tenantTwoEmails);

UPDATE users
SET "TenantId" = 2
WHERE "Email" IN ($tenantTwoEmails);

INSERT INTO candidates ("Id", "UserId", "TenantId", "Name", "Location", created_at)
SELECT
    gen_random_uuid(),
    account."Id",
    2,
    CASE WHEN account."Email" = '$callerTwoEmail' THEN NULL ELSE 'Tenant Two Candidate' END,
    CASE WHEN account."Email" = '$candidateTwoEmail' THEN '$scope' ELSE NULL END,
    NOW()
FROM users AS account
WHERE account."Email" IN ($tenantTwoEmails);

UPDATE candidates AS candidate
SET "Name" = 'Tenant One Candidate',
    "Location" = '$scope'
FROM users AS account
WHERE candidate."UserId" = account."Id"
  AND account."Email" = '$candidateOneEmail';
COMMIT;
"@
    Invoke-DatabaseSql $setupSql

    $tokenOne = Get-TestToken $testEmails[0]
    $tokenTwo = Get-TestToken $testEmails[2]
    $encodedScope = [Uri]::EscapeDataString($scope)

    $resultsOne = Invoke-RestMethod `
        -Uri "$ApiBaseUrl/api/candidates/search?location=$encodedScope&tenantId=2" `
        -Headers @{ Authorization = "Bearer $tokenOne" }
    $resultsTwo = Invoke-RestMethod `
        -Uri "$ApiBaseUrl/api/candidates/search?location=$encodedScope&tenantId=1" `
        -Headers @{ Authorization = "Bearer $tokenTwo" }

    if ($resultsOne.totalCount -ne 1 -or $resultsOne.items[0].Name -ne "Tenant One Candidate") {
        throw "Tenant one search returned data outside its signed tenant claim."
    }

    if ($resultsTwo.totalCount -ne 1 -or $resultsTwo.items[0].Name -ne "Tenant Two Candidate") {
        throw "Tenant two search returned data outside its signed tenant claim."
    }

    Write-Output "PASS: two JWT tenant claims returned only their own candidate, even with a conflicting tenantId query parameter."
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

    if ($null -eq $originalPgPassword) {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    else {
        $env:PGPASSWORD = $originalPgPassword
    }
}
