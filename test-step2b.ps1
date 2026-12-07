# MDMS Step 2b access tests.
# Usage (API must be running):
#   .\test-step2b.ps1 -Password "<your Seed:Password>"
#   .\test-step2b.ps1 -Password "<pw>" -Base "http://localhost:5222"
param(
    [Parameter(Mandatory = $true)][string]$Password,
    [string]$Base = "http://localhost:5222"
)

function Call($Method, $Path, $Token, $Body) {
    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    $args = @{ Method = $Method; Uri = "$Base$Path"; Headers = $headers; UseBasicParsing = $true }
    if ($Body) { $args["Body"] = ($Body | ConvertTo-Json); $args["ContentType"] = "application/json" }
    try {
        $r = Invoke-WebRequest @args
        return [pscustomobject]@{ Status = [int]$r.StatusCode; Json = ($r.Content | ConvertFrom-Json -ErrorAction SilentlyContinue) }
    } catch {
        $code = 0
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        return [pscustomobject]@{ Status = $code; Json = $null }
    }
}

function Login($Email) {
    $r = Call "POST" "/api/auth/login" $null @{ email = $Email; password = $Password }
    if ($r.Status -ne 200) { throw "Login failed for $Email (HTTP $($r.Status)). Check -Password / -Base." }
    return $r.Json.token
}

function Check($Name, $Actual, $Expected) {
    if ($Actual -eq $Expected) { Write-Host "PASS  $Name (got $Actual)" -ForegroundColor Green }
    else { Write-Host "FAIL  $Name (expected $Expected, got $Actual)" -ForegroundColor Red }
}

$adminZ1    = Login "admin1@mdms.example"
$enterprise = Login "enterprise@mdms.example"
$custTok    = Login "customer1_1@mdms.example"

$stamp = Get-Date -Format "HHmmss"
$newCustomer = @{ name = "Test Customer $stamp"; email = "test$stamp@mdms.example"; phone = "9876543210" }

# 1. Zone Admin creates a customer in own zone
$r = Call "POST" "/api/users" $adminZ1 $newCustomer
Check "1. ZoneAdmin POST /api/users" $r.Status 200
if ($r.Json) { Write-Host "      created id=$($r.Json.id) zoneId=$($r.Json.zoneId) emailSent=$($r.Json.emailSent)" }

# 2. Enterprise cannot create customers
$other = @{ name = "Nope $stamp"; email = "nope$stamp@mdms.example"; phone = "9876543210" }
$r = Call "POST" "/api/users" $enterprise $other
Check "2. Enterprise POST /api/users" $r.Status 403

# 3. Zone 1 admin cannot edit a zone 2 customer
$z2 = Call "GET" "/api/users?zoneId=2&role=Consumer" $enterprise $null
$z2id = $z2.Json[0].id
$r = Call "PUT" "/api/users/$z2id" $adminZ1 @{ name = "Hacked"; email = "hacked$stamp@mdms.example"; phone = "9876543210" }
Check "3. ZoneAdmin(zone1) PUT zone2 customer id=$z2id" $r.Status 403

# 4. Customer cannot list users
$r = Call "GET" "/api/users" $custTok $null
Check "4. Consumer GET /api/users" $r.Status 403

# 5. Deactivate customer, their still-valid token must stop working
$r = Call "GET" "/api/users?search=customer1_1@mdms.example" $adminZ1 $null
$cid = $r.Json[0].id
$before = Call "GET" "/api/profile" $custTok $null
Check "5a. Customer token works before deactivation" $before.Status 200
$d = Call "PATCH" "/api/users/$cid/status" $adminZ1 @{ status = "Deactivated" }
Check "5b. ZoneAdmin deactivates customer id=$cid" $d.Status 200
$after = Call "GET" "/api/profile" $custTok $null
Check "5c. Same token after deactivation" $after.Status 401

# Restore the customer so the seed data stays usable
$null = Call "PATCH" "/api/users/$cid/status" $adminZ1 @{ status = "Active" }
Write-Host "Customer id=$cid re-activated (their meters stay deactivated; re-activate from the meters screen if needed)."
