# PawTune

A performance tuning and diagnostics suite for the **LAMZU INCA** (PixArt PAW3950, LAMZU 8K receiver) on Windows 11.

PawTune works *with* LAMZU's stock firmware. It talks to the mouse over the same USB configuration channel that LAMZU's own Aurora software uses, verifies every change by reading it back, and measures results instead of assuming that higher settings are better.

## Status

| Milestone | What | State |
|---|---|---|
| M0 | Repo, CI, research | done |
| M1 | **PawTune Probe**: read-only detection, settings read-out, 8K polling baseline | built and tested against the published INCA capture; **not yet verified on a real INCA** |
| M2 | Verified configuration: change a setting, read it back, undo it if it did not hold, restore stock | built and tested against a simulated INCA; **every setting is Experimental until your own INCA verifies it** |
| M3 | Benchmarks (polling A/B, noise, CPI check, flick tail, click chatter) | built and tested on synthetic data; **not yet run on a real INCA** |
| M4 | The PawTune app (WinForms, 7 pages) | built; layout checked under Mono and by a UI self-test; **not yet run on Windows with a real INCA** |
| M5–M7 | Firmware research, gated experimental patches, receiver research | planned, gated |

The roadmap, the feature feasibility matrix and every safety gate are in [`docs/plan/2026-12-16-feasibility-and-roadmap.md`](docs/plan/2026-12-16-feasibility-and-roadmap.md). The sourced research behind it is in [`docs/research/`](docs/research/).

## Safety promises

- **The Probe never writes to the mouse or receiver.** It contains no write commands; every command it can send is a read on a fixed allow-list, and it compares a full settings snapshot before and after each run.
- **The app writes only through one checked path:** snapshot, write, read back, undo if the mouse did not keep the value. Writes stay locked until you accept a notice, a stock snapshot is saved and a self-test passes on that connection. Nothing is sent while a game is in front.
- PawTune never sends anything to a device in bootloader mode (`37B0:000A`, `37B0:0002`); firmware updates stay with LAMZU's official updater.
- No kernel drivers, no input injection, no background input listeners, nothing that touches a game process.
- Features are labelled **Verified on your INCA**, **Stored only** (written and read back, effect not measurable in software), **Experimental** or **Unsupported**.

## Run the app

Download the `PawTune-App` artifact from the latest CI run, then read [`docs/app.md`](docs/app.md) (what each page does and what the labels mean) and follow [`docs/app-testing.md`](docs/app-testing.md), the ordered test script for your own INCA. `PawTune.exe --demo` runs the whole app against a simulated mouse and sends nothing to hardware.

Not built, on purpose: firmware flashing or patching (M5-M7, gated), self-update and starting with Windows.

## Run the Probe

Download the `PawTune-Probe` artifact from the latest CI run and follow [`docs/probe.md`](docs/probe.md). It is read-only.

## Build

Windows (no SDK needed; uses the C# compiler that ships with Windows):

```powershell
pwsh ./build.ps1
```

Linux/macOS (Mono: Core tests, the probe in replay mode, the app, and the UI self-test under Xvfb when it is installed):

```bash
bash build.sh
```

## Credits

- The INCA configuration protocol facts (CompX framing, command numbers, the INCA capture) come from the documentation of the [OpenMouse](https://github.com/OpenMouse-Project/mouse-protocol) project. PawTune reimplements them from those documented wire facts; no OpenMouse code is copied.
- Research sources are listed in [`docs/research/feasibility-report.md`](docs/research/feasibility-report.md).

PawTune is not affiliated with LAMZU or PixArt.
