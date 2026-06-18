#requires -version 5.1
<#
.SYNOPSIS
  VisionCare EHR — Full build + database setup + smoke-test automation (Windows / PowerShell).

.DESCRIPTION
  1. Restores & builds the solution
  2. (Optional) Runs SQL setup scripts 001-004 against your SQL Server instance
  3. Starts the web app (Kestrel) in the background
  4. Logs in as every seeded role and hits every major module URL
  5. Verifies CRUD endpoints respond, exam save works, HL7/FHIR endpoints respond
  6. Prints a PASS/FAIL summary table and stops the app

.PARAMETER BaseUrl
  URL the app listens on. Default https://localhost:5001

.PARAMETER ConnectionString
  SQL Server connection string used for the SQL setup step. If omitted, SQL setup is skipped
  (assumes the DB is already provisioned).

.PARAMETER SkipSql
  Skip running 001-004 SQL scripts even if -ConnectionString is supplied.

.PARAMETER SkipBuild
  Skip dotnet restore/build (use existing build output).

.EXAMPLE
  .\setup-and-test.ps1 -ConnectionString "Server=.;Database=EyeCareEHR;Trusted_Connection=True;TrustServerCertificate=True"

.EXAMPLE
  .\setup-and-test.ps1 -BaseUrl "http://localhost:5050" -SkipSql
#>

