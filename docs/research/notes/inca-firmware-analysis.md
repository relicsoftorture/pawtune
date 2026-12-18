# LAMZU's own INCA firmware package, read with FwInspect

> Provenance: written 2026-12-18 after the user asked for implementations on the INCA's firmware. LAMZU's public web-configurator (`www.lamzu.net`, the browser-based "LAMZU WEB HUB") ships its model list and firmware files as static files under `/Config/`. That list names the INCA's official firmware files by filename; they were downloaded from `https://www.lamzu.net/Config/fwfiles/INCA/...` (a public path, no login) and analysed **only** with PawTune's own `FwInspect.exe` (read-only, offline, no device or network code; build-guarded). The three-file report below is exactly what the tool prints; nothing here comes from manual disassembly. The files themselves were not committed to this repository and are not published anywhere by this project.

> Labels: **CONFIRMED** = read directly from these files or FwInspect's output. **REPORTED** = LAMZU's own release-notes text. **INFERRED** = reasoning from the numbers above.

## What was found

| File | Role | Version | Size | SHA-256 | Format |
|---|---|---|---|---|---|
| `INCA_Mouse_840_APP_v0.0.0.15_20250401.hex` | Mouse application image | 0.0.0.15 | 261,915 bytes | `5683c10cb4bfec4316ff9b3d9f1436796ee45dbb00de1934f6b29ec2c32e728f` | Intel HEX, plain |
| `LAMZU_Aurora_8K_Dongle_305_APP_v0.0.0.15_20250331.hex` | 8K receiver, one of two MCU images ("305") | 0.0.0.15 | 66,443 bytes | `91173ed26a87ca3d4d8c91af3305c72a6cad64155aca30219e4636bab2b4b49d` | Intel HEX |
| `LAMZU_Aurora_8K_Dongle_820_APP_v0.0.0.15_20250331.hex` | 8K receiver, other MCU image ("820") | 0.0.0.15 | 75,635 bytes | `51d1d20abf9551f170b107328897b347460db324d47985b6be2396082280bb89` | Intel HEX, plain |

**CONFIRMED (FwInspect, mouse image):** a Cortex-M vector table sits at the image's first address (0x00006000), with ordinary code-like entropy (6.54 bits/byte, no high-entropy blocks) around it: the image is **not encrypted or compressed**. A USB device descriptor with VID 0x37B0 / PID 0x0009 appears at offset 0x163C0 — this is the CONFIRMED wired INCA PID, inside this exact file. The string "LAMZU INCA" appears once. No version string was found in a recognizable format.

**CONFIRMED (FwInspect, receiver "820" image):** also a plain Cortex-M image, vector table at its first address (0x00007000). No USB ids or recognizable strings.

**CONFIRMED (FwInspect, receiver "305" image):** no Cortex-M vector table was found at offset 0. Entropy is ordinary, so it is not encrypted, but its layout doesn't match what FwInspect looks for. **INFERRED:** this is plausibly the image for the receiver's *second* MCU (the two-chip receiver this project's feasibility report already flagged as unidentified), which may use a different reset-vector layout, start at a non-zero offset within the file, or be a different architecture. This project does not take that further; it is reported as an open question, not resolved.

## What this answers, and what it doesn't

- **M6 gate 1 ("the image format is understood") is partly answerable for two of the three files**: they are plain, unencrypted Cortex-M (almost certainly nRF52840, matching this project's CONFIRMED MCU identification) application images, not wrapped, signed or compressed. That is a fact about the container, not about what is inside it.
- **This firmware is older than the user's installed version.** The user's wired mouse CONFIRMED reads firmware `0.0.0.19`; this is the only INCA package LAMZU's web hub currently serves, and it is `0.0.0.15`. A patch must target the *exact* image the user is running (CLAUDE.md, M6 gate 1), and that exact `0.0.0.19` image is not available from this source. Flashing this older package onto the user's mouse would itself be a downgrade, which this project does not do.
- **This project did not look for, and is not reporting on, where in the image the sensor is initialised, where debounce or Motion Sync logic lives, or any other patch target.** That is explicitly out of scope for this release (plan Part A4): finding such a target is the first step toward building a patch, and no patch is built until the M6 gates are met, including a learned bootloader protocol and the user's own firmware image.
- **The bootloader protocol (M6 gate 2) is still unknown for the INCA.** LAMZU's web hub talks to the DFU PIDs (37B0:000A mouse, 37B0:0002 receiver) over WebHID from inside the browser; the exact command sequence was not captured here (that needs a USB trace of the real updater in action, per `docs/firmware-path.md`).
- **Release notes (REPORTED, LAMZU's own text, v0.0.0.15, the version of these files):** wireless rate now starts at 500 Hz, wireless stability and anti-double-click tuning, a fix for DPI drift from static electricity, and the sensor angle-tune function. Nothing about smoothing, DPI downshift, or receiver pacing is mentioned.

## Bottom line

LAMZU's own update path exists, is reachable without special access, and ships a plain (not encrypted) image — which is the best-case answer to the first M6 gate. It does not, on its own, get this project any closer to a safe patch: the available image is the wrong version, the bootloader protocol is still uncaptured, and no backup/recovery has been verified on the user's unit. The ordered path in `docs/firmware-path.md` stands unchanged.
