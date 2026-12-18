# Windows build + tests with the built-in .NET Framework compiler (csc v4.0.30319 = C# 5).
# Same steps as build.sh, plus the live-provider UI self-test in CI. Exits non-zero on any failure.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Fail([string]$message) { Write-Host "FAIL: $message"; exit 1 }

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { Fail "csc not found at $csc" }
New-Item -ItemType Directory -Force -Path out | Out-Null

$core  = @(Get-ChildItem src\Core\*.cs | ForEach-Object { $_.FullName })
$tests = @(Get-ChildItem tests\*.cs | ForEach-Object { $_.FullName })
$win   = @(Get-ChildItem src\Win\*.cs | ForEach-Object { $_.FullName })
$probe = @(Get-ChildItem tools\Probe\*.cs | ForEach-Object { $_.FullName })

# Core stays pure: no Win32, WinForms or WMI.
if (Select-String -Path src\Core\*.cs -Pattern 'DllImport|System\.Windows\.Forms|System\.Management' -Quiet) { Fail 'src/Core is not pure' }

# The Probe stays read-only: it must never reference the write code (M2).
if (Select-String -Path tools\Probe\*.cs -Pattern 'ReadWrite|IncaWrites|ApplyPipeline|SettingValue' -Quiet) { Fail 'tools/Probe references write code' }

& $csc /nologo /target:exe /platform:x64 /optimize+ /out:out\CoreTests.exe $core $tests
if ($LASTEXITCODE -ne 0) { Fail 'compiling the Core tests' }
& .\out\CoreTests.exe tests\fixtures
if ($LASTEXITCODE -ne 0) { Fail 'Core tests' }

& $csc /nologo /target:exe /platform:x64 /optimize+ /out:out\PawTune-Probe.exe `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll $core $win $probe
if ($LASTEXITCODE -ne 0) { Fail 'compiling PawTune-Probe.exe' }

# End-to-end: the probe against the published INCA capture.
Remove-Item -Recurse -Force out\replay -ErrorAction SilentlyContinue
& .\out\PawTune-Probe.exe --replay tests\fixtures\inca-8k-receiver-fw18.txt --no-capture --out out\replay
if ($LASTEXITCODE -ne 0) { Fail "replay probe exited $LASTEXITCODE" }
if (-not (Select-String -Path out\replay\probe-report.json -SimpleMatch -Quiet -Pattern '"0.0.0.18 (37B0:0010)"')) { Fail 'receiver firmware missing from probe-report.json' }
if (-not (Select-String -Path out\replay\summary.txt -SimpleMatch -Quiet -Pattern '4000 Hz')) { Fail 'polling rate missing from summary.txt' }
if (-not (Select-String -Path out\replay\commands-sent.txt -SimpleMatch -Quiet -Pattern 't02 p01 c80')) { Fail 'commands-sent.txt is missing reads' }
if (Select-String -Path out\replay\commands-sent.txt -CaseSensitive -Quiet -Pattern ' c[0-7][0-9a-f]') { Fail 'write opcode in commands-sent.txt' }
Write-Host 'probe replay: ok'

# FwInspect: offline, read-only analysis of a firmware file. It is built from FwInspector.cs and IncaIds.cs only (so it
# cannot reach the write code) and its sources must not touch devices, the network or files it was not given.
$fwGuard = 'ReadWrite|IncaWrites|ApplyPipeline|SettingValue|HidFeature|SetFeature|GetFeature|DllImport|System\.Net|File\.(Write|Delete|Create|Move|Copy|Append)|FileMode\.(Create|Append|OpenOrCreate|Truncate)|Process\.Start'
if (Select-String -Path tools\FwInspect\*.cs, src\Core\FwInspector.cs -Pattern $fwGuard -Quiet) { Fail 'FwInspect references device, network or write code' }
$fwSources = @('src\Core\FwInspector.cs', 'src\Core\IncaIds.cs') + @(Get-ChildItem tools\FwInspect\*.cs | ForEach-Object { $_.FullName })
& $csc /nologo /target:exe /platform:x64 /optimize+ /out:out\FwInspect.exe $fwSources
if ($LASTEXITCODE -ne 0) { Fail 'compiling FwInspect.exe' }
$fw = (& .\out\FwInspect.exe tests\fixtures\synthetic-fw.hex) -join "`n"
if ($LASTEXITCODE -ne 0) { Fail "FwInspect exited $LASTEXITCODE" }
if ($fw -notmatch 'Format: Intel HEX') { Fail 'FwInspect did not recognise the synthetic Intel HEX fixture' }
if ($fw -notmatch 'Cortex-M vector tables found: 1') { Fail 'FwInspect did not find the synthetic vector table' }
if ($fw -notmatch 'Nothing was sent anywhere') { Fail 'FwInspect report footer missing' }
$fwCmp = (& .\out\FwInspect.exe --compare tests\fixtures\synthetic-fw.hex tests\fixtures\synthetic-fw.hex) -join "`n"
if ($LASTEXITCODE -ne 0) { Fail "FwInspect --compare exited $LASTEXITCODE" }
if ($fwCmp -notmatch 'identical') { Fail 'FwInspect --compare did not recognise two identical files' }
Write-Host 'fwinspect: ok'

# The app: Core + Win + App in one exe. Win32 calls stay in src/Win; the UI layer has none.
if (Select-String -Path src\App\*.cs -Pattern 'DllImport' -Quiet) { Fail 'DllImport in src/App' }
$app = @(Get-ChildItem src\App\*.cs | ForEach-Object { $_.FullName })
& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:out\PawTune.exe `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll $core $win $app
if ($LASTEXITCODE -ne 0) { Fail 'compiling PawTune.exe' }

# PawTune.exe is a GUI program, so its console output is captured to a file. A hung window is killed after 4 minutes.
function Invoke-UiSelfTest([string[]]$argList, [string]$label) {
    $log = Join-Path $PWD "out\selftest-$label.txt"
    $p = Start-Process -FilePath (Join-Path $PWD 'out\PawTune.exe') -ArgumentList $argList -PassThru -NoNewWindow `
        -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $null = $p.Handle   # keeps the exit code readable once the process has ended
    if (-not $p.WaitForExit(240000)) { try { $p.Kill() } catch { }; Fail "ui selftest ($label) did not finish in 240 s" }
    $text = ''
    if (Test-Path $log) { $text = [string](Get-Content $log -Raw) }
    if ($p.ExitCode -ne 0 -or $text -notmatch 'ui selftest: ok') { Write-Host $text; Fail "ui selftest ($label) exited $($p.ExitCode)" }
    Write-Host "ui selftest ($label): ok"
}
# With the simulated INCA: nothing is sent to a real mouse.
Invoke-UiSelfTest @('--demo', '--selftest-ui') 'demo'
# Without --demo the app builds the real Windows device provider and may read a connected INCA (and save its stock
# snapshot), so this pass runs only on the CI runner, which has no mouse of its own to read.
if ($env:GITHUB_ACTIONS -eq 'true') { Invoke-UiSelfTest @('--selftest-ui') 'live' }
else { Write-Host 'ui selftest (live provider): skipped here; it runs in CI because it could read your real INCA' }
exit 0