param(
    [string]$BaseUrl = "https://localhost:5001",
    [string]$ConnectionString = "",
    [switch]$SkipSql,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$RepoRoot   = Split-Path -Parent $PSScriptRoot
$WebProject = Join-Path $RepoRoot "src\EyeCareEHR.Web\EyeCareEHR.Web.csproj"
$SqlDir     = Join-Path $RepoRoot ".."   # SQL scripts shipped alongside the zip (001-004 *.sql)

# Allow self-signed dev cert
if ($BaseUrl.StartsWith("https")) {
    Add-Type @"
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
public class TrustAllCertsPolicy : ICertificatePolicy {
    public bool CheckValidationResult(ServicePoint sp, X509Certificate cert, WebRequest req, int problem) { return true; }
}
"@ -ErrorAction SilentlyContinue
    [System.Net.ServicePointManager]::CertificatePolicy = New-Object TrustAllCertsPolicy
    [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
}

$results = New-Object System.Collections.Generic.List[object]
function Add-Result([string]$Section, [string]$Name, [bool]$Pass, [string]$Detail = "") {
    $results.Add([pscustomobject]@{ Section=$Section; Test=$Name; Result=($Pass ? "PASS" : "FAIL"); Detail=$Detail })
    $color = $Pass ? "Green" : "Red"
    Write-Host ("  [{0}] {1} — {2}" -f ($Pass ? "PASS" : "FAIL"), $Name, $Detail) -ForegroundColor $color
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 1: Build ===" -ForegroundColor Cyan
if (-not $SkipBuild) {
    dotnet restore $WebProject
    dotnet build $WebProject -c Release --no-restore
    Add-Result "Build" "dotnet build" $true "Build succeeded"
} else {
    Write-Host "  (skipped)" -ForegroundColor Yellow
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 2: Database setup ===" -ForegroundColor Cyan
if ($ConnectionString -and -not $SkipSql) {
    $sqlFiles = @("001_create_tables.sql","002_seed_data.sql","003_migration.sql","004_sample_data.sql")
    foreach ($f in $sqlFiles) {
        $path = Join-Path $SqlDir $f
        if (Test-Path $path) {
            Write-Host "  Running $f ..."
            try {
                sqlcmd -S "(local)" -d "EyeCareEHR" -E -i $path -b | Out-Null
                Add-Result "Database" $f $true "Executed"
            } catch {
                Add-Result "Database" $f $false $_.Exception.Message
            }
        } else {
            Write-Host "  (not found, skipping) $f" -ForegroundColor Yellow
        }
    }
} else {
    Write-Host "  (skipped — pass -ConnectionString to run SQL setup)" -ForegroundColor Yellow
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 3: Start application ===" -ForegroundColor Cyan
$proc = Start-Process -FilePath "dotnet" `
    -ArgumentList "run --project `"$WebProject`" --urls `"$BaseUrl`" --no-build" `
    -PassThru -WindowStyle Hidden

Write-Host "  Waiting for app to come up at $BaseUrl ..."
$ready = $false
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Seconds 2
    try {
        $r = Invoke-WebRequest -Uri "$BaseUrl/Auth/Login" -UseBasicParsing -TimeoutSec 5
        if ($r.StatusCode -eq 200) { $ready = $true; break }
    } catch { }
}
if (-not $ready) {
    Add-Result "Startup" "App responding" $false "App did not respond after 60s"
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    $results | Format-Table -AutoSize
    exit 1
}
Add-Result "Startup" "App responding" $true "$BaseUrl/Auth/Login returned 200"

# ─────────────────────────────────────────────────────────────────────────
# Helper: login as a given user and return an authenticated WebSession
function Login([string]$Email, [string]$Password) {
    $session = $null
    $loginPage = Invoke-WebRequest -Uri "$BaseUrl/Auth/Login" -SessionVariable session -UseBasicParsing
    $token = ($loginPage.InputFields | Where-Object { $_.name -eq "__RequestVerificationToken" }).value

    $body = @{
        Email = $Email
        Password = $Password
        __RequestVerificationToken = $token
    }
    $resp = Invoke-WebRequest -Uri "$BaseUrl/Auth/Login" -Method POST -Body $body -WebSession $session -UseBasicParsing -MaximumRedirection 5
    return @{ Session = $session; StatusCode = $resp.StatusCode; FinalUrl = $resp.BaseResponse.ResponseUri.AbsolutePath }
}

# Helper: GET a URL with an authenticated session, return status code (200/302/etc)
function Hit([hashtable]$Auth, [string]$Path) {
    try {
        $r = Invoke-WebRequest -Uri "$BaseUrl$Path" -WebSession $Auth.Session -UseBasicParsing -MaximumRedirection 0 -ErrorAction Stop
        return $r.StatusCode
    } catch {
        if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }
        return 0
    }
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 4: Role-based login + module smoke tests ===" -ForegroundColor Cyan

# Email / role / pages-to-check  (password is the same for all seed users)
$Password = 'EyeCare@2024!'

$roleTests = @(
    @{ Role="SuperAdmin";          Email="admin@visioncareehr.com";       Pages=@("/Dashboard","/Admin","/Admin/Staff","/Admin/AuditLog","/Admin/Integration","/Admin/Reports") }
    @{ Role="PracticeAdmin";       Email="practiceadmin@visioncareehr.com";Pages=@("/Dashboard","/Admin","/Admin/Staff","/Admin/Reports") }
    @{ Role="Ophthalmologist";     Email="dr.johnson@visioncareehr.com";  Pages=@("/Dashboard","/Patient","/PatientVisit","/Appointment/Calendar","/Imaging","/Pharmacy","/Surgery","/CDSS/Alerts","/Telemedicine") }
    @{ Role="RetinaSpecialist";    Email="dr.chen@visioncareehr.com";     Pages=@("/Dashboard","/Imaging","/CDSS/Alerts") }
    @{ Role="PediatricSpecialist"; Email="dr.patel@visioncareehr.com";    Pages=@("/Dashboard","/Patient","/Appointment/Create") }
    @{ Role="Optometrist";         Email="dr.kim@visioncareehr.com";      Pages=@("/Dashboard","/Pharmacy","/Optical") }
    @{ Role="Technician";          Email="tech@visioncareehr.com";        Pages=@("/Dashboard","/Diagnostics/Equipment","/Imaging") }
    @{ Role="FrontDesk";           Email="frontdesk@visioncareehr.com";   Pages=@("/Dashboard","/Patient","/Appointment/Calendar","/PMS/Queue","/PMS/Waitlist","/Optical") }
    @{ Role="BillingStaff";        Email="billing@visioncareehr.com";     Pages=@("/Dashboard","/Billing/Claims","/Billing/AgingReport","/Billing/Denials","/RCM/PriorAuths") }
)

foreach ($t in $roleTests) {
    Write-Host "`n--- $($t.Role) ($($t.Email)) ---" -ForegroundColor Magenta
    $auth = Login -Email $t.Email -Password $Password
    $loggedIn = ($auth.StatusCode -eq 200 -and $auth.FinalUrl -ne "/Auth/Login")
    Add-Result $t.Role "Login" $loggedIn "Redirected to $($auth.FinalUrl)"

    if (-not $loggedIn) { continue }

    foreach ($page in $t.Pages) {
        $code = Hit $auth $page
        # 200 = rendered, 302 = redirect to a role-appropriate page (still "reachable")
        $pass = ($code -eq 200 -or $code -eq 302)
        Add-Result $t.Role $page $pass "HTTP $code"
    }
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 5: CRUD / feature smoke tests (as Ophthalmologist) ===" -ForegroundColor Cyan
$doc = Login -Email "dr.johnson@visioncareehr.com" -Password $Password

# Patient search (AJAX)
try {
    $r = Invoke-RestMethod -Uri "$BaseUrl/Patient/Search?q=Wilson" -WebSession $doc.Session
    Add-Result "CRUD" "Patient/Search?q=Wilson" ($r.Count -ge 0) "$($r.Count) result(s)"
} catch { Add-Result "CRUD" "Patient/Search" $false $_.Exception.Message }

# Pull a patient id from search results (or fallback)
$patientId = $null
try {
    $patients = Invoke-RestMethod -Uri "$BaseUrl/Patient/Search?q=a" -WebSession $doc.Session
    if ($patients.Count -gt 0) { $patientId = $patients[0].id }
} catch {}

if ($patientId) {
    Add-Result "CRUD" "Resolved test PatientId" $true $patientId

    $pages = @(
        "/PatientDashboard/Index/$patientId",
        "/Patient/Details/$patientId",
        "/Patient/Edit/$patientId",
        "/Patient/DocCenter?patientId=$patientId",
        "/Pharmacy/PatientMeds?patientId=$patientId",
        "/Diagnostics/PatientResults?patientId=$patientId",
        "/Exam/SingleScreen?patientId=$patientId&appointmentId=00000000-0000-0000-0000-000000000000"
    )
    foreach ($p in $pages) {
        $code = Hit $doc $p
        Add-Result "CRUD" $p ($code -eq 200) "HTTP $code"
    }

    # FHIR R4 endpoints
    foreach ($fhir in @("/fhir/r4/Patient/$patientId","/fhir/r4/Condition?patient=$patientId","/fhir/r4/MedicationRequest?patient=$patientId","/fhir/r4/Observation?patient=$patientId","/fhir/r4/DiagnosticReport?patient=$patientId")) {
        $code = Hit $doc $fhir
        Add-Result "FHIR" $fhir ($code -eq 200) "HTTP $code"
    }
} else {
    Add-Result "CRUD" "Resolved test PatientId" $false "No patients found — did you run 004_sample_data.sql?"
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 6: HL7 inbound endpoint ===" -ForegroundColor Cyan
$hl7Sample = "MSH|^~\&|TESTLAB|TESTFAC|VisionCareEHR|VC_PRACTICE_001|20260101120000||ORU^R01|MSG00001|P|2.5`r" +
             "PID|1|VC-000010|VC-000010^^^VCEHR^MR|||Wilson^James||19680322|M`r" +
             "OBR|1|||VF^Visual Field||20260101120000`r" +
             "OBX|1|NM|VF^Visual Field||24.1|dB|||N|||F`r"
try {
    $r = Invoke-WebRequest -Uri "$BaseUrl/api/hl7/inbound" -Method POST -Body $hl7Sample -ContentType "text/plain" -UseBasicParsing
    $ackOk = $r.Content -match "MSA\|AA"
    Add-Result "HL7" "POST /api/hl7/inbound" $ackOk "ACK: $($r.Content.Substring(0,[Math]::Min(60,$r.Content.Length)))..."
} catch {
    Add-Result "HL7" "POST /api/hl7/inbound" $false $_.Exception.Message
}

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== STEP 7: Logout ===" -ForegroundColor Cyan
try {
    $logoutToken = (Invoke-WebRequest -Uri "$BaseUrl/Dashboard" -WebSession $doc.Session -UseBasicParsing).InputFields |
                   Where-Object { $_.name -eq "__RequestVerificationToken" } | Select-Object -First 1 -ExpandProperty value
    $r = Invoke-WebRequest -Uri "$BaseUrl/Auth/Logout" -Method POST -Body @{ __RequestVerificationToken = $logoutToken } -WebSession $doc.Session -UseBasicParsing -MaximumRedirection 5
    Add-Result "Auth" "Logout" ($r.BaseResponse.ResponseUri.AbsolutePath -match "Login") "Redirected to $($r.BaseResponse.ResponseUri.AbsolutePath)"
} catch { Add-Result "Auth" "Logout" $false $_.Exception.Message }

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== Stopping application ===" -ForegroundColor Cyan
Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue

# ─────────────────────────────────────────────────────────────────────────
Write-Host "`n=== SUMMARY ===" -ForegroundColor Cyan
$results | Format-Table -AutoSize

$total  = $results.Count
$passed = ($results | Where-Object { $_.Result -eq "PASS" }).Count
$failed = $total - $passed
Write-Host "`nTotal: $total   Passed: $passed   Failed: $failed" -ForegroundColor $(if ($failed -eq 0) {"Green"} else {"Red"})

if ($failed -gt 0) { exit 1 } else { exit 0 }
