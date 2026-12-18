# PawTune: LAMZU INCA feasibility assessment and implementation plan

## Context
You want a Windows app and device-communication layer that gets the lowest, most consistent latency and tracking from your LAMZU INCA. That means PAW3950 sensor, original 8K receiver, firmware 0.0.0.19, wired `37B0:0009`, receiver `37B0:0010`. The stock firmware stays as the foundation, wireless 8K stays the priority, and every claim must be measured.

This first task is a feasibility study and plan only. Nothing has been built, flashed or written to the device.

- Name: **PawTune** (your choice).
- Click benchmarks: software-only.
- You have no second mouse and no debug hardware.

**Repo state (confirmed):**
- `relicsoftorture/pawtune` is empty: no commits.
- `relicsoftorture/cutetool` (PUPPYTOOL, C# 5 WinForms built with Windows' own `csc`, CI on `windows-latest`) has reusable parts.
  - Its 3.33.0 changelog says its battery reader "could not read the Lamzu Inca, and no public protocol exists". That protocol is now public (see below).
- `relicsoftorture/cuteos` has your system tweaks, including `Executables/PUPPYOS-IMOD.bat`, which turns off xHCI interrupt moderation (IMOD). That matters for 8K benchmarks.

**Full sourced research report** (30-row matrix, every claim tagged CONFIRMED / REPORTED / INFERRED, list of 17 unreachable hosts to re-check, source index): [`docs/research/feasibility-report.md`](../research/feasibility-report.md). The six underlying notes are in [`docs/research/notes/`](../research/notes/).

**Bottom line:** PawTune wins through configuration, not firmware. Everything the stock firmware exposes can be reached safely and verified by read-back. The changes that would actually cut latency all need firmware patches, and there is no verified flashing or recovery path for those yet. With software-only measurement, any latency gain from firmware could not be proven on your setup.

---

## 1. Technical assessment

### Hardware
| Part | Finding | Evidence |
|---|---|---|
| Mouse MCU | Nordic **nRF52840**, LAMZU internal code DM147. USB is Full-Speed only. | REPORTED: three independent sources (regulatory record, TechPowerUp teardown, retail listing) |
| Sensor | PAW3950: 50–30000 CPI in steps of 50, 750 IPS, datasheet under NDA. Product ID 0x53. Lift-off register is bank 0x18 reg 0x7A. | CONFIRMED in open bring-up code. Register map partly public. |
| 8K receiver | Two chips: a Nordic radio (LAMZU said nRF52820 for its 8K dongles) plus an **unidentified High-Speed USB chip**. FCC 2A8LL-8KDONGLE internal photos would settle it. | INFERRED: the nRF528xx can't send 8000 reports/s over Full-Speed USB. |
| Switches | Main buttons Omron D2FP-FN2 **optical**, so 0 ms debounce is safe. Side buttons TTC mechanical. | REPORTED |
| Wired polling | Max 1000 Hz. **8K wired is impossible on this hardware**, because the nRF52840's USB is Full-Speed. | CONFIRMED (chip limit) |
| Bootloaders | Separate DFU USB IDs: mouse `37B0:000A`, receiver `37B0:0002` (from LAMZU's own Aurora device table). Protocol unverified. | CONFIRMED (table) / UNVERIFIED (protocol) |

### Device protocol: the key finding
- The INCA speaks the **CompX page/command protocol**.
- The open-source **OpenMouse** project (`OpenMouse-Project/mouse-protocol`, AGPL-3.0, commit `69cc6b9d`) already recognizes the INCA. Its `docs/lamzu-inca-testing.md` documents byte-level reads from a real INCA 8K on Windows 11 (firmware 0.0.0.18).

**Channel:**
- Interface `MI_02`, usage page `0xFFFF`, usage `0x0000`.
- Feature report ID 0. On Windows that is a 65-byte `HidD_SetFeature`/`HidD_GetFeature` buffer.
- Header `[status,0,target,len,page,cmd]`, then arguments. No checksum.
- Targets: receiver `0x00`, mouse `0x02`. Packets for the mouse are relayed over the radio, taking tens of ms.
- Status `A1` = OK, `A0` = pending, `A2` = unsupported, `A4` = link down. Sources disagree on `A3`.
- A read opcode is the write opcode with bit 7 set.

**Readable on a real INCA (CONFIRMED):**
- Page 0: firmware `0x81`, battery `0x83`, profile `0x85`, sleep `0x87`, debounce `0x88`.
- Page 1: polling `0x80`, DPI stages `0x81`/`0x82`, angle snap `0x84`, lift-off `0x88`, motion sync `0x89`, ripple `0x8A`, hyper `0x8B`, separate X/Y `0x8D`, competitive / "20K FPS" `0x93`.

**Writes:**
- **Not yet captured on an INCA.**
- Verified by read-back, through an 8K receiver, on a sister CompX PAW3950 8K mouse (Vancer Akitsu): every rate from 500–8000, DPI, lift-off, sleep, debounce, angle snap, motion sync, ripple, 20K FPS. Settings survived a power cycle.

**Hazards (CONFIRMED on a sister device, Glorious CompX):**
- Page 0 cmd `0x00` arg `0xB0` enters the bootloader.
- Cmd `0x0A` on the receiver rewrites the RF ID, which unpairs the mouse.
- A "read" opcode (`0x82`, group 2) actually *wrote*. **So blind probing is unsafe, even with read opcodes.**

### Firmware
- No public dump or analysis of INCA firmware exists. LAMZU ships per-model archives such as `LAMZU_INCA_00.00.00.19.rar` (~5.7 MB). The format, encryption and signing are unknown, because lamzu.com is blocked in this cloud session.
- **Closest prior art:** a CompX nRF52840 mouse (Glorious Series One Pro) has a resident HID bootloader.
  - It takes XOR-0x55 32-byte writes into a second copy, has **no signature check**, and has a recovery button chord.
  - A patched image was flashed and then restored over USB **without a probe** (`0zLloen/mouse-firmware-re`, Nov 2026).
  - LAMZU's table marks the INCA `IsCompx: 0`, so we must **not** assume the INCA works the same way.
- **Readback protection:** APPROTECT is on for that platform. No full dump is possible without a probe and mass erase. Bypassing it means voltage glitching, which is out of scope.
- **What "backup" can realistically mean:**
  - the official image file with its hash;
  - a full settings snapshot;
  - if the INCA bootloader matches, a read-back of the bootloader's second copy.

### Measured behaviour (third party; TechPowerUp's pages were blocked here, so these numbers come from search extracts and need re-checking)
- No smoothing found at 1600 or 30000 CPI. CPI reads **+1.3%** high.
- Wireless click latency is ~0.4 ms at 0 ms debounce.
- Competitive mode gives about 0.5 ms less motion delay. "20K FPS" adds jitter and power draw.
- **At 8K wireless the INCA showed ~0.3 ms *more* motion delay than at 2–4K**, which the reviewer blames on buffering.
  - This is objective evidence relevant to your "keep 8K unless proven worse" rule.
  - **PawTune cannot reproduce it with software only and no second mouse.**
  - The default stays 8K. The app shows this finding and labels it third-party.

---

## 2. Feature feasibility matrix

**Classification labels:**
- **AS** = Already supported (stock firmware exposes it over the protocol)
- **CFG** = Implementable through configuration (existing protocol or Windows APIs)
- **FW** = Requires custom firmware modification
- **RE** = Requires reverse engineering
- **HW** = Requires hardware modification
- **UNV** = Currently unverified or impossible

**Evidence labels:** C = confirmed, R = reported, I = inferred.

### Sensor
| Feature | Class | Evidence | Expected impact | Risk / notes |
|---|---|---|---|---|
| DPI stages (50 to 30000, 5 stages) | AS | C (read) | — | Steps of 50 can't fully correct the +1.3% CPI error |
| Separate X/Y DPI | AS (read) / UNV (write) | C read | Low | Probe the write |
| Lift-off 0.7 / 1 / 2 mm | AS | C read; 0.7 mm only in vendor table | Tracking feel | 0.7 mm on the INCA is unverified |
| Asymmetric lift/landing (Razer-style) | UNV → FW | I | Low | Unknown whether the PAW3950 supports it |
| Motion Sync | AS | C read | At 8K costs ~0–0.2 ms; smoother counts per report | Measure, don't build. Recommend off at 8K. |
| Ripple control | AS | C read | Adds smoothing | Off unless measured jitter needs it |
| Angle snapping | AS | C read | Harmful for aim | Keep off |
| Framerate: Competitive / "20K FPS" (`0x93`), Hyper (`0x8B`) | AS | C read; meanings R | ~0.5 ms motion delay (R) | Which opcode does what is ambiguous. PawTune measures jitter and battery; it cannot measure latency. |
| PAW3950 hidden smoothing (2 frames above 5000 DPI, 16 frames for ~450 ms after set-down) and slow-speed DPI downshift | FW + RE | R (XBAB; shipped by Endgame Gear) | ~0.8–1.1 ms at set-down | Register values under NDA. TechPowerUp saw no smoothing on the INCA, which conflicts. **Detect (CFG):** after a flick and hard stop, counts keep decaying for 6–9 reports at 8K; slow movement along a ruler shows the CPI dropping. **Workaround (CFG): stay ≤5000 DPI** (you use 2400). |
| Raw PAW3950 register access | FW + RE | I (no passthrough command found) | Enables everything above | Needs a firmware patch |
| SensorLock-style frame phasing (XBAB XA25) | FW + RE (mouse + receiver) | Vendor claim only (37/80 µs) | Tens of µs | Method unpublished. Research only. |
| Surface profiles (pad-specific LOD/DPI/ripple sets) | CFG | I | Convenience | App-side stored sets, applied with verification |
| Sensor angle tune −30..+30° (`0x94`, from the sister LunaFury firmware) | UNV | C on the sister, not on the INCA | Low | Opt-in probe |

### Latency
| Feature | Class | Evidence | Expected impact | Risk / notes |
|---|---|---|---|---|
| Polling rate: 500–8000 on receiver, 125–1000 wired | AS | C read | Core | Rate codes differ by family (1K family `0x01` vs 8K family `0x10` both mean 1000 Hz) |
| USB polling consistency (host side) | CFG (diagnose + Windows settings) | C/R | Moderate on interval spread | Receiver port (USB 2 vs 3, hub, distance from USB 3 noise, which is ~20 dB per Intel), power management, foreground-only Raw Input |
| Receiver timing and pacing | FW + RE, UNV | I | Possibly the ~0.3 ms 8K penalty | Unknown chip, separate bootloader. Highest risk; last. |
| Sensor-to-MCU sync (SPI read just before the radio slot) | FW + RE | R (Zaunkoenig-style) | Tens of µs | Patch on mouse only. Stepping stone to SensorLock. |
| Button jumps ahead of buffered motion at 8K | FW + RE | R (Razer fix: 481 → ~420 µs) | ~0.1 ms | Can't be measured software-only |
| Press debounce 0–15 ms | AS | C read | 0 ms → ~0.4 ms click (R) | Optical main switches make 0 ms safe. It may also apply to the **mechanical side buttons**, so run a rapid-tap chatter test after every change. |
| Release debounce / per-button timing (`0x92`, from the sister firmware) | UNV → FW | C on the sister only | Small (optical) | Opt-in probe; else firmware |
| Idle wake-up: sleep timer 10 s–30 min | AS | C read | Avoids wake delay | Cost: battery |
| Idle wake-up: sensor rest modes and radio resync | FW + RE | I | Unknown | No credible measurements exist |
| Wireless packet consistency: diagnostics | CFG | C (Col04 link up/down notifications on the sister) | Visibility | — |
| Wireless packet consistency: improvement | FW + RE | I | Unknown | Receiver firmware |
| 8K wired, NearLink, 4 Mbps radio | HW | C | — | Impossible on nRF52840 |

### Tracking
| Feature | Class | Evidence | Expected impact | Risk / notes |
|---|---|---|---|---|
| Stationary jitter filter (optional) | FW | I | Removes idle noise, adds no latency if gated | Applying it on the PC would need a kernel filter driver. That conflicts with your no-test-signing rule and is an anti-cheat risk, so PawTune only *simulates* it on recorded data. |
| High-frequency smoothing filter (optional) | FW | I | Adds latency (an anti-goal) | Same; opt-in, latency shown |
| Tracking diagnostics | CFG | I | Visibility | Stationary noise, counts per report, angle-snap detection, CPI check (with a ruler), lift-off check (with a card stack) |
| Surface quality (SQUAL) readout | FW | C (sensor offers it) | Diagnostics | Small patch, if patching works at all |

### App
| Feature | Class | Evidence | Notes |
|---|---|---|---|
| Automatic detection: wired / receiver / bootloader mode | CFG | C | SetupAPI by VID/PID; IDs `0009/0010/000F/000A/0002` |
| Separate wired and wireless info | CFG | C | Target `0x00` (receiver) vs `0x02` (mouse) |
| Firmware version, mouse and receiver | CFG | C | `0/0x81`: version bytes 0–3. Expect 0.0.0.19 = `…13`. |
| Battery | CFG | C | `0/0x83` |
| Configuration management, profiles | CFG | C/I | Onboard active profile readable. Writes go to the active profile only. |
| Settings backup, stock restore | CFG | C | Immutable first-connect snapshot plus vendor defaults |
| Verification after every change | CFG | C | Read-back proves the value was *stored*; benchmarks show *effect* where software can |
| Firmware backup (true dump) | UNV / RE | C (APPROTECT on the sister) | Realistic: official image + hash + settings snapshot |
| Firmware flashing from PawTune | RE (gated) | I | Use LAMZU's updater until the INCA bootloader is verified |
| Firmware recovery | UNV | I | No known INCA button chord. Official updater, then re-pair. |

---

## 3. Recommended architecture

**Approaches considered:**
1. **Native C# 5 app built with Windows' own `csc` (chosen).**
   - Same toolchain and CI as CuteTool, nothing to install, and CuteTool's UI kit can be reused.
   - Native Raw Input and event tracing (ETW) give the most precise benchmarks software can get.
2. Fork or extend OpenMouse (WebHID, TypeScript).
   - Fastest route to a config UI.
   - Browsers can't reach the mouse's main input collection or ETW, so no real benchmarks.
   - The AGPL would cover the app.
3. Rust native (as cuteshell is).
   - Good performance, but the UI kit and tests start from scratch with no reuse.

**Licensing call:** reimplement from the documented wire facts and our own captures. No OpenMouse code is copied; OpenMouse is credited, and our INCA write captures go back upstream as documentation. If you would rather license PawTune AGPL, porting their code directly becomes allowed.

```
pawtune/
  src/Core/    pure C# 5, no Win32 (testable with mono on Linux and csc on CI)
    CompxPacket       framing, status, echo check, retry policy (30 ms x3, then 300 ms, max 12 polls)
    IncaCommands      typed allow-list table: page, read op, write op, codec, target, profile scope
    SettingsModel     typed settings + family-aware polling codes; Snapshot/Diff
    ApplyPipeline     snapshot -> write -> read back -> compare -> journal; on mismatch restore
    Capability        per (PID, firmware): Verified / Stored-only / Experimental / Unsupported
    Stats             interval percentiles, 1x/2x/3x share, bootstrap CIs, A/B/A/B runner
  src/Win/
    HidTransport      SetupAPI + hid.dll; MI_02 feature (65 B, HidP_GetCaps checked); MI_01 Col04 notifications
    DeviceWatcher     WM_DEVICECHANGE; wired, receiver and DFU-mode detection
    RawInputRecorder  dedicated thread, message-only window, QPC stamp per WM_INPUT, foreground-only
    UsbEnvironment    port/controller/hub, USB 2/3, power management, Windows build, IMOD log, Raw Accel present
    EtwUsbTrace       optional (admin): USBXHCI/UCX timestamps for ground truth
  src/App/            WinForms UI on CuteTool's theme: Device, Tune, Benchmark, Diagnostics, Safety, Lab
  tools/Probe/        read-only console probe (first milestone)
  tests/              Core tests; replay transport fed with the published INCA reply bytes
  docs/research/      feasibility report + notes
```

**Safety rules, enforced in code:**
- **Allow-list only.** The transport refuses any (page, cmd, target) not in `IncaCommands`.
  - Page-0 writes are limited to sleep `0x07` and debounce `0x08`.
  - `0x00`, `0x0A` and anything aimed at the receiver (target 0) are never written.
- **No blind sweeps.** The Probe build has no write path compiled in.
- **Firmware gating.** An unknown firmware version starts read-only until you run the verification wizard.
- **Bootloader detection.** If `000A` or `0002` appears, PawTune shows recovery guidance and never writes.
- **Stock snapshot.** Saved on first connection to `%ProgramData%\PawTune\stock-<fw>.json` and never overwritten. The journal follows CuteTool's hardware-hub pattern: recorded, read back, reversible.
- **Silent while gaming.** No config traffic and no background Raw Input while a game runs or a fullscreen app is in front; this follows CuteTool's `FullscreenActive` pattern.

**Reuse from `cutetool` (copied, since you own both):**
- `Theme` / `Ui` / `PWindow` / `PCard`: `PUPPYTOOL/PUPPYTOOL.cs:21, 560, 676, 780`
- Atomic config save: `PUPPYTOOL.cs:288, 364-368`
- SetupAPI device enumeration: `PUPPYTOOL-Hardware.cs:547-580`, USB VID parsing `:1038`
- `MSPower_DeviceEnable` read: `PUPPYTOOL-Hardware.cs:605`
- ETW session code (`LatencyTrace`): `PUPPYTOOL.cs:2002`
- GitHub self-update: `PUPPYTOOL.cs:4945`
- CI pattern: `.github/workflows/build-check.yml`
- C# 5 rules: `cutetool/CLAUDE.md`

---

## 4. Prioritized roadmap
| # | Milestone | Value / impact / difficulty | Exit gate |
|---|---|---|---|
| M0 | Repo scaffold, CI (`windows-latest` csc + mono Core tests), research committed, CLAUDE.md with C# 5 rules | Enabler / — / low | CI green |
| **M1** | **Read-only Probe + 8K polling baseline** (detailed below) | High / — / low | Your INCA reads match Aurora |
| M2 | Verified configuration. First: change and restore one safe write (angle snap) over cable, then through the receiver. Then the full editor, stock restore, journal and surface profiles. | Highest / medium / low-medium | Every write read back on *your* firmware 0.0.0.19 |
| M3 | Benchmark suite (detailed below) | High / measurement / medium | A/A noise baseline published |
| M4 | Polished, cute UI: tray, status badges (Verified / Stored-only / Experimental / Unsupported), updates | Medium / — / medium | UI tests render all pages in CI |
| M5 | Firmware *static* research, no device writes: you download the official `.rar`; we work out its format, encryption, vector table and patch sites for sensor init. Watch an **official** update's USB traffic to learn the `000A` bootloader. | Gate / — / high | Go / no-go report. First tool built: `tools/FwInspect` (offline, read-only; see `docs/fwinspect.md`) |
| M6 | Experimental firmware patches, **only if M5 passes all gates** (below): smoothing/downshift off, release-debounce latch, button-preempts-motion, a SQUAL diagnostic command | High / up to ~1 ms / very high | Each patch measured, with a documented revert |
| M7 | Receiver pacing and SensorLock-style phasing, research only | Unknown / tens of µs / extreme | Likely stops here |

**M3 benchmark suite:**
- **Polling A/B:** 1K/2K/4K/8K, Motion Sync, Hyper, Competitive.
  - The headline metric is **reports per second**, which counts are reliable for.
  - Secondary: interval percentiles, the 1×/2×/≥3× share, missed slots, and stalls over 1 ms.
- **Tracking:**
  - Stationary noise.
  - CPI check with a ruler.
  - Angle-snap share.
  - Smoothing tail after a hard stop.
  - Lift-off with card shims.
  - Spin-out swipes.
- **Clicks:** shortest press→release, chatter, and button-vs-motion report ordering.
- **Proof a mode took effect:** battery drain and stationary noise.
- **Run rules:**
  - Each run records its environment.
  - An A/A baseline comes first, then conditions alternate A-B-A-B.
  - Runs are compared with bootstrap confidence intervals.
  - A run that loses focus is invalid.
  - No configuration traffic while capturing.
- **What the app shows as not measurable here:**
  - click latency;
  - motion latency, including the 8K penalty and the effect of Motion Sync, Competitive mode and 20K FPS;
  - absolute wake latency.

**What M6 can prove on your setup:** patches with a software-visible effect can be verified: downshift off (ruler test), the smoothing tail, a stationary filter, SQUAL. Latency-only patches (button jumping ahead of motion, sensor read timing, release debounce) stay labelled **unverified** unless you later add measurement hardware such as Finalmouse's XLAT (STM32 board plus two soldered wires).

**M6 entry gates (all required):**
1. The image format is understood, and patches target the **exact hash** of an official LAMZU image.
2. The bootloader protocol is learned from official traffic, never guessed.
3. A **stock re-flash of the official image with LAMZU's own updater** has succeeded on your unit, and the recovery path is documented.
4. You explicitly accept the brick risk at that point.

---

## 5. Biggest obstacles
1. **No firmware dump and an unverified bootloader.** APPROTECT, an unknown image format and no known INCA recovery chord could block every FW item. The configuration tier still delivers.
2. **PAW3950 register values are under NDA.** Finding the smoothing/downshift registers means trial and error inside patched firmware.
3. **Measurement limits.** Software-only with no reference mouse means PawTune **cannot** measure end-to-end click latency, motion latency, the 8K-vs-4K latency trade-off, or the latency effect of the competitive/hyper modes. Those features end up "Stored-only, effect unmeasured", or rely on third-party data clearly labelled as such. **This also means a firmware latency gain could not be proven on your setup.**
4. **Unknown receiver chip.** 8K pacing improvements need receiver firmware, the riskiest target.
5. **Windows 8K timing fidelity.** Raw Input has no device timestamps, and background input is throttled. ETW needs admin and a USB 3 host controller.
6. **INCA writes are uncaptured, and your firmware 0.0.0.19 is newer than the documented 0.0.0.18.**
7. **This cloud session can't reach your mouse,** or lamzu.com, techpowerup.com, fccid.io or xbabtech.com. Hardware steps run on your PC (a CI-built exe you run, or attaching your PC via Remote Control), and blocked sources need re-checking.

**Risks you didn't ask about:**
- CuteOS turns **off Microsoft's vulnerable-driver blocklist** for WinRing0 (the IMOD tool). That is a security exposure, and some anti-cheats flag WinRing0. IMOD=0 also changes 8K results, so PawTune records IMOD state with every benchmark.
- Your `cuteos/CLAUDE.md` says "don't reverse-engineer third-party tools". This project limits reverse engineering to the device protocol and firmware images for interoperability (EU Directive 2009/24 Art. 6). LAMZU's software is not decompiled; only its USB traffic is observed.
- Modified firmware may void the warranty. No anti-cheat is known to inspect mouse firmware; keeping stock USB descriptors and report formats keeps that risk minimal. Patches would ship as binary diffs you apply locally to your own official image, never as redistributed LAMZU images.
- **8K vs 2–4K:** the only objective data (TechPowerUp, on the pulled 0.0.0.16 firmware) favours 2–4K with Motion Sync off and Competitive on. That data is old and couldn't be checked directly from here, so per your rule PawTune keeps 8K as the default and shows the finding as an unverified third-party result.
- LAMZU's update flow has assumed a second mouse on older models. For receiver updates, use the INCA on its cable or keyboard navigation.

---

## 6. First concrete milestone: M1, "PawTune Probe" (read-only)
**Deliverables:**
- `pawtune` repo with M0 scaffold and CI.
- Core:
  - CompX framing and decoders for every confirmed INCA read (table above).
  - Strict reply validation: `A1`, echoed page/cmd, length.
  - Retry on `A0`/`A4`.
  - Test-first, using the published INCA reply bytes as golden vectors: firmware `00 00 00 12 00 09`, receiver firmware `… 37 b0 00 10`, polling `01 40` = 4000 Hz, DPI `01 05 01 90 01 90 07 d0 …`, sleep `01 00 3c` = 60 s, LOD `01 01` = 1 mm.
- Win:
  - Enumerate HID devices by VID 37B0 (`0009/0010/000F`, plus `000A/0002` flagged as bootloader).
  - Pick the `MI_02` path where `UsagePage=0xFFFF, Usage=0`, check `FeatureReportByteLength==65`, open shared (non-exclusive).
- `PawTune-Probe.exe`, a CI artifact. It:
  1. lists the devices it finds and their interfaces;
  2. reads mouse and receiver firmware, battery, profile and every setting, over the cable and the receiver separately;
  3. runs a 3×10 s foreground Raw Input polling capture at whatever rate is currently set (expect ~8000 reports/s at 8K), reporting interval p50/p99/p99.9 and the 1×/2×/3× share;
  4. records the environment (port/controller, USB 2/3, power management, Windows build, IMOD log present);
  5. writes `probe-report.json`, `stock-snapshot.json` and a readable summary.
- **Zero device writes.** The Probe binary contains no write opcodes, and a test asserts that.
- **Aurora differential mode**, which learns how settings work with zero writes from PawTune:
  1. PawTune takes a snapshot.
  2. You change *one* setting in LAMZU's official Aurora app (for example "Competitive", "Hyper" or 20K FPS).
  3. PawTune snapshots again and diffs the two.
  - This settles which opcode is which mode on 0.0.0.19, and shows that LAMZU's own writes stick, before PawTune ever writes anything.
- Optional extended read probe (off by default): reads of sister-firmware commands `0x92`, `0x94`, `0x98`, `0x99`, one at a time, each confirmed by you. Labelled low-risk, not zero-risk, because a CompX "read" has written before.

**After approval:**
- Attach `relicsoftorture/pawtune` with push access and work on branch `claude/m0-m1-probe`.
- Commit the research report to `docs/research/`.
- Write the detailed M0–M1 task plan with the writing-plans skill, then build test-first.

## Verification
- **Core:** unit tests (mono locally, `csc` on `windows-latest` CI) on the codec, the allow-list (writes rejected in Probe), the rate-code families, reply validation, and the retry/wrong-reply handling. Golden vectors come from the published INCA capture.
- **CI:** compile the exe, run the Core tests, and run the Probe against a replay transport (no device on the runner).
- **On your PC** (exe from CI or via Remote Control), M1 passes when:
  - it detects `37B0:0009` and/or `37B0:0010`;
  - it reads mouse and receiver firmware as 0.0.0.19;
  - it reads battery and every setting, and the values match what LAMZU's Aurora driver shows;
  - the 8K capture reports ~8000 reports/s with stats;
  - a settings snapshot after the run is byte-identical to the one before (proving nothing was written).
- No milestone is called done without that on-device evidence.
