# First real run of PawTune on an INCA: wired, firmware 0.0.0.19 (2026-12-17)

> Provenance: the user ran the PawTune build `4a7885e` on their own INCA and sent back its `journal.jsonl`, `verified.json`, the stock snapshot, one saved Polling A/B file and screenshots. Everything below comes from those files. Nothing was captured with a protocol analyser, and only one mouse and one PC were involved. Windows user names and paths are left out on purpose.

> Labels: **CONFIRMED** = read back from a real INCA in these files. **INFERRED** = a conclusion drawn from them. Nothing here is REPORTED from a third party.

## 1. Writes that worked on the INCA (wired, 37B0:0009, firmware 0.0.0.19)

Every journal entry for these settings ends "applied": PawTune read the value, wrote the new one, read it back and it matched. Each cycle took 10 to 40 ms.

| Setting | Write (page / command) | What was done | Label |
|---|---|---|---|
| Angle snapping | 01 / 04 | `01 00` to `01 01` and back (the self-test) | CONFIRMED |
| Polling rate | 01 / 00 | `01 01` to `01 02` (500 Hz) and back; `01 02` to `01 04` (250 Hz) and back; the mouse held 1000 Hz (`01 01`) before and after | CONFIRMED |
| Motion Sync | 01 / 09 | switched off and on six times during one A/B run, each read back, restored on at the end | CONFIRMED (the write; its effect is not established, see section 4) |

- **CONFIRMED:** on the wired connection the polling codes are `01 01` = 1000 Hz, `01 02` = 500 Hz, `01 04` = 250 Hz.
- **CONFIRMED** for these three settings: the write opcode is the read opcode with bit 7 cleared. This was INFERRED from sister mice until now.
- Not confirmed: sleep timeout, debounce, lift-off, DPI stages, Ripple, Hyper mode, Competitive mode, the receiver connection, Restore stock.

## 2. What the mouse held before PawTune changed anything (the stock snapshot)

All values are as the wired connection returned them; none came from PawTune.

| Setting | Raw | Meaning |
|---|---|---|
| Firmware | PID 0x0009, version 0.0.0.19 | CONFIRMED |
| Battery | 42 %, charging | on the cable |
| Active profile | 1 | |
| Sleep timeout | `01 02 58` | 600 s |
| Debounce | `01 00` | 0 ms |
| Polling rate | `01 01` | 1000 Hz |
| DPI stages | `01 05` then X/Y pairs | 400, 2400, 1600, 3200, 6400 (X equals Y in all five) |
| Active DPI stage | `01 02` | stage 2 of 5, counted from 1: 2400 DPI |
| Lift-off | `01 87` | 0.7 mm |
| Angle snapping | off | |
| Motion Sync | on | |
| Ripple control | off | |
| Hyper mode | on | meaning undocumented |
| Competitive mode | on | meaning undocumented |
| Separate axes | off | |

## 3. The PC around it

From the saved benchmark file's environment block (Windows 11 23H2, build 22631):

- A CuteOS IMOD log is present. Its last run reports "8 of 8 registers updated successfully across 1 controllers". That tool rewrites USB controller registers, so it is an environment factor to keep in mind when reading any polling result. PawTune did not run it.
- Raw Accel is absent.
- The mouse sits behind an Intel xHCI controller (PCI 8086:7A60). Windows may not power that path off ("allowPowerOff: no, always on").

## 4. The Polling A/B in the file says nothing about Motion Sync

- It compared Motion Sync off with on, six runs. One run lost window focus and was excluded, so B had one usable run and the verdict was "not enough valid runs to compare".
- The usable A runs reported 592, 951, 990 and 999.7 reports/s. The low ones contain pauses of 3.09 s and 365 ms where the hand stopped moving; the mouse sends nothing at rest, so those are not delivery problems. The one usable B run reported 996 reports/s with a P99 interval of 1026 us.
- **INFERRED:** with pauses inside the figures, the run-to-run noise was larger than any effect, so no conclusion about Motion Sync can be drawn from this file. PawTune now leaves gaps over 100 ms out of the rate and stall figures and repeats a run once if it could not be used. The 100 ms limit is a judgement, not a measurement.
- What the run does show: Raw Input capture in a PawTune window works on this PC with this mouse and gave about 1000 reports/s while moving, as set.
