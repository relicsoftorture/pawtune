# Firmware-level replicas of SensorLock, smart click and intent click: what each needs, and why none is built

> Provenance: written 2026-12-18 after the user asked to "try adding firmware level replicas of sensor-lock, intent-click, smart-click". It adds no new measurements. It collects what the other notes establish, what searches for a definition found, and the blockers. Nothing was flashed, downloaded from LAMZU or sent to the mouse for this note.

> Labels: **CONFIRMED** = read in a primary source or read back from the user's INCA. **REPORTED** = a vendor or secondary source says so. **INFERRED** = my reasoning. A sentence without a label is a statement about this repository.

## Summary

None of the three is built. For each, the reason is a missing input, not effort:

| Replica | Missing input | Could this setup measure a gain? |
|---|---|---|
| SensorLock | The frame-timing method (unpublished), the official mouse and receiver images, the bootloader protocol | No: the claimed difference is tens of microseconds |
| Smart click | A definition (none found); the closest documented idea is a debounce algorithm | No: the stock debounce is already 0 ms and click latency is a sub-millisecond hardware path |
| Intent click | Nothing missing but permission: any version delays or drops clicks, which the rules exclude | No |

Common blockers, all from `docs/plan/` (M6 gates): the image format is not understood, the bootloader protocol has not been learned from LAMZU's own traffic, a stock re-flash with LAMZU's updater has not succeeded on this unit, and the user has not accepted the brick risk. All four are unmet, so nothing is flashed.

## SensorLock

- **REPORTED (vendor):** developed by XBAB Tech and tekkusai; it times the PAW3950 frame capture so each frame completes just before a USB poll. The vendors quote about 37 µs frame-to-poll on the wired XA25 and about 80 µs on the wireless Kunai, and say it is mutually exclusive with Motion Sync. No independent measurement exists. See `competitor-technologies.md` Q2.
- **REPORTED:** the method "controls sensor frame timing beyond setting a framerate" and is not published. **CONFIRMED** that no public description was found; the PixArt register interface is NDA-only.
- **INFERRED:** the achievable gain is bounded by one sensor frame period, roughly 50 to 125 µs, plus less variance (`competitor-technologies.md` Q2).
- **What a replica needs:** (a) custom mouse firmware on the INCA's MCU, (b) custom receiver firmware that tells the mouse when the host polls, (c) the frame-timing method. (c) cannot be obtained from public information, and (a) and (b) need the official images and a bootloader PawTune has never spoken to. Nothing from another maker's firmware can be transplanted (the user's rule).
- **What the INCA already has that is nearby (CONFIRMED on the user's unit, wired, firmware 0.0.0.19):** Motion Sync is on. It is the one stock setting reported to add motion delay, and the reports depend on the polling rate: the INCA review has "roughly 0.5 ms" in one extract and about 0.1 ms at 8 kHz in another (they disagree), and the Maya review says it "has no effect at 8000 Hz" (REPORTED, TechPowerUp; see `competitor-technologies.md` Q1 and the Motion Sync section). So for the 8K wireless setup it is probably worth little, and it matters more at 1000 Hz or on the cable. Turning it off is a normal, reversible, already-built setting; PawTune's Polling A/B can compare delivery evenness with it on and off, but it cannot measure the delay.

## Smart click

- **No public definition found.** Several searches turned up no LAMZU, ATK, XBAB or PixArt feature called "smart click". Treat the name as unknown.
- **INFERRED:** the nearest documented mechanism is an *eager* debounce: report the press at once and ignore the bounce afterwards, so debounce costs no press latency. The INCA's debounce is already `01 00` = 0 ms (CONFIRMED, `inca-first-run-wired-fw19.md`). TechPowerUp measured about 0.4 ms wireless click latency at 0 ms debounce on the INCA, with no polling-rate effect (REPORTED, `competitor-technologies.md`).
- **INFERRED:** on a mouse already at 0 ms debounce there is no debounce latency left to remove, so an eager algorithm could add protection against double clicks at best, not speed. Whether the stock firmware is eager or just waits zero time is unknown.
- **Related, still unbuilt:** the XLAT data shows 8K click latency can rise while motion is in flight, because firmware queues and merges button and motion reports (REPORTED, `competitor-technologies.md`). A firmware change that sends button changes ahead of buffered motion is a real idea, and it is firmware-only.

## Intent click

- **No public definition found.** The only related text is a vendor blog about "selection cancellation": cancel a click if the mouse moves while the button is held (REPORTED, vendor, no measurements).
- **INFERRED:** any behaviour that decides whether a click is "intended" has to wait to see what happens next. That adds delay, which the user's rules forbid ("Do not introduce latency in pursuit of theoretical performance improvements"), and it alters which input reaches the PC, which the rules also exclude ("no game-specific input manipulation").
- **User's description (2026-12-18, unverified):** a Finalmouse tuning that stops the mouse clicking by accident. A further search found nothing on Finalmouse's own feature. The only match was the generic vendor text above (REPORTED, Attack Shark).
- **INFERRED:** it is a firmware feature (the mouse decides), so "impossible with firmware only" is not the real blocker; the rules are. Deciding that a press was accidental means either holding the click back until the mouse shows what it will do (latency) or dropping it (altering input). Both are excluded. **Decision: not built, no design work.** It reopens only if the user wants an opt-in, measurable variant and accepts those costs.

## What this setup can and cannot show

- Software on the PC cannot see the switch close or the sensor frame, so it cannot measure click latency or sub-millisecond motion delay. `windows-measurement.md` covers what it can: delivery evenness, pauses, stationary noise, double clicks.
- A real number needs a hardware tester (Finalmouse's open XLAT board, or LDAT). The user has none, and PawTune does not ask them to buy one. Any patch would therefore stay labelled unverified for latency.

## What would change this

1. The two Lab probe results (`docs/app-testing.md` step 7): if the INCA answers the angle, lightning, debounce or wheel-guard reads, those become candidate settings, to be written only after a separate decision.
2. The `FwInspect` report on LAMZU's official 0.0.0.19 package (`tools/FwInspect`, run by the user locally): whether the image is plain, compressed or encrypted, and whether a patch could target its exact hash.
3. Gate 3: a successful stock re-flash of the user's own unit with LAMZU's updater.
4. The user's definition of intent click.
