# MDMS Step 2 notification tests.
# Usage (API must be running):
#   Set-ExecutionPolicy -Scope Process Bypass
#   .\test-step2-notifications.ps1 -Password 'Mdms@Dev2026!'
# NOTE: this marks seeded notifications as read. To reset for a re-run, run in
# the Neon SQL Editor:  UPDATE "Notifications" SET "IsRead" = false;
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

function TryLogin($Email) {
    $r = Call "POST" "/api/auth/login" $null @{ email = $Email; password = $Password }
    if ($r.Status -eq 200) { return $r.Json.token }
    return $null
}

# Find two customers that currently have unread notifications.
$found = @()
foreach ($z in 1..4) {
    foreach ($n in 1..12) {
        if ($found.Count -ge 2) { break }
        $tok = TryLogin "customer${z}_${n}@mdms.example"
        if (-not $tok) { continue }
        $list = Call "GET" "/api/notifications?unreadOnly=true" $tok $null
        $items = @($list.Json)
        if ($items.Count -gt 0 -and $items[0].id) {
            $found += [pscustomobject]@{ Token = $tok; Items = $items }
        }
    }
}

if ($found.Count -lt 2) {
    Write-Host "Need two customers with unread notifications. Reset with: UPDATE `"Notifications`" SET `"IsRead`" = false;" -ForegroundColor Yellow
    exit 1
}

$a = $found[0]; $b = $found[1]
$aId = $a.Items[0].id
$bId = $b.Items[0].id

# 1. Unauthenticated
$r = Call "GET" "/api/notifications/summary" $null $null
Check "1. Summary without token" $r.Status 401

# 2. Summary works
$sa = Call "GET" "/api/notifications/summary" $a.Token $null
Check "2. Summary with token" $sa.Status 200
$before = [int]$sa.Json.unreadCount
Write-Host "      user A unread=$before, latest=$(@($sa.Json.latest).Count)"

# 3. Mark one read -> count drops by 1
$m = Call "PATCH" "/api/notifications/$aId/read" $a.Token $null
Check "3a. Mark own notification read" $m.Status 200
Check "3b. Unread count dropped by 1" ([int]$m.Json.unreadCount) ($before - 1)

# 4. Cannot touch another user's notification; their count is unchanged
$sb = Call "GET" "/api/notifications/summary" $b.Token $null
$bBefore = [int]$sb.Json.unreadCount
$x = Call "PATCH" "/api/notifications/$bId/read" $a.Token $null
Check "4a. A marks B's notification" $x.Status 404
$sb2 = Call "GET" "/api/notifications/summary" $b.Token $null
Check "4b. B's unread count unchanged" ([int]$sb2.Json.unreadCount) $bBefore

# 5. Mark all read
$all = Call "POST" "/api/notifications/read-all" $a.Token $null
Check "5a. Read-all" $all.Status 200
$sa2 = Call "GET" "/api/notifications/summary" $a.Token $null
Check "5b. Unread count is 0" ([int]$sa2.Json.unreadCount) 0
$sb3 = Call "GET" "/api/notifications/summary" $b.Token $null
Check "5c. B still unaffected by A's read-all" ([int]$sb3.Json.unreadCount) $bBefore