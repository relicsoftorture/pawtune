#!/usr/bin/env bash
# Local build + tests with Mono (C# 5, same language level as Windows' built-in csc).
set -euo pipefail
cd "$(dirname "$0")"
shopt -s nullglob
mkdir -p out
core=(src/Core/*.cs)
mcs -langversion:5 -nologo -target:exe -out:out/CoreTests.exe "${core[@]}" tests/*.cs
mono out/CoreTests.exe tests/fixtures
