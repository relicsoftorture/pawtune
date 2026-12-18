# PawTune - notes for Claude

- C# 5 only (Windows' built-in csc v4.0.30319; locally `mcs -langversion:5`): no `$""`, `?.`, `=>` members,
  `nameof`, `out var`, auto-property initializers. No NuGet, no external libraries.
- `src/Core` stays pure: no `DllImport`, no WinForms, no System.Management. It must build and test with Mono on Linux.
  Win32 code lives in `src/Win`; the console probe in `tools/Probe`.
- Build/test: `bash build.sh` (Mono, Linux) or `pwsh ./build.ps1` (Windows csc). CI: `.github/workflows/build.yml`.
  Both build `PawTune.exe` and run `PawTune.exe --demo --selftest-ui`. `bash tools/render-ui.sh [Page] [--unlock] [--quiet]`
  draws the pages to `out/ui/*.png` under Xvfb (Mono fonts differ from Windows).
- Safety rules (non-negotiable):
  - Every device request must pass `CommandPolicy`; commands not on the allow-list are never sent.
  - Write opcodes (< 0x80) exist only in `src/Core/IncaWrites.cs`. They are sent only through `ApplyPipeline`
    (journal intent -> write -> read-back -> undo if it did not hold) and only for settings the write gate granted
    (notice accepted, stock snapshot saved, angle-snapping self-test passed on that connection and firmware).
    `tools/Probe` never references them (build guard in `build.sh` and `build.ps1`). Every setting stays
    **Experimental** until it is read back on the user's INCA.
  - Never send page 0 command 0x00 (bootloader entry on CompX), command 0x0A (RF-ID rewrite), or anything to a
    bootloader PID (37B0:000A, 37B0:0002). Never probe unknown commands, not even reads.
  - One authorised exception to "never probe": the user asked (2026-12-18) for the six sister-firmware **reads**
    in `ExtendedProbe.Commands` (0x94, 0x98, 0x92 left/right/middle, 0x99) to be tried on their INCA. They are sent
    only from the Lab page, one at a time, each confirmed in a dialog, on a separate channel whose policy is
    `CommandPolicy.ReadOnlyWith([that setting])`, between two full reads of the mouse that are compared
    (`ExtendedProbe`, journaled). A read that changed anything locks probing until restart. This covers nothing else:
    no other unknown command, and **no write** to 0x12/0x14/0x18/0x19 until a probe shows the command exists on the
    INCA and the user approves it separately.
  - No firmware flashing before the M6 gates in `docs/plan/` are met.
  - No kernel drivers, input injection, background raw-input listeners or game-process access. Raw Input is read only
    inside a benchmark capture window the user starts (foreground, timed). Nothing is sent while a game is in front.
- Facts come from `docs/research/`; mark anything new as CONFIRMED / REPORTED / INFERRED. Don't claim a setting
  works until it is read back on the user's INCA, and don't claim an effect software can't measure.
- The user wants answer-first, concise replies, risks flagged, no flattery, and evidence before "done".
- Workflow (the user's standing instruction, 2026-12-18): when a piece of work is finished and CI is green, merge it
  to `main` (pull request, merge commit) and cut a release without being asked. The release is made by the build on
  `main`: include a new `docs/releases/vX.Y.Z.md` in the pull request and, once merged, the build creates the
  release at that commit and attaches the Windows-built programs. (This sandbox's proxy refuses tag pushes and
  ref writes, so do not try to tag from here.) Say plainly in the notes what was and was not verified. Bump the
  minor version for features, the patch for fixes.
