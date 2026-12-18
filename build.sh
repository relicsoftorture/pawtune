#!/usr/bin/env bash
# Local build + tests with Mono (C# 5, same language level as Windows' built-in csc).
set -euo pipefail
cd "$(dirname "$0")"
shopt -s nullglob
mkdir -p out
core=(src/Core/*.cs)
# Core stays pure: no Win32, WinForms or WMI.
if grep -Eq 'DllImport|System\.Windows\.Forms|System\.Management' "${core[@]}"; then echo "FAIL: src/Core is not pure"; exit 1; fi
# The Probe stays read-only: it must never reference the write code (M2).
if grep -Eq 'ReadWrite|IncaWrites|ApplyPipeline|SettingValue' tools/Probe/*.cs; then echo "FAIL: tools/Probe references write code"; exit 1; fi
mcs -langversion:5 -nologo -target:exe -out:out/CoreTests.exe "${core[@]}" tests/*.cs
mono out/CoreTests.exe tests/fixtures

# End-to-end: the probe against the published INCA capture (no device, no Win32 calls in replay mode).
mcs -langversion:5 -nologo -target:exe -out:out/PawTune-Probe.exe -r:System.Windows.Forms -r:System.Drawing -r:System.Management \
    "${core[@]}" src/Win/*.cs tools/Probe/*.cs
rm -rf out/replay
mono out/PawTune-Probe.exe --replay tests/fixtures/inca-8k-receiver-fw18.txt --no-capture --out out/replay
grep -q '"0.0.0.18 (37B0:0010)"' out/replay/probe-report.json
grep -q '4000 Hz' out/replay/summary.txt
grep -q 't02 p01 c80' out/replay/commands-sent.txt
# `! grep` would never fail under set -e, so test explicitly: no write opcode (command < 0x80) was sent.
if grep -Eq ' c[0-7][0-9a-f]' out/replay/commands-sent.txt; then echo "FAIL: write opcode in commands-sent.txt"; exit 1; fi
echo "probe replay: ok"

# FwInspect: offline, read-only analysis of a firmware file. It is built from FwInspector.cs and IncaIds.cs only (so it
# cannot reach the write code) and its sources must not touch devices, the network or files it was not given.
if grep -Eq 'ReadWrite|IncaWrites|ApplyPipeline|SettingValue|HidFeature|SetFeature|GetFeature|DllImport|System\.Net|File\.(Write|Delete|Create|Move|Copy|Append)|FileMode\.(Create|Append|OpenOrCreate|Truncate)|Process\.Start' tools/FwInspect/*.cs src/Core/FwInspector.cs; then echo "FAIL: FwInspect references device, network or write code"; exit 1; fi
mcs -langversion:5 -nologo -target:exe -out:out/FwInspect.exe src/Core/FwInspector.cs src/Core/IncaIds.cs tools/FwInspect/*.cs
fw=$(mono out/FwInspect.exe tests/fixtures/synthetic-fw.hex)
echo "$fw" | grep -q 'Format: Intel HEX'
echo "$fw" | grep -q 'Cortex-M vector tables found: 1'
echo "$fw" | grep -q 'Nothing was sent anywhere'
fwcmp=$(mono out/FwInspect.exe --compare tests/fixtures/synthetic-fw.hex tests/fixtures/synthetic-fw.hex)
echo "$fwcmp" | grep -q 'identical'
echo "fwinspect: ok"

# The app: Core + Win + App in one exe. Win32 calls stay in src/Win; the UI layer has none.
if grep -Eq 'DllImport' src/App/*.cs; then echo "FAIL: DllImport in src/App"; exit 1; fi
mcs -langversion:5 -nologo -target:winexe -out:out/PawTune.exe -r:System.Windows.Forms -r:System.Drawing -r:System.Management \
    "${core[@]}" src/Win/*.cs src/App/*.cs
if command -v xvfb-run >/dev/null 2>&1; then
  ui_out=$(xvfb-run -a -s "-screen 0 1280x800x24" mono out/PawTune.exe --demo --selftest-ui 2>&1) || { echo "$ui_out"; echo "FAIL: ui selftest"; exit 1; }
  if ! echo "$ui_out" | grep -q "ui selftest: ok"; then echo "$ui_out"; echo "FAIL: ui selftest did not report ok"; exit 1; fi
  echo "ui selftest: ok"
else
  echo "ui selftest: skipped (xvfb-run not installed)"
fi

