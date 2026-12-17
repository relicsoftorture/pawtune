#!/usr/bin/env bash
# Renders every page of the demo app (simulated INCA) to out/ui/<Page>.png under Xvfb, so the layout can be looked at
# on a machine without a display. Mono draws fonts differently from Windows (no Segoe UI); this checks layout, not typography.
# Usage: tools/render-ui.sh [Page ...] [--unlock]
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p out/ui
pages=()
extra=()
for a in "$@"; do
  if [ "$a" = "--unlock" ]; then extra+=("--unlock"); else pages+=("$a"); fi
done
if [ ${#pages[@]} -eq 0 ]; then pages=(Device Tune Profiles Benchmark Diagnostics Safety Lab); fi
suffix=""
if [ ${#extra[@]} -gt 0 ]; then suffix="-unlocked"; fi
for p in "${pages[@]}"; do
  xvfb-run -a -s "-screen 0 1280x800x24" bash -c '
    mono out/PawTune.exe --demo --page "$0" --size 1280x800 '"${extra[*]:-}"' &
    pid=$!
    sleep 4
    import -window root "out/ui/$0'"$suffix"'.png"
    kill $pid 2>/dev/null || true
  ' "$p"
  echo "rendered out/ui/$p$suffix.png"
done
