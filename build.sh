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
