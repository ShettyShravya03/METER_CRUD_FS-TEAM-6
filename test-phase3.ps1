# MDMS Phase 3 end-to-end smoke test (needs the stack running).
#   docker compose up --build        (in another terminal)
#   .\test-phase3.ps1 -Password 'Mdms@Dev2026!'
# Covers: health, billing + duplicate guard, mock payment, alerts, scope
# checks, and the bulk command flow API -> PostgreSQL -> RabbitMQ -> Worker.
param(
    [Parameter(Mandatory = $true)][string]$Password,
    [string]$Base = "http://localhost:5222",
    [int]$Year = (Get-Date).AddMonths(-1).Year,
    [int]$Month = (Get-Date).AddMonths(-1).Month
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

Check "API health" (Call "GET" "/health" $null $null).Status 200

$ent = Login "enterprise@mdms.example"
$z1  = Login "admin1@mdms.example"
$z2  = Login "admin2@mdms.example"
$cus = Login "customer1_1@mdms.example"

# Pick meters: one owned by the consumer, one in zone 2.
$mine  = (Call "GET" "/api/meters?pageSize=100" $cus $null).Json.items
$meter = $mine[0]
$z2m   = (Call "GET" "/api/meters?pageSize=100" $z2 $null).Json.items[0]
Write-Host "Using meter $($meter.meterNumber) (id $($meter.id)); zone-2 meter id $($z2m.id)"

Write-Host "`n--- Billing ---"
$gen = @{ meterId = $meter.id; year = $Year; month = $Month }
$r1 = Call "POST" "/api/billing/generate" $ent $gen
if ($r1.Status -eq 409) { Write-Host "(bill already existed from a previous run)" }
else { Check "Generate bill" $r1.Status 201 }
Check "Duplicate bill rejected" (Call "POST" "/api/billing/generate" $ent $gen).Status 409
Check "Consumer cannot bill another meter" (Call "POST" "/api/billing/generate" $cus @{ meterId = $z2m.id; year = $Year; month = $Month }).Status 403

$bills = (Call "GET" "/api/bills?meterId=$($meter.id)" $cus $null).Json.items
$bill = $bills | Where-Object { $_.status -ne "Paid" } | Select-Object -First 1
Check "Consumer sees own bills" ($bills.Count -ge 1) $true
Check "Zone 2 admin cannot read the bill" (Call "GET" "/api/bills/$($bill.id)" $z2 $null).Status 404

Write-Host "`n--- Mock payment ---"
Check "Admin cannot pay" (Call "POST" "/api/bills/$($bill.id)/payments/mock" $ent @{ method = "UPI" }).Status 403
$fail = Call "POST" "/api/bills/$($bill.id)/payments/mock" $cus @{ method = "Card"; simulateOutcome = "Failure" }
Check "Failed payment recorded" $fail.Json.transaction.status "Failed"
Check "Bill still unpaid" ($fail.Json.bill.status -ne "Paid") $true
$ok = Call "POST" "/api/bills/$($bill.id)/payments/mock" $cus @{ method = "UPI"; simulateOutcome = "Success" }
Check "Successful payment" $ok.Json.transaction.status "Succeeded"
Check "Bill marked paid" $ok.Json.bill.status "Paid"
Check "Second payment rejected" (Call "POST" "/api/bills/$($bill.id)/payments/mock" $cus @{ method = "UPI" }).Status 409

Write-Host "`n--- Alerts ---"
Check "Evaluate alert" (Call "POST" "/api/alerts/evaluate" $ent $gen).Status 200
Check "Consumer can list alerts" (Call "GET" "/api/alerts?type=HighConsumption" $cus $null).Status 200
Check "Consumer cannot evaluate" (Call "POST" "/api/alerts/evaluate" $cus $gen).Status 403

Write-Host "`n--- Bulk commands (RabbitMQ -> Worker) ---"
$zoneMeters = (Call "GET" "/api/meters?pageSize=5" $z1 $null).Json.items
$ids = @($zoneMeters | ForEach-Object { $_.id })
$bulk = Call "POST" "/api/meter-commands/bulk" $z1 @{ commandType = "PingMeter"; meterIds = $ids }
Check "Bulk accepted" $bulk.Status 202
Check "All commands queued" $bulk.Json.pending 0
Check "Zone admin cannot target other zone" (Call "POST" "/api/meter-commands/bulk" $z1 @{ commandType = "PingMeter"; meterIds = @($z2m.id) }).Status 403
Check "Consumer cannot send commands" (Call "POST" "/api/meter-commands/bulk" $cus @{ commandType = "PingMeter"; meterIds = $ids }).Status 403

$rid = $bulk.Json.requestId
$summary = $null
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Seconds 1
    $summary = (Call "GET" "/api/meter-commands/$rid" $z1 $null).Json
    if ($summary.isComplete) { break }
}
Check "Worker finished the request" $summary.isComplete $true
Check "Every command reached a final state" ($summary.succeeded + $summary.failed) $ids.Count
$cmds = (Call "GET" "/api/meter-commands/$rid/commands" $z1 $null).Json
Write-Host ($cmds | Select-Object meterNumber, status, resultMessage | Format-Table | Out-String)

$latest = Call "POST" "/api/meter-commands/bulk" $z1 @{ commandType = "RequestLatestReading"; meterIds = @($ids[0]) }
Check "Latest-reading request accepted" $latest.Status 202

Write-Host ""
if ($script:fails -eq 0) { Write-Host "ALL CHECKS PASSED" -ForegroundColor Green; exit 0 }
else { Write-Host "$($script:fails) CHECK(S) FAILED" -ForegroundColor Red; exit 1 }
