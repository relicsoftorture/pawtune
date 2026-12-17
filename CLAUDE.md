# PawTune - notes for Claude

- C# 5 only (Windows' built-in csc v4.0.30319; locally `mcs -langversion:5`): no `$""`, `?.`, `=>` members,
  `nameof`, `out var`, auto-property initializers. No NuGet, no external libraries.
- `src/Core` stays pure: no `DllImport`, no WinForms, no System.Management. It must build and test with Mono on Linux.
  Win32 code lives in `src/Win`; the console probe in `tools/Probe`.
- Build/test: `bash build.sh` (Mono, Linux) or `pwsh ./build.ps1` (Windows csc). CI: `.github/workflows/build.yml`.
- Safety rules (non-negotiable):
  - Every device request must pass `CommandPolicy`; commands not on the allow-list are never sent.
  - M1 is read-only: no write opcodes (< 0x80) exist in code. Writes arrive in M2 with snapshot -> write -> read-back -> restore.
  - Never send page 0 command 0x00 (bootloader entry on CompX), command 0x0A (RF-ID rewrite), or anything to a
    bootloader PID (37B0:000A, 37B0:0002). Never probe unknown commands, not even reads.
  - No firmware flashing before the M6 gates in `docs/plan/` are met.
  - No kernel drivers, input injection, background raw-input listeners or game-process access.
- Facts come from `docs/research/`; mark anything new as CONFIRMED / REPORTED / INFERRED. Don't claim a setting
  works until it is read back on the user's INCA, and don't claim an effect software can't measure.
- The user wants answer-first, concise replies, risks flagged, no flattery, and evidence before "done".
