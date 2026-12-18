# The firmware path: what has to happen, in order, before PawTune patches anything

This is the concrete, ordered version of the M5/M6 gates in `docs/plan/2026-12-16-feasibility-and-roadmap.md`. It exists because you asked for firmware-level latency work; this is what stands between "research" and "a patch on your mouse", and what each step needs from you. **No step here flashes anything.** CLAUDE.md's rule stands: no firmware patching before every M6 gate is met.

## Where things stand today (2026-12-18)

| Gate | Status | Evidence |
|---|---|---|
| 1. Image format understood, patch targets the exact hash of an official image | **Partly met, for the wrong version.** LAMZU's public web hub serves plain (unencrypted) Cortex-M images for the INCA mouse and 8K receiver, hashed and reported in `docs/research/notes/inca-firmware-analysis.md`. But the only package available there is `0.0.0.15`; your mouse runs `0.0.0.19`. A patch must target your exact installed image, which this project does not have. | `FwInspect` output on the downloaded files |
| 2. Bootloader protocol learned from **official** traffic | **Not met.** LAMZU's web hub talks to the DFU PIDs (37B0:000A mouse, 37B0:0002 receiver) over WebHID, but the exact command sequence has not been captured. | — |
| 3. A stock re-flash with LAMZU's own updater succeeds on your unit, recovery documented | **Not met.** | — |
| 4. You explicitly accept the brick risk | **Not asked yet** — asking now would be premature; gates 1-3 come first. | — |

## Step by step

1. **Get your exact firmware version's package, or accept the version gap.** LAMZU's web hub doesn't list `0.0.0.19` for the INCA. Two options: (a) use LAMZU's desktop "Aurora" app or its web hub to update to whatever is current, note the new version, and treat *that* as the target; or (b) if you have the `0.0.0.19` package from when you first set up the mouse (a download folder, an installer cache), send me its SHA-256 (`certutil -hashfile <file> SHA256` on Windows) so I can tell you if it matches anything already analysed. I do not need the file itself to compare a hash.
2. **Capture the official updater's USB traffic (gate 2).** This needs no hardware tool, only software already free for Windows: **Wireshark with USBPcap**. The procedure, in outline (I will write the exact click-by-click steps when you're ready to do this):
   - Install Wireshark (includes USBPcap as an option).
   - Start a capture on the USB root hub your receiver/mouse is plugged into, *before* opening LAMZU's updater.
   - Run the official update once, end to end (receiver first, then mouse, per LAMZU's own instructions).
   - Save the capture (`.pcapng`). This file contains only USB traffic to/from your own devices during the update; I would only ask for a text summary of the relevant packets, not the raw capture, unless you choose to share it.
   - From that capture: the exact bytes that enter DFU mode, the program/verify/exit command sequence, and the address map — the same kind of detail the Glorious CompX project published for a sister mouse, but for the INCA specifically.
3. **A stock re-flash, on your unit, with LAMZU's own tool (gate 3).** Once the protocol is understood from the capture, the first real test is not a patch — it's using *LAMZU's own updater* to write the *same version back*, and confirming it still works, so there's a known-good recovery path before anything custom is tried. No INCA bootloader recovery chord is currently known (CONFIRMED in `docs/research/feasibility-report.md`), so this step also means writing down exactly how you'd recover if an update goes wrong, before gate 4 is even asked.
4. **Your decision (gate 4).** Only after 1-3: I lay out the specific patch (what it changes, in which image, with what expected and unmeasurable effects) and the brick risk in full, and you decide in writing whether to proceed.

## What a patch could plausibly target, once the gates are met

From `docs/research/feasibility-report.md` (table, items 1, 5, 10, 11): sensor init / smoothing / downshift registers, SPI-read scheduling relative to the radio slot, and receiver pacing. All three need the exact image disassembled with no symbols, which is slow and error-prone work that only makes sense once gates 1-3 remove the brick risk from each experiment. None of the expected gains (tenths of a millisecond to about one millisecond) can be measured on your setup; they would be taken on faith in the vendor reports already cited in `docs/research/feasibility-report.md`.

## What I need from you to move this forward

- Nothing right now. The next concrete step (the USB capture) is yours to run when you're ready; tell me and I'll write the exact steps for your setup.
- If you have the original `0.0.0.19` package cached somewhere, its SHA-256 is useful; the file itself is not needed yet.
