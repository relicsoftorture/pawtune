# PawTune Probe (M1): how to run it

The Probe is a **read-only** console tool. It finds your INCA, reads every setting the stock firmware exposes, measures how evenly reports from the INCA reach Windows, and writes a report. It never changes a setting.

## 1. Get it

1. Open the repository on GitHub, then **Actions**, then **Build (Windows csc C# 5 + Mono)**.
2. Open the newest green run for `main` (until the M0–M1 pull request is merged: branch `claude/m0-m1-probe`).
3. Under **Artifacts**, download **PawTune-Probe** and unzip it.

It needs no install. .NET Framework 4.8 ships with Windows 11. The exe is unsigned, so SmartScreen may warn you: choose **More info**, then **Run anyway**.

## 2. Run it

1. **Close LAMZU Aurora.** Both programs use the same configuration channel, and running them at once can mix up their replies.
2. Plug in the 8K receiver, the cable, or both. With both plugged in, the Probe reads each one separately.
   - The capture measures whichever connection actually sends the mouse's reports. Each run is labelled with that connection and uses that connection's polling rate.
   - **To measure 8K wireless, unplug the cable first.**
3. Open Terminal in the unzipped folder and run:

   ```powershell
   .\PawTune-Probe.exe
   ```

4. The Probe lists what it found and reads all settings. If the mouse is asleep, move it and run again. A mouse that does not answer is reported as "mouse not answering", and the remaining mouse reads are skipped.
5. Three capture runs of 10 seconds follow. For each run:
   - press Enter;
   - **click the small window once**;
   - **keep moving the INCA in circles** until the window closes.

   Pauses in your movement show up as stalls. A run is invalid if the window loses focus, because Windows throttles input for background windows. Don't press the DPI button while the Probe runs: that changes the active stage, and the before/after check will report it.
6. The Probe reads every setting again and compares the two reads.

**Options:**

| Option | Effect |
|---|---|
| `--no-capture` | Reads only; no capture window |
| `--runs N` | Number of capture runs (1–20, default 3) |
| `--capture-seconds N` | Length of each run in seconds (1–600, default 10) |
| `--out <dir>` | Output folder |
| `--diff` | Aurora differential mode (section 4) |
| `--extended` | Opt-in extended reads (section 5) |

## 3. What it writes, and what to send back

It writes a folder named `PawTune-Probe-<date>-<time>` next to the exe:

| File | Contents |
|---|---|
| `summary.txt` | Readable summary: every setting, with a hint of where to find it in Aurora; the capture results; your environment |
| `probe-report.json` | Everything, machine-readable: raw reply bytes for every field, both snapshots, the capture statistics, the environment, and the request log |
| `commands-sent.txt` | Every request the Probe sent, in order, each with its outcome: reply statuses seen, polls needed, milliseconds and the reply's target byte (for example `t02 p01 c80 len 02 args 01 -> ok after 2 polls, reply t02 [A0 A1] 34 ms`) |

The first good read of each connection is also saved once as `%ProgramData%\PawTune\stock-<Wired|Receiver8K>-<firmware>.json` and is never overwritten.
- It is saved only if every setting was read cleanly.
- It is written to a temporary file first and then moved into place, so a crash never leaves half a file behind.

`probe-report.json` also lists every HID interface the INCA exposes. If a firmware update changes them, the report shows how.

**Please send back the whole `PawTune-Probe-*` folder (zip it).** Also check `summary.txt` against Aurora:
- the firmware should read 0.0.0.19 on your unit;
- the polling rate, DPI stages, lift-off and the on/off switches should match.

Aurora's labels in the hint column are approximate. Use `--diff` to map them exactly.

**Exit codes:**

| Code | Meaning |
|---|---|
| 0 | OK |
| 1 | Bad arguments |
| 2 | No INCA found (or only a bootloader-mode device, which the Probe never talks to) |
| 3 | A setting read both times has different bytes after than before |
| 4 | Internal error (please send the console output) |
| 5 | Nothing changed among the settings read both times, but some settings could not be read before and after, so "unchanged" is **not verified** for them (listed as NOT VERIFIED). Usually the mouse was asleep: move it and run again. |

The Probe sends no writes. Exit 3 means something else changed a setting during the run, for example Aurora or the DPI button; it never means the Probe changed it. The Probe reports "identical" only when every setting was read both times and matched.

## 4. Aurora differential mode (`--diff`)

This learns which raw bytes each Aurora option uses, without PawTune ever writing anything.

Aurora and the Probe must never talk to the mouse at the same time, so Aurora is closed whenever the Probe reads.

1. Close Aurora. Run `.\PawTune-Probe.exe --diff`. It reads all settings on the connection the mouse answers on.
2. When asked: open Aurora, **change ONE setting**, wait a second, **close Aurora**, then press Enter.
3. The Probe reads again and prints exactly what changed, for example:

   ```
   MotionSync: 01 00 -> 01 01 (off -> on)
   ```

   If some settings could not be read both times, it says so (exit 5) instead of claiming "no difference". The result is saved as `aurora-diff.json`. Repeat once per setting you want mapped. The most useful ones are Competitive mode, "20K FPS", Hyper mode and Motion Sync, whose opcodes are still ambiguous.

## 5. Safety

- **Reads only.** Every request goes through a fixed allow-list (`CommandPolicy`), checked twice: once on the request, and again by the USB transport on the exact 65 bytes before they are sent. Anything else is refused before it reaches USB, and write commands (command byte below `0x80`) are refused outright. `commands-sent.txt` lets you check this; CI fails if a write opcode ever appears in it.
- **No two consecutive requests share a command.** A CompX device can hand back its previous reply, and the reply only echoes page and command. The read order prevents mixing up, for example, the receiver's and the mouse's firmware replies, which use the same command. Firmware replies that don't have the expected shape are flagged.
- **Bootloader devices are never touched.** A device in bootloader mode (`37B0:000A` mouse, `37B0:0002` receiver), or any LAMZU device with an unknown product ID, is listed but never opened.
- **Only the vendor configuration collection is opened** (interface MI_02, usage page `0xFFFF`, 65-byte feature report). It is opened in shared mode.
- **Raw Input is registered only while the capture window is open and focused.** There is no background listener, and nothing touches a game.

**The complete list of requests the Probe can send.** Target `02` is the mouse and `00` the receiver; "profile" is the active onboard profile, 1–5.

| Setting | Target | Page | Command | Length | Arguments |
|---|---|---|---|---|---|
| Receiver firmware (receiver only) | 00 | 00 | 81 | 10 | — |
| Mouse firmware | 02 | 00 | 81 | 10 | — |
| Battery | 02 | 00 | 83 | 02 | — |
| Active profile | 02 | 00 | 85 | 01 | — |
| Sleep timeout | 02 | 00 | 87 | 03 | profile |
| Debounce | 02 | 00 | 88 | 02 | profile |
| Polling rate | 02 | 01 | 80 | 02 | profile |
| DPI stages | 02 | 01 | 81 | 0a | profile, 05 |
| Active DPI stage | 02 | 01 | 82 | 02 | profile |
| Angle snapping | 02 | 01 | 84 | 02 | profile |
| Lift-off distance | 02 | 01 | 88 | 02 | profile |
| Motion sync | 02 | 01 | 89 | 02 | profile |
| Ripple control | 02 | 01 | 8a | 02 | profile |
| Hyper mode | 02 | 01 | 8b | 02 | profile |
| Separate X/Y | 02 | 01 | 8d | 02 | profile |
| Competitive mode | 02 | 01 | 93 | 02 | profile |

**Extended reads (`--extended`).** These are reads documented only on LAMZU's sister firmware (LunaFury), never tested on an INCA:

| Read | Target | Page | Command | Length | Arguments |
|---|---|---|---|---|---|
| Sensor angle | 02 | 01 | 94 | 02 | profile |
| Lightning | 02 | 00 | 98 | 04 | profile |
| Per-button debounce (left, right, middle) | 02 | 00 | 92 | 13 | profile, 00, 01 / 02 / 03 |
| Wheel guard | 02 | 00 | 99 | 04 | profile |

- They are off by default, and the Probe asks before each one. Only those you answer `y` to are allowed; each is sent once before and once after the capture.
- **Risk: low, not zero.** On a sister CompX device (Glorious), one "read" command was found to write. The INCA's handling of these commands is unknown.
- The PawTune app does the same from its **Lab** page, one confirmed read at a time, with a before/after comparison of every setting (`docs/app-testing.md` step 7).
- Leave them off unless you want to help map them.

## 6. What the numbers mean, and don't

- **reports/s, interval percentiles, 1x / 2x / 3x+ share, missed slots, stalls.** These describe how evenly reports from the INCA *arrived at Windows*.
  - Timestamps are taken when the capture window processes each report. Raw Input carries no device timestamps.
  - If Windows is busy, several reports can arrive back to back. They count as 1x, which is why near-zero intervals are normal.
  - A *stall* is an interval longer than both 1 ms and two report slots. At 1000 Hz that is anything over 2 ms; at 8000 Hz anything over 1 ms.
- **Not measured:** click latency, motion latency, and the latency effect of 8K versus 2K–4K, Motion Sync, Competitive or Hyper modes. Software alone cannot measure them on your setup, and PawTune does not claim them.
- **Environment.** The environment section records:
  - your Windows build;
  - whether CuteOS's IMOD launcher and tool logs exist (with the tool's last result);
  - whether Raw Accel's driver is present;
  - the USB device chain of the INCA;
  - whether Windows may power the USB device off.

  These change 8K results, so they are recorded with every run.
