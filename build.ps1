# Windows build + tests with the built-in .NET Framework compiler (csc v4.0.30319 = C# 5).
# Same steps as build.sh. Exits non-zero on any failure.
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
exit 0
