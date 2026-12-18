# PawTune app: what it does

`PawTune.exe` changes the settings the stock LAMZU firmware already stores, checks each change by reading it back, and measures what software can measure. It does not replace the firmware or install a driver.

**State: first run done on a wired INCA (firmware 0.0.0.19) for three settings.** Angle snapping, polling rate and Motion Sync were changed, read back and restored ([first run](research/notes/inca-first-run-wired-fw19.md)). Sleep timeout, debounce, lift-off, DPI, Ripple, Hyper mode, Competitive mode, the receiver connection, Restore stock and most benchmarks have not been run on a real INCA. Every setting is labelled **Experimental** until your own INCA verifies it. The Latency page and the Speed consistency test are new in v0.2.0 and are software only (no new device writes); the dark title bar and native-control theming have not been seen on a real Windows machine yet. Test it with [`app-testing.md`](app-testing.md).

## Get it and run it

1. Download the **PawTune-App** artifact from the latest CI run (Actions, then **Build (Windows csc C# 5 + Mono)**) and unzip it.
2. Close LAMZU Aurora. Both programs use the same configuration channel.
3. Run `PawTune.exe`. It needs no install; .NET Framework 4.8 ships with Windows 11. The exe is unsigned, so SmartScreen may warn: **More info**, then **Run anyway**.
4. `PawTune.exe --demo` runs everything against a simulated INCA and sends nothing to hardware. Demo numbers say nothing about a real mouse.

## Pages

The nav is Latency, Device, Tune, Benchmark, Profiles, then a dimmer "More" group for the three you open less often: Diagnostics, Safety, Lab.

| Page | What it does |
|---|---|
| **Latency** | Reads the stock settings LAMZU's and reviewers' own reported numbers say cost latency, and shows one row per setting: what it's on now, a Good/Worth testing/Info badge, why, **Test it** (opens the matching Benchmark comparison, A/B values preset) and, where a concrete change can't hurt anything else, **Apply**. Reads nothing and sends nothing on its own. |
| **Device** | Finds the INCA. Wireless (8K receiver) and Wired (USB cable) are shown separately: mouse and receiver firmware, battery, polling rate, active profile, DPI stages, stock snapshot. Connect and Read again are per connection. PawTune connects to the wireless receiver first. |
| **Tune** | Unlocks writes (three steps, below; the card collapses to one line once unlocked), then changes polling rate, click debounce, sleep timeout, DPI stage values, lift-off distance, angle snapping, Motion Sync, Ripple control, Hyper mode and Competitive mode. Each row has **Apply** and **Verify**. Active profile, active DPI stage and separate X/Y are shown, not changed. |
| **Benchmark** | Polling A/B plus stationary noise, CPI check, speed consistency, flick tail, click and chatter. Every result says what it measures (reports reaching Windows), compares with the previous run of the same kind, and is saved. A card lists what is not measurable here. |
| **Profiles** | Saves the current settings as a named profile, applies or deletes profiles, exports and imports a backup (profiles only), and holds **Restore stock**, which shows exactly what will change before it writes. |
| **Diagnostics** | Facts about this PC (Windows build, CuteOS IMOD and Raw Accel traces, the USB path to the receiver and whether Windows may power it off), each hint labelled REPORTED or INFERRED; running programs that can get in the way; a 5 second polling health check; guidance for steady 8K. |
| **Safety** | The rules in plain words, which write-gate steps are met, the journal of every write, recovery guidance, the close-to-tray setting, and **Open data folder**. |
| **Lab** | One card per feature seen elsewhere (SensorLock, Finalmouse, PureSync, ATK HUB, receiver pacing, PAW3950 smoothing, filters), each with a status and an evidence label. The cards change nothing. One card sends read-only requests for six commands that exist on LAMZU's sister mice (sensor angle tune, lightning trigger, per-button debounce, wheel guard), one at a time and only after you confirm each; it compares every setting before and after and locks itself if a read changed something. |

### Speed consistency (Benchmark)

A downshift detector that needs no ruler: it opens two short capture windows, one after another, and asks for several slow swipes in the first and the same motion done quickly in the second. It splits each capture into swipes with the same 50 ms gap rule as the flick-tail test, takes the median counts per swipe on each side, and flags "fewer counts when slow" (downshift-like) or "fewer counts when fast" only once the difference clears both a 3% floor and twice each side's own run-to-run spread; under 5 swipes, speeds less than 3x apart, or a focus loss reads as Inconclusive rather than a verdict. This is what the Latency page's DPI-stages row and the Lab page's PAW3950-smoothing and PureSync cards point to.

### Dark UI

The app uses a dark, deep-plum-ink palette (not black) with the LAMZU lilac accent kept; every real text/background pair is checked against WCAG's 4.5:1 floor by a selftest. The title bar and native scroll bars/combo boxes/spin buttons also switch to Windows' dark theme on Windows 10 1809 and later; on an older Windows, or under Mono, they silently stay in their normal light style (this one part is unverified on a real Windows machine — see the v0.2.0 release notes). A long hint shows only its first sentence, with the full text and evidence labels in a tooltip.

## Unlocking changes

The write commands come from documentation of similar LAMZU mice and are not captured on an INCA, so writes unlock in three steps:

1. **Accept the notice** (Tune, "I understand"). Once: it is remembered in `settings.json` for every connection.
2. **A stock snapshot is saved** automatically the first time you connect (per connection and firmware version). It is what the mouse held when PawTune first read it, **not factory settings**. It counts only if the file loads and belongs to that connection; a damaged file keeps writes locked and the Device page says so. PawTune never overwrites it: move or delete a damaged one and connect again.
3. **Run the angle-snapping self-test** (per connection and firmware version). It changes the safest toggle, reads it back, puts the original back, reads that back and checks nothing else moved. Only then do the other settings unlock.

Each **Apply** then runs: read the current value, write a journal entry, write, read back. If the mouse did not keep the value, the old value is written back and verified. If that also fails, PawTune says so loudly and you use **Restore stock**.

**Restore stock** needs the accepted notice and a loadable stock snapshot, but not the self-test, because it is the way back. It restores each setting on its own: one that will not go back is reported and does not undo the others.

## Labels

| Badge | Meaning |
|---|---|
| **Verified** | Changed, read back and restored on your mouse, and a PawTune test can show its effect (polling rate: Polling A/B; DPI: CPI check; click debounce: click test). |
| **Stored only** | Changed, read back and restored on your mouse. No PawTune test measures the effect (angle snapping, lift-off, sleep timeout, Motion Sync, Ripple, Hyper, Competitive). |
| **Experimental** | Not yet verified on your mouse. Run **Verify** on its row. |
| **Unsupported** | PawTune can read it but knows no command to change it. |

Facts carry an evidence label: **CONFIRMED** (seen on an INCA or in the INCA capture), **REPORTED** (documented for a sister LAMZU mouse or by a third party), **INFERRED** (a conclusion from other facts). Sources are in [`research/`](research/).

## Where the files are

| File | Location |
|---|---|
| Stock snapshots `stock-<connection>-<firmware>.json` | `%ProgramData%\PawTune` (never overwritten) |
| `journal.jsonl`, `verified.json`, `settings.json`, `profiles\`, `benchmarks\` | `%LOCALAPPDATA%\PawTune` |

The Safety page's **Open data folder** opens them.

## What it will not do

- It sends nothing while Windows reports a game or full-screen app in front (a banner says so), and never touches a game process. Windows does not always report games running in a borderless window, so PawTune also reads the mouse by itself (after a plug or unplug) only while its own window is in front; everything else happens when you press a button.
- It never sends anything to a device in update (bootloader) mode, and never flashes firmware.
- It listens to mouse input only inside a benchmark capture window you start, and never injects input. No background listeners, no timers talking to the mouse.
- It does not start with Windows, does not update itself and makes no network connections.

## Limits to know

- **Latency is not measurable in software.** The benchmarks measure how evenly reports reach Windows, noise, counts per distance, flick tails and click chatter. They never claim click, motion or wake-up latency.
- Whether a higher polling rate helps depends on your PC and the receiver; the A/B test shows evenness, not feel. The wireless 8K finding in third-party testing is REPORTED, not something PawTune has confirmed.
- The meanings of Hyper mode and Competitive mode are not documented; change one at a time.
- The Tune page edits DPI stage values only, in steps of 50 with X equal to Y. Applying a profile or Restore stock can change the number of stages if the profile or the stock snapshot has a different count.
- Closing the window while a test is running makes it finish (an A/B test puts your setting back) and then closes; a second close asks before it forces it.
- **Polling A/B leaves out pauses.** A gap of more than 100 ms between reports counts as you stopping the mouse, not as a stall, and is left out of the rate, stall, max-interval and missed-slot figures; the raw figures stay in the saved file. The 100 ms limit is INFERRED, and a real USB hiccup that long would be left out too. A run that loses focus, comes back invalid or has the mouse moving for under half of its window is repeated once (at most one repeat per pair; the table marks it "2nd try" and lists every attempt). Keep moving the mouse in circles for the whole run.
- Device access, Raw Input capture in the benchmark window and the angle-snapping, polling-rate and Motion Sync writes have run on a real INCA over the cable. The tray, file dialogs and everything on the receiver connection are compiled by CI and exercised by a self-test there, but have not been run against a real INCA.
