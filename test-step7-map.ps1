# MDMS Step 7 map API tests.
# Usage (API running with the Step 7 MapController):
#   Set-ExecutionPolicy -Scope Process Bypass
#   .\test-step7-map.ps1 -Password 'Mdms@Dev2026!'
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

$ent = Login "enterprise@mdms.example"
$z1 = Login "admin1@mdms.example"
$cust = Login "customer1_2@mdms.example"

# 1. Access control
Check "1a. No token" (Call "GET" "/api/map/zones" $null $null).Status 401
Check "1b. Zone Admin" (Call "GET" "/api/map/zones" $z1 $null).Status 403
Check "1c. Customer" (Call "GET" "/api/map/zones" $cust $null).Status 403
Check "1d. Zone Admin popup details" (Call "GET" "/api/map/zones/1" $z1 $null).Status 403

# 2. Marker list
$r = Call "GET" "/api/map/zones" $ent $null
Check "2a. Enterprise marker list" $r.Status 200
$zones = @($r.Json)
Check "2b. At least 4 zones" ($zones.Count -ge 4) $true
$unplaced = @($zones | Where-Object { $_.latitude -eq 0 -and $_.longitude -eq 0 })
if ($unplaced.Count -gt 0) {
    Write-Host "WARN  $($unplaced.Count) zone(s) have no coordinates (run fix-zone-coordinates.sql): $(($unplaced | ForEach-Object { $_.name }) -join ', ')" -ForegroundColor Yellow
}

# 3. Popup details
$id = $zones[0].id
$s = Call "GET" "/api/map/zones/$id" $ent $null
Check "3a. Zone details" $s.Status 200
Write-Host "      $($s.Json.name): customers=$($s.Json.customerCount) meters=$($s.Json.meterCount) monthly=$($s.Json.monthlyConsumption) kWh critical=$($s.Json.criticalAlerts)"
Check "3b. Has customer count" ($null -ne $s.Json.customerCount) $true
Check "3c. Has monthly consumption" ($null -ne $s.Json.monthlyConsumption) $true
Check "3d. Has critical alert count" ($null -ne $s.Json.criticalAlerts) $true
Check "3e. Unknown zone" (Call "GET" "/api/map/zones/99999" $ent $null).Status 404