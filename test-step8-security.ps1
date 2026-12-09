# MDMS Step 8 security tests: role and data-scope enforcement on read endpoints,
# object-level access, and bad tokens.
# Usage (API running, rebuilt with the Step 8 controllers):
#   Set-ExecutionPolicy -Scope Process Bypass
#   .\test-step8-security.ps1 -Password 'Mdms@Dev2026!'
param(
    [Parameter(Mandatory = $true)][string]$Password,
    [string]$Base = "http://localhost:5222"
)

$script:fails = 0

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
    else { Write-Host "FAIL  $Name (expected $Expected, got $Actual)" -ForegroundColor Red; $script:fails++ }
}

function Login($Email) {
    $r = Call "POST" "/api/auth/login" $null @{ email = $Email; password = $Password }
    if ($r.Status -ne 200) { Write-Host "Login failed for $Email ($($r.Status))" -ForegroundColor Yellow; exit 1 }
    return $r.Json.token
}

$ent  = Login "enterprise@mdms.example"
$z1   = Login "admin1@mdms.example"
$z2   = Login "admin2@mdms.example"
$cA   = Login "customer1_2@mdms.example"
$cB   = Login "customer1_3@mdms.example"

Write-Host "`n== Audit logs (Enterprise only)"
Check "audit: no token"        (Call "GET" "/api/audit-logs" $null $null).Status 401
Check "audit: customer"        (Call "GET" "/api/audit-logs" $cA $null).Status 403
Check "audit: zone admin"      (Call "GET" "/api/audit-logs" $z1 $null).Status 403
Check "audit: enterprise"      (Call "GET" "/api/audit-logs" $ent $null).Status 200

Write-Host "`n== Alerts (admins only, zone-scoped)"
Check "alerts: customer"       (Call "GET" "/api/alerts" $cA $null).Status 403
$a1 = Call "GET" "/api/alerts" $z1 $null
Check "alerts: zone admin"     $a1.Status 200
$zones1 = @($a1.Json | ForEach-Object { $_.zoneId } | Select-Object -Unique)
Check "alerts: zone admin sees one zone only" ($zones1.Count -le 1) $true
$a1b = Call "GET" "/api/alerts?zoneId=2" $z1 $null
Check "alerts: zoneId=2 override ignored" (@($a1b.Json).Count) (@($a1.Json).Count)
$ae = Call "GET" "/api/alerts" $ent $null
Check "alerts: enterprise sees all zones" ((@($ae.Json | ForEach-Object { $_.zoneId } | Select-Object -Unique)).Count -ge 2) $true

Write-Host "`n== Settings"
Check "settings: customer"     (Call "GET" "/api/settings" $cA $null).Status 403
Check "settings: customer with zoneId" (Call "GET" "/api/settings?zoneId=2" $cA $null).Status 403
$s1 = Call "GET" "/api/settings" $z1 $null
$s1b = Call "GET" "/api/settings?zoneId=2" $z1 $null
Check "settings: zone admin" $s1.Status 200
Check "settings: zoneId=2 returns own zone" $s1b.Json.zoneId $s1.Json.zoneId
Check "settings: enterprise defaults" (Call "GET" "/api/settings" $ent $null).Status 200

Write-Host "`n== Analytics"
Check "enterprise-dashboard: customer"   (Call "GET" "/api/analytics/enterprise-dashboard" $cA $null).Status 403
Check "enterprise-dashboard: zone admin" (Call "GET" "/api/analytics/enterprise-dashboard" $z1 $null).Status 403
Check "enterprise-dashboard: enterprise" (Call "GET" "/api/analytics/enterprise-dashboard" $ent $null).Status 200
Check "zone-comparison: customer"        (Call "GET" "/api/analytics/zone-comparison" $cA $null).Status 403
Check "zone-comparison: zone admin"      (Call "GET" "/api/analytics/zone-comparison" $z1 $null).Status 403
Check "zone-comparison: enterprise"      (Call "GET" "/api/analytics/zone-comparison" $ent $null).Status 200
Check "zone-dashboard: customer"         (Call "GET" "/api/analytics/zone-dashboard?zoneId=1" $cA $null).Status 403
Check "zone-dashboard: enterprise"       (Call "GET" "/api/analytics/zone-dashboard?zoneId=1" $ent $null).Status 403
Check "zone-dashboard: zone admin"       (Call "GET" "/api/analytics/zone-dashboard?zoneId=2" $z1 $null).Status 200
Check "user-dashboard: zone admin"       (Call "GET" "/api/analytics/user-dashboard?userId=1" $z1 $null).Status 403
Check "user-dashboard: customer"         (Call "GET" "/api/analytics/user-dashboard?userId=1" $cA $null).Status 200

Write-Host "`n== Object-level access (IDs changed in the request)"
$bills = Call "GET" "/api/bills" $cB $null
$otherBill = @($bills.Json.items)[0].id
Check "customer B has a bill to test with" ($null -ne $otherBill) $true
Check "bill: customer A reads customer B's bill"  (Call "GET" "/api/bills/$otherBill" $cA $null).Status 403
Check "bill pdf: customer A reads B's bill PDF"   (Call "GET" "/api/bills/$otherBill/pdf" $cA $null).Status 403
Check "bill pdf: customer B reads own bill PDF"   (Call "GET" "/api/bills/$otherBill/pdf" $cB $null).Status 200
$z2cust = (@((Call "GET" "/api/users" $z2 $null).Json) | Where-Object { $_.status -eq "Active" } | Select-Object -First 1).id
$r = Call "GET" "/api/users/$z2cust" $z1 $null
Check "user: zone 1 admin reads zone 2 customer" (@(403, 404) -contains $r.Status) $true
$r = Call "GET" "/api/meters?userId=$z2cust" $cA $null
Check "meters: customer lists another user's meters" (@(403, 200) -contains $r.Status) $true
if ($r.Status -eq 200) {
    $foreign = @($r.Json.items) | Where-Object { $_.userId -eq $z2cust }
    Check "meters: none of them belong to the other user" (@($foreign).Count) 0
}

Write-Host "`n== Bad tokens"
$tampered = $z1.Substring(0, $z1.Length - 3) + "abc"
Check "tampered signature"   (Call "GET" "/api/users" $tampered $null).Status 401
Check "malformed token"      (Call "GET" "/api/users" "not.a.jwt" $null).Status 401
$parts = $z1.Split('.')
$payload = $parts[1].Replace('-', '+').Replace('_', '/'); while ($payload.Length % 4) { $payload += '=' }
$json = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) -replace 'ZoneAdmin', 'Enterprise'
$forged = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($json)).TrimEnd('=').Replace('+', '-').Replace('/', '_')
Check "forged role claim (signature kept)" (Call "GET" "/api/audit-logs" "$($parts[0]).$forged.$($parts[2])" $null).Status 401

Write-Host ""
if ($script:fails -eq 0) { Write-Host "ALL CHECKS PASSED" -ForegroundColor Green }
else { Write-Host "$($script:fails) CHECK(S) FAILED" -ForegroundColor Red }