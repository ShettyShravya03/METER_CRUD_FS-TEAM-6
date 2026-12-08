# Smoke test for PDF/CSV reports.
# Usage: .\test-step8-reports.ps1 -Password 'Mdms@Dev2026!'
# Backend must be running. Default API URL matches launchSettings (5222).
param(
  [string]$Api = "http://localhost:5222",
  [string]$Password = $env:MDMS_SEED_PASSWORD
)

$ErrorActionPreference = "Stop"

function Login($email) {
  try {
    $r = Invoke-RestMethod -Method Post "$Api/api/auth/login" -ContentType "application/json" `
      -Body (@{ email = $email; password = $Password } | ConvertTo-Json)
    return $r.token
  } catch {
    Write-Host "LOGIN FAILED for $email -> check the email, password and that the API is running at $Api" -ForegroundColor Red
    exit 1
  }
}

function Status($path, $token) {
  $h = @{}
  if ($token) { $h["Authorization"] = "Bearer $token" }
  try {
    $r = Invoke-WebRequest "$Api$path" -Headers $h -UseBasicParsing
    return [int]$r.StatusCode
  } catch { return [int]$_.Exception.Response.StatusCode }
}

function Save($path, $token, $out) {
  Invoke-WebRequest "$Api$path" -Headers @{ Authorization = "Bearer $token" } -OutFile $out -UseBasicParsing
}

function Check($name, $actual, $expected) {
  if ($actual -eq $expected) { Write-Host ("PASS  {0}  ({1})" -f $name, $actual) -ForegroundColor Green }
  else { Write-Host ("FAIL  {0}  got {1}, expected {2}" -f $name, $actual, $expected) -ForegroundColor Red }
}

# Seeded accounts (DbSeeder): zone 1 admin and two customers in zone 1
$ent   = Login "enterprise@mdms.example"
$zone  = Login "admin1@mdms.example"
$custA = Login "customer1_1@mdms.example"
$custB = Login "customer1_2@mdms.example"

# Find one bill id for each customer through the API (their own bills only)
$billA = (Invoke-RestMethod "$Api/api/bills?pageSize=1" -Headers @{ Authorization = "Bearer $custA" }).items[0].id
$billB = (Invoke-RestMethod "$Api/api/bills?pageSize=1" -Headers @{ Authorization = "Bearer $custB" }).items[0].id
Write-Host "Customer A bill id = $billA, Customer B bill id = $billB`n"

Write-Host "--- Reports: allowed ---"
Check "Zone admin consumption PDF"      (Status "/api/reports/consumption?format=pdf" $zone) 200
Check "Zone admin consumption CSV"      (Status "/api/reports/consumption?format=csv" $zone) 200
Check "Enterprise zone comparison PDF"  (Status "/api/reports/consumption?format=pdf" $ent)  200
Check "Enterprise audit PDF"            (Status "/api/reports/audit-logs?format=pdf" $ent)   200
Check "Enterprise audit CSV"            (Status "/api/reports/audit-logs?format=csv" $ent)   200

Write-Host "`n--- Reports: blocked ---"
Check "No token"                        (Status "/api/reports/consumption?format=pdf" $null) 401
Check "Customer cannot run reports"     (Status "/api/reports/consumption?format=pdf" $custA) 403
Check "Zone admin cannot export audit"  (Status "/api/reports/audit-logs?format=csv" $zone)  403
Check "from after to -> 400"            (Status "/api/reports/consumption?from=2026-12-10&to=2026-12-01" $ent) 400
Check "bad format -> 400"               (Status "/api/reports/consumption?format=exe" $ent) 400
Check "Zone admin asks for zone 2 data (zoneId ignored, still 200 for own zone)" `
      (Status "/api/reports/consumption?format=pdf&zoneId=2" $zone) 200

Write-Host "`n--- Bill PDF ---"
Check "Customer A own bill"             (Status "/api/bills/$billA/pdf" $custA) 200
Check "Customer A -> Customer B's bill" (Status "/api/bills/$billB/pdf" $custA) 403
Check "Zone admin (same zone) can view" (Status "/api/bills/$billA/pdf" $zone) 200
Check "Enterprise can view"             (Status "/api/bills/$billA/pdf" $ent) 200
Check "No token"                        (Status "/api/bills/$billA/pdf" $null) 401
Check "Missing bill"                    (Status "/api/bills/99999999/pdf" $custA) 404

Save "/api/bills/$billA/pdf" $custA "bill.pdf"
Save "/api/reports/consumption?format=pdf" $zone "zone-report.pdf"
Save "/api/reports/consumption?format=pdf" $ent "enterprise-compare.pdf"
Save "/api/reports/audit-logs?format=pdf" $ent "audit.pdf"
Write-Host "`nSaved bill.pdf, zone-report.pdf, enterprise-compare.pdf, audit.pdf in this folder. Open them and check the layout."
