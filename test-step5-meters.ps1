# MDMS Step 5 meter API tests.
# Usage (API must be running, rebuilt with the Step 5 MetersController):
#   Set-ExecutionPolicy -Scope Process Bypass
#   .\test-step5-meters.ps1 -Password 'Mdms@Dev2026!'
# Creates two test meters (T5-xxxx) and deactivates them at the end.
param(
    [Parameter(Mandatory = $true)][string]$Password,
    [string]$Base = "http://localhost:5222"
)

function Call($Method, $Path, $Token, $Body) {
    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    $req = @{ Method = $Method; Uri = "$Base$Path"; Headers = $headers; UseBasicParsing = $true }
    if ($Body) { $req["Body"] = ($Body | ConvertTo-Json); $req["ContentType"] = "application/json" }
    try {
        $r = Invoke-WebRequest @req
        return [pscustomobject]@{ Status = [int]$r.StatusCode; Json = ($r.Content | ConvertFrom-Json -ErrorAction SilentlyContinue) }
    } catch {
        $code = 0
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        return [pscustomobject]@{ Status = $code; Json = $null }
    }
}

function Check($Name, $Actual, $Expected) {
    if ($Actual -eq $Expected) { Write-Host "PASS  $Name (got $Actual)" -ForegroundColor Green }
    else { Write-Host "FAIL  $Name (expected $Expected, got $Actual)" -ForegroundColor Red }
}

function Login($Email) {
    $r = Call "POST" "/api/auth/login" $null @{ email = $Email; password = $Password }
    if ($r.Status -ne 200) { Write-Host "Login failed for $Email ($($r.Status))" -ForegroundColor Yellow; exit 1 }
    return $r.Json.token
}

$z1 = Login "admin1@mdms.example"
$z2 = Login "admin2@mdms.example"
$ent = Login "enterprise@mdms.example"
$cust = Login "customer1_2@mdms.example"

function FirstActiveCustomer($Tok) {
    $r = Call "GET" "/api/users" $Tok $null
    return (@($r.Json) | Where-Object { $_.status -eq "Active" } | Select-Object -First 1).id
}

$c1 = FirstActiveCustomer $z1
$c2 = FirstActiveCustomer $z2
$tag = Get-Random -Minimum 1000 -Maximum 9999

# 1. Role enforcement on writes (a Consumer must not manage meters)
$r = Call "POST" "/api/meters" $cust @{ meterNumber = "T5-X$tag"; userId = $c1; address = "1 Test Street"; tariffCategory = "Residential" }
Check "1a. Consumer creates meter" $r.Status 403
$r = Call "POST" "/api/meters/bulk-deactivate" $cust @{ ids = @(1) }
Check "1b. Consumer bulk-deactivates" $r.Status 403
$r = Call "POST" "/api/meters" $ent @{ meterNumber = "T5-E$tag"; userId = $c1; address = "1 Test Street"; tariffCategory = "Residential" }
Check "1c. Enterprise creates meter" $r.Status 403
$r = Call "POST" "/api/meters" $null @{ meterNumber = "T5-N$tag"; userId = $c1; address = "1 Test Street"; tariffCategory = "Residential" }
Check "1d. No token" $r.Status 401

# 2. Zone Admin create + duplicate
$num = "T5-$tag"
$r = Call "POST" "/api/meters" $z1 @{ meterNumber = $num; userId = $c1; address = "12 Beach Road"; tariffCategory = "Residential" }
Check "2a. ZoneAdmin creates meter" $r.Status 200
$m1 = $r.Json.meter.id
Write-Host "      created meter id=$m1 ($num) message=$($r.Json.message)"
$r = Call "POST" "/api/meters" $z1 @{ meterNumber = $num; userId = $c1; address = "12 Beach Road"; tariffCategory = "Residential" }
Check "2b. Duplicate meter number" $r.Status 409

# 3. Customer from another zone cannot own the meter
$r = Call "POST" "/api/meters" $z1 @{ meterNumber = "T5-Y$tag"; userId = $c2; address = "12 Beach Road"; tariffCategory = "Residential" }
Check "3. Owner from another zone" $r.Status 403

# 4. Update + response shape
$r = Call "PUT" "/api/meters/$m1" $z1 @{ meterNumber = $num; userId = $c1; address = "99 Updated Road"; tariffCategory = "Commercial" }
Check "4a. ZoneAdmin updates meter" $r.Status 200
$r = Call "GET" "/api/meters/$m1" $z1 $null
Check "4b. Address persisted" $r.Json.address "99 Updated Road"
Check "4c. Tariff persisted" $r.Json.tariffCategory "Commercial"

# 5. Cross-zone: admin2 creates a meter; admin1 may not touch it
$r = Call "POST" "/api/meters" $z2 @{ meterNumber = "T5-Z$tag"; userId = $c2; address = "5 Hill Road"; tariffCategory = "Residential" }
Check "5a. Zone 2 admin creates meter" $r.Status 200
$m2 = $r.Json.meter.id
$r = Call "PUT" "/api/meters/$m2" $z1 @{ meterNumber = "T5-Z$tag"; userId = $c1; address = "hack"; tariffCategory = "Residential" }
Check "5b. Zone 1 admin edits zone 2 meter" $r.Status 403
$r = Call "PATCH" "/api/meters/$m2/status" $z1 @{ status = "Deactivated" }
Check "5c. Zone 1 admin deactivates zone 2 meter" $r.Status 403
$r = Call "POST" "/api/meters/bulk-deactivate" $z1 @{ ids = @($m1, $m2) }
Check "5d. Bulk includes another zone's meter" $r.Status 403
$r = Call "GET" "/api/meters/$m2" $z1 $null
Check "5e. Zone 1 admin reads zone 2 meter" $r.Status 403

# 6. Status changes and bulk
$r = Call "PATCH" "/api/meters/$m1/status" $z1 @{ status = "Deactivated" }
Check "6a. Deactivate" $r.Status 200
$r = Call "PATCH" "/api/meters/$m1/status" $z1 @{ status = "Active" }
Check "6b. Re-activate" $r.Status 200
$r = Call "PATCH" "/api/meters/$m1/status" $z1 @{ status = "Bogus" }
Check "6c. Invalid status" $r.Status 400
$r = Call "POST" "/api/meters/bulk-deactivate" $z1 @{ ids = @($m1) }
Check "6d. Bulk deactivate own meter" $r.Status 200
$r = Call "POST" "/api/meters/bulk-deactivate" $z1 @{ ids = @() }
Check "6e. Bulk with nothing selected" $r.Status 400

# Clean up: leave the zone 2 test meter deactivated too
Call "POST" "/api/meters/bulk-deactivate" $z2 @{ ids = @($m2) } | Out-Null
Write-Host "Test meters T5-$tag and T5-Z$tag left deactivated." -ForegroundColor Yellow