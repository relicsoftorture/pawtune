#!/usr/bin/env bash
# Renders every page of the demo app (simulated INCA) to out/ui/<Page>.png under Xvfb, so the layout can be looked at
# on a machine without a display. Mono draws fonts differently from Windows (no Segoe UI); this checks layout, not typography.
# Usage: tools/render-ui.sh [Page ...] [--unlock] [--autorun] [--quiet] [--tall]   (--autorun: Benchmark only, runs every test on synthetic data first)
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p out/ui
pages=()
extra=()
tall=0
autorun=0
quiet=0
for a in "$@"; do
  if [ "$a" = "--unlock" ]; then extra+=("--unlock");
  elif [ "$a" = "--autorun" ]; then extra+=("--autorun"); autorun=1;
  elif [ "$a" = "--quiet" ]; then extra+=("--quiet"); quiet=1;
  elif [ "$a" = "--tall" ]; then tall=1;
  else pages+=("$a"); fi
done
height=800
if [ $tall -eq 1 ]; then height=2600; fi
if [ ${#pages[@]} -eq 0 ]; then pages=(Device Tune Profiles Benchmark Diagnostics Safety Lab); fi
suffix=""
if [ ${#extra[@]} -gt 0 ]; then suffix="-unlocked"; fi
if [ $quiet -eq 1 ]; then suffix="-quiet"; fi
if [ $autorun -eq 1 ]; then suffix="$suffix-run"; fi
wait=4
if [ $autorun -eq 1 ]; then wait=14; fi
if [ $tall -eq 1 ]; then suffix="$suffix-tall"; fi
for p in "${pages[@]}"; do
  xvfb-run -a -s "-screen 0 1280x${height}x24" bash -c '
    mono out/PawTune.exe --demo --page "$0" --size 1280x'"$height"' '"${extra[*]:-}"' &
    pid=$!
    sleep '"$wait"'
    import -window root "out/ui/$0'"$suffix"'.png"
    kill $pid 2>/dev/null || true
  ' "$p"
  echo "rendered out/ui/$p$suffix.png"
done
