# MDMS Step 6 zone API tests (no Backend code changed in this step; this
# proves the zone rules the new Frontend dialogs depend on).
# Usage (API running):
#   Set-ExecutionPolicy -Scope Process Bypass
#   .\test-step6-zones.ps1 -Password 'Mdms@Dev2026!'
# Creates one test zone "T6 Zone nnnn" and leaves it deactivated.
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

$tag = Get-Random -Minimum 1000 -Maximum 9999
$zone = @{
    name = "T6 Zone $tag"; location = "Test City"; pincode = "575001"
    description = "Created by test-step6"; latitude = 12.9; longitude = 74.8
    adminName = "T6 Admin $tag"; adminEmail = "t6admin$tag@mdms.example"; adminPhone = "9876543210"
}

# 1. Only the Enterprise Admin can manage zones
Check "1a. No token" (Call "POST" "/api/zones" $null $zone).Status 401
Check "1b. Zone Admin creates zone" (Call "POST" "/api/zones" $z1 $zone).Status 403
Check "1c. Customer creates zone" (Call "POST" "/api/zones" $cust $zone).Status 403

# 2. Enterprise creates a zone (and its admin)
$r = Call "POST" "/api/zones" $ent $zone
Check "2a. Enterprise creates zone" $r.Status 200
$zid = $r.Json.zone.id
Write-Host "      zone id=$zid emailSent=$($r.Json.emailSent)"

# 3. Business rules
$dupName = $zone.Clone(); $dupName.adminEmail = "other$tag@mdms.example"
Check "3a. Duplicate zone name" (Call "POST" "/api/zones" $ent $dupName).Status 409
$dupMail = $zone.Clone(); $dupMail.name = "T6 Other $tag"
Check "3b. Duplicate admin email" (Call "POST" "/api/zones" $ent $dupMail).Status 409
$badPin = $zone.Clone(); $badPin.name = "T6 Pin $tag"; $badPin.adminEmail = "pin$tag@mdms.example"; $badPin.pincode = "12"
Check "3c. Invalid pincode" (Call "POST" "/api/zones" $ent $badPin).Status 400

# 4. Update
$upd = @{ name = $zone.name; location = "Updated City"; pincode = "575002"; description = "Updated"; latitude = 13.0; longitude = 74.9 }
Check "4a. Enterprise updates zone" (Call "PUT" "/api/zones/$zid" $ent $upd).Status 200
$g = Call "GET" "/api/zones/$zid" $ent $null
Check "4b. Location persisted" $g.Json.location "Updated City"
Check "4c. Zone Admin updates zone" (Call "PUT" "/api/zones/$zid" $z1 $upd).Status 403

# 5. Impact count and status changes
$i = Call "GET" "/api/zones/$zid/impact" $ent $null
Check "5a. Impact available" $i.Status 200
Write-Host "      affectedMeters=$($i.Json.affectedMeters) affectedUsers=$($i.Json.affectedUsers)"
Check "5b. Zone Admin reads impact" (Call "GET" "/api/zones/$zid/impact" $z1 $null).Status 403
Check "5c. Zone Admin deactivates zone" (Call "PATCH" "/api/zones/$zid/status" $z1 @{ status = "Deactivated" }).Status 403
Check "5d. Invalid status" (Call "PATCH" "/api/zones/$zid/status" $ent @{ status = "Bogus" }).Status 400
Check "5e. Enterprise deactivates zone" (Call "PATCH" "/api/zones/$zid/status" $ent @{ status = "Deactivated" }).Status 200
Check "5f. Enterprise re-activates zone" (Call "PATCH" "/api/zones/$zid/status" $ent @{ status = "Active" }).Status 200

Call "PATCH" "/api/zones/$zid/status" $ent @{ status = "Deactivated" } | Out-Null
Write-Host "Test zone 'T6 Zone $tag' left deactivated." -ForegroundColor Yellow