# li114 local IIS publish: integ/linked-items-on-checkpoint 066f0c6 = checkpoint/pre-sections-20261105 (50ac447, published 3AE03B69, GA4 + live search)
# + feature/linked-subtypes (2ad060c linked items, migration 114 already applied to the local DB; a0de7e8 create-form linked stock hint).
# Add/overwrite only, no deletes, App_Data excluded, never touches Web.config. Allan GO relayed 2026-11-09 14:17 EAT (one UAC prompt).
# GET-only smoke. No login, no data writes, no print/label/ZPL endpoints, nothing to ports 9100/9101.
$ErrorActionPreference = "Stop"
$root = "C:\Users\allan\Documents\Examples\CodexAsset-wt-linked-integ"
$log = Join-Path $root "artifacts\li114-iis-publish.log"
$exitFile = Join-Path $root "artifacts\li114-iis-publish-exit.txt"
function W($m){ $line = "{0} {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $m; Add-Content $log $line; Write-Output $line }
"" | Set-Content $log -Encoding UTF8
$iisRoot = "C:\inetpub\AssetManagement"
$wcPath = Join-Path $iisRoot "Web.config"
$secrets = Join-Path $iisRoot "smtp.secrets.config"
$pool = "AssetManagement"
$pkg = "C:\Users\allan\Desktop\Staged_066f0c6"
$expectedWc = "27426D6E91024DEC055C07EE1D54ACB35A97317BE49F7A281B4D2DA39CF7D4D3"
$expectedLiveDll = "3AE03B69C802EADBA7D91DF1844104BCDD1B89243D69F084481463E0E8232CC0"
$expectedPkgDll = "46D72A2B512DFA90C4DEB27512023AA903BFC38DC7A185E6B42B3406E5A2DD7F"
$excludeNames = @("Web.config","Web.Debug.config","Web.Release.config","smtp.secrets.config","connectionStrings.config","machineKey.config","AssetManagement.Web.dll.config","STAGED_README.txt","packages.config")
$bakRoot = $null; $copyStarted = $false
Import-Module WebAdministration
function Wait-Pool($target) {
  $deadline = (Get-Date).AddSeconds(90)
  do { Start-Sleep 2; $st = (Get-WebAppPoolState -Name $pool).Value; if ($st -eq $target) { break } } while ((Get-Date) -lt $deadline)
  return $st
}
function Rollback($reason) {
  W ("ROLLBACK reason=" + $reason)
  try { if ((Get-WebAppPoolState -Name $pool).Value -eq "Started") { Stop-WebAppPool -Name $pool; W ("rb-pool=" + (Wait-Pool "Stopped")) } } catch { W ("rb-stop-warn=" + $_.Exception.Message) }
  if ($copyStarted -and $bakRoot) {
    & robocopy $bakRoot $iisRoot /E /R:1 /W:1 /NP /NFL /NDL /XF Web.config web.config smtp.secrets.config connectionStrings.config machineKey.config /XD _bak App_Data | Out-Null
    W ("rb-robocopy-exit=" + $LASTEXITCODE)
  }
  Start-WebAppPool -Name $pool
  W ("rb-pool=" + (Wait-Pool "Started"))
  W ("rb-web-dll=" + (Get-FileHash (Join-Path $iisRoot "bin\AssetManagement.Web.dll") -Algorithm SHA256).Hash)
  W ("rb-webconfig=" + (Get-FileHash $wcPath -Algorithm SHA256).Hash)
}
function Probe2($u) {
  $hr=[Net.HttpWebRequest]::Create($u); $hr.Method="GET"; $hr.AllowAutoRedirect=$false; $hr.Timeout=180000
  try { $resp=$hr.GetResponse() } catch { $resp=$_.Exception.InnerException.Response }
  if ($resp) { $sc=[int]$resp.StatusCode; $loc=$resp.Headers["Location"]; $body=""; try { $sr=New-Object IO.StreamReader($resp.GetResponseStream()); $body=$sr.ReadToEnd(); $sr.Close() } catch {}; $resp.Close(); return @($sc,$loc,$body) }
  return @("no-response","","")
}
try {
  if (Test-Path $exitFile) { Remove-Item $exitFile -Force }
  $elev = ([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
  W ("elevated=" + $elev); if (-not $elev) { throw "Not elevated" }
  if (-not (Test-Path (Join-Path $pkg "bin\AssetManagement.Web.dll"))) { throw "Package missing: $pkg" }
  if (Test-Path (Join-Path $pkg "Web.config")) { throw "Package contains a root Web.config; aborting" }
  $pkgDll = (Get-FileHash (Join-Path $pkg "bin\AssetManagement.Web.dll") -Algorithm SHA256).Hash; W ("pkg-web-dll=" + $pkgDll)
  if ($pkgDll -ne $expectedPkgDll) { throw "Package Web.dll is not the li114 066f0c6 build; aborting" }
  $wcBefore = (Get-FileHash $wcPath -Algorithm SHA256).Hash; W ("webconfig-before=" + $wcBefore)
  if ($wcBefore -ne $expectedWc) { throw "Unexpected Web.config hash; aborting" }
  $vwc = @{}; foreach ($f in @("Views\web.config","Areas\Platform\Views\Web.config")) { $p = Join-Path $iisRoot $f; if (Test-Path $p) { $vwc[$f] = (Get-FileHash $p -Algorithm SHA256).Hash } }
  $dllBefore = (Get-FileHash (Join-Path $iisRoot "bin\AssetManagement.Web.dll") -Algorithm SHA256).Hash; W ("web-dll-before=" + $dllBefore)
  if ($dllBefore -ne $expectedLiveDll) { throw "IIS Web.dll changed since check (someone else deployed); aborting" }
  $secretsBefore = if (Test-Path $secrets) { (Get-FileHash $secrets -Algorithm SHA256).Hash } else { "absent" }
  $exp = @{ "Views\web.config" = @("56048749","3414"); "Areas\Platform\Views\Web.config" = @("D754D93E","83F1") }
  foreach ($k in $exp.Keys) { $h = $vwc[$k]; $ok = ($h -and $h.StartsWith($exp[$k][0]) -and $h.EndsWith($exp[$k][1])); W ("expected-" + $k + "=" + $ok); if (-not $ok) { throw "$k hash not as expected" } }
  $secOk = $secretsBefore.StartsWith("2F729C3F") -and $secretsBefore.EndsWith("23EF"); W ("expected-smtp.secrets=" + $secOk); if (-not $secOk) { throw "smtp.secrets hash not as expected" }
  $startT = Get-Date

  $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
  $bakRoot = "C:\inetpub\_backups\AssetManagement_root_pre_li114_" + $stamp
  if (Test-Path $bakRoot) { throw "backup folder exists" }
  New-Item -ItemType Directory -Path $bakRoot -Force | Out-Null
  & robocopy $iisRoot $bakRoot /E /COPY:DAT /R:1 /W:1 /NP /NFL /NDL /XD (Join-Path $iisRoot "_bak") | Out-Null
  $rc = $LASTEXITCODE; W ("backup-robocopy-exit=" + $rc); if ($rc -ge 8) { throw "backup robocopy failed: $rc" }
  if ((Get-FileHash (Join-Path $bakRoot "Web.config") -Algorithm SHA256).Hash -ne $wcBefore) { throw "Web.config backup hash mismatch" }
  if ((Get-FileHash (Join-Path $bakRoot "bin\AssetManagement.Web.dll") -Algorithm SHA256).Hash -ne $dllBefore) { throw "Web.dll backup hash mismatch" }
  W ("bakRoot=" + $bakRoot + " files=" + (Get-ChildItem $bakRoot -Recurse -File).Count)
  Set-Content (Join-Path $root "artifacts\li114-iis-bakpath.txt") $bakRoot -Encoding ASCII

  W ("pool-before=" + (Get-WebAppPoolState -Name $pool).Value)
  if ((Get-WebAppPoolState -Name $pool).Value -eq "Started") { Stop-WebAppPool -Name $pool }
  W ("pool-stopped-state=" + (Wait-Pool "Stopped"))
  $copyStarted = $true
  & robocopy $pkg $iisRoot /E /COPY:DAT /R:2 /W:2 /NP /NFL /NDL /XF $excludeNames /XD (Join-Path $pkg "App_Data") App_Data | Out-Null
  $rc = $LASTEXITCODE; W ("copy-robocopy-exit=" + $rc); if ($rc -ge 8) { throw "copy robocopy failed: $rc" }
  if ((Get-FileHash $wcPath -Algorithm SHA256).Hash -ne $wcBefore) { throw "Web.config changed during copy" }
  W "webconfig-unchanged-by-copy=true"
  foreach ($k in $vwc.Keys) { if ((Get-FileHash (Join-Path $iisRoot $k) -Algorithm SHA256).Hash -ne $vwc[$k]) { throw "$k changed" } }; W "views-webconfigs-unchanged=true"
  $secAfter = if (Test-Path $secrets) { (Get-FileHash $secrets -Algorithm SHA256).Hash } else { "absent" }
  if ($secAfter -ne $secretsBefore) { throw "smtp.secrets.config changed" }; W "secrets-unchanged=true"
  $mismatch = 0; $checked = 0
  Get-ChildItem $pkg -Recurse -File | ForEach-Object {
    if ($excludeNames -contains $_.Name) { return }
    if ($_.FullName.Substring($pkg.Length).TrimStart('\') -like "App_Data\*") { return }
    $rel = $_.FullName.Substring($pkg.Length).TrimStart('\'); $d = Join-Path $iisRoot $rel; $checked++
    if (-not (Test-Path $d) -or (Get-FileHash $d -Algorithm SHA256).Hash -ne (Get-FileHash $_.FullName -Algorithm SHA256).Hash) { $mismatch++; W ("hash-mismatch=" + $rel) }
  }
  W ("all-files-checked=" + $checked + " mismatches=" + $mismatch); if ($mismatch -gt 0) { throw "hash mismatches after copy" }
  foreach ($n in @("Web","Application","Infrastructure","Domain")) { $f = Join-Path $iisRoot ("bin\AssetManagement." + $n + ".dll"); W ("iis-" + $n + "-dll-sha256=" + (Get-FileHash $f -Algorithm SHA256).Hash) }

  Start-WebAppPool -Name $pool
  W ("pool-after=" + (Wait-Pool "Started"))
  W ("PUBLISHED_AT=" + (Get-Date -Format "yyyy-MM-dd HH:mm:ss") + " EAT")
  $bad = @()
  foreach ($p in @("/Account/Login","/nis/Account/Login","/A46138179/Account/Login")) {
    $r = Probe2 ("http://127.0.0.1:8080" + $p); $ys = ($r[2] -match 'Server Error in|Runtime Error'); W ("smoke " + $p + "=" + $r[0] + " ysod=" + $ys); if ($r[0] -ne 200 -or $ys) { $bad += $p }
  }
  foreach ($p in @("/nis/AssetSubTypeLinks","/A46138179/AssetSubTypeLinks","/nis/AssetSubTypeLinks/Create","/nis/PurchaseRequests/Create","/nis/PurchaseRequests/LinkedStockHints?assetSubTypeId=2800","/nis/Assets","/A46138179/Assets","/nis/Reports","/nis/AssetSubTypes","/nis/Settings")) {
    $r = Probe2 ("http://127.0.0.1:8080" + $p); $ys = ($r[2] -match 'Server Error in|Runtime Error'); W ("smoke-anon " + $p + "=" + $r[0] + " loc=" + $r[1] + " ysod=" + $ys); if (-not ((($r[0] -eq 302 -or $r[0] -eq 301) -and $r[1] -match "Login") -or $r[0] -eq 401) -or $ys) { $bad += ("anon " + $p) }
  }
  foreach ($s in @("purchase-request-linked-stock.js","reports.js","live-filter.js","ga4-consent.js","purchase-request-create.js")) {
    $r = Probe2 ("http://127.0.0.1:8080/Scripts/app/" + $s); $ok = $false
    if ($r[0] -eq 200) { $loc = (Get-FileHash (Join-Path $iisRoot ("Scripts\app\" + $s)) -Algorithm SHA256).Hash; $pk = (Get-FileHash (Join-Path $pkg ("Scripts\app\" + $s)) -Algorithm SHA256).Hash; $ok = ($loc -eq $pk) -and ($r[2].Length -gt 100) }
    W ("smoke script " + $s + "=" + $r[0] + " len=" + $r[2].Length + " disk-matches-pkg=" + $ok); if (-not $ok) { $bad += ("script " + $s) }
  }
  Start-Sleep 3
  $ev = @(Get-WinEvent -FilterHashtable @{LogName="Application"; StartTime=$startT} -ErrorAction SilentlyContinue | ? { $_.ProviderName -match "ASP.NET|W3SVC|WAS|IIS|\.NET Runtime|Application Error" -and $_.Level -le 3 })
  W ("app-event-warn-or-error-since-start=" + $ev.Count); foreach ($e in $ev) { W ("event " + $e.TimeCreated + " " + $e.ProviderName + " id=" + $e.Id) }
  try { $site = Get-Website | ? { $_.PhysicalPath -match "AssetManagement" } | Select -First 1; $ld = [Environment]::ExpandEnvironmentVariables($site.logFile.directory) + "\W3SVC" + $site.id; $lf = Get-ChildItem $ld -File | Sort LastWriteTime -Desc | Select -First 1; $since = $startT.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss"); $n500 = @(Get-Content $lf.FullName | ? { $_ -notmatch "^#" -and $_.Substring(0,19) -ge $since -and $_ -match " 50\d \d+ \d+ \d+$" }).Count; W ("iis-log-5xx-since-start=" + $n500 + " file=" + $lf.Name) } catch { W ("iis-log-check-warn=" + $_.Exception.Message) }
  if ($bad.Count -gt 0) { throw ("smoke failing: " + ($bad -join ", ")) }
  $iisDll = (Get-FileHash (Join-Path $iisRoot "bin\AssetManagement.Web.dll") -Algorithm SHA256).Hash; W ("iis-web-dll-final=" + $iisDll); if ($iisDll -ne $expectedPkgDll) { throw "IIS Web.dll does not match package after publish" }
  $wcFinal = (Get-FileHash $wcPath -Algorithm SHA256).Hash; W ("webconfig-final=" + $wcFinal + " unchanged=" + ($wcFinal -eq $wcBefore))
  if ($wcFinal -ne $wcBefore) { throw "Web.config changed" }
  W "PUBLISH_DONE"
  "0" | Set-Content $exitFile; W "DONE"; exit 0
} catch {
  W ("ERROR=" + $_.Exception.Message)
  try { if ($copyStarted) { Rollback $_.Exception.Message } } catch { W ("ROLLBACK-ERROR=" + $_.Exception.Message) }
  "1" | Set-Content $exitFile; exit 1
}
