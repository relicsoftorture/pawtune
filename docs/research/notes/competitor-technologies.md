# Competitor sensor-sync, polling and latency technologies (as of Dec 2026) — relevance to LAMZU INCA

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

Labels: CONFIRMED = primary/measured source; REPORTED = single secondary source, vendor claim or search-summary of a page I could not open; INFERRED = my reasoning from cited facts.
Access note: these hosts were blocked in this session, so I could not open them directly: xbabtech.com, rtings.com, techpowerup.com, devzone.nordicsemi.com, patents.google.com. Facts from them come from search-engine extracts of those pages and are marked REPORTED unless several extracts agree. To verify the TechPowerUp and XBAB numbers word-for-word, allow those hosts and fetch the pages again.

---

## Q0. What do we know about the INCA itself from third-party testing? (baseline for every verdict below)

### Takeaway
TechPowerUp's teardown reports that the INCA runs on a **Nordic nRF52840** (Bluetooth unused) with a PAW3950. Wired polling tops out at **1000 Hz**. Their 8 kHz wireless test showed slightly *more* motion delay than 2–4 kHz, which they put down to a bigger buffer. MotionSync is available and adds delay.

### Cited Findings
- REPORTED: MCU is a Nordic nRF52840; its Bluetooth function is unused. The Maya X has the same sensor, MCU and firmware provider. — [TechPowerUp LAMZU Inca review, p.4](https://www.techpowerup.com/review/lamzu-inca/4.html); [p.8](https://www.techpowerup.com/review/lamzu-inca/8.html)
- REPORTED: Sensor is a PixArt PAW3950. A newer firmware reduced high-CPI jitter. The reviewer found no smoothing across the CPI range in wired testing. — [TechPowerUp Inca p.5](https://www.techpowerup.com/review/lamzu-inca/5.html)
- REPORTED: Against a Logitech G403 control, the INCA was ~0.5 ms ahead at 1600 and 30,000 CPI in default mode. "Competitive" mode widened the lead to just over 0.5 ms. Wireless with Competitive on and no MotionSync was ~0.9 ms ahead, but **at 8000 Hz only ~0.6 ms ahead, "likely due to a larger buffer to prevent missed polls."** — [TechPowerUp Inca p.5](https://www.techpowerup.com/review/lamzu-inca/5.html); [p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)
- REPORTED: The review says MotionSync "effectively synchronizes SPI reads with USB polls, resulting in very low SPI timing jitter" at the cost of extra motion delay. The extracts disagree on the size. One says it "added roughly 0.5 ms of delay back". Another quotes "Without MotionSync, the Inca is ahead of the G403 by roughly 0.6 ms, whereas with MotionSync, the differential is roughly 0.5 ms" (at 8 kHz, implying only ~0.1 ms cost there). — [TechPowerUp Inca p.5/p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)
- REPORTED: TechPowerUp found no periodic off-period polls (no SPI/wireless/USB desync drift), but saw "outliers and bouts of elevated noise". At ≤1000 Hz wireless no polls were missed. All wired rates (125/250/500/1000 Hz) were fully stable. — [TechPowerUp Inca p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)
- REPORTED: Wireless click latency was ~0.4 ms with debounce set to 0 ms. The reviewer recommended 2000 or 4000 Hz for the lowest motion delay, with click latency equal to 8000 Hz. — [TechPowerUp Inca p.5/p.8](https://www.techpowerup.com/review/lamzu-inca/8.html)
- REPORTED: TechPowerUp's earlier LAMZU Maya review (same platform family) said: "though it may be enabled, MotionSync has no effect at 8000 Hz." At other rates it adds motion delay, so TechPowerUp recommends leaving it off. — [TechPowerUp LAMZU Maya p.5/p.8](https://www.techpowerup.com/review/lamzu-maya/8.html)
- REPORTED: The TechPowerUp INCA review was about 16 months old at search time (≈ mid/late 2025), so it predates current firmware. — search-engine dating of [TechPowerUp Inca](https://www.techpowerup.com/review/lamzu-inca/)

### Inferences
- INFERRED: The nRF52840's native USB is full-speed (1 ms frames; see Q8). That explains the 1000 Hz wired cap, so **wired 8K is not available on this MCU**. The 8K path must be **wireless through the receiver**, which therefore needs high-speed-USB silicon of its own.
- INFERRED: TechPowerUp's own data counts as the user's "objective evidence" test. On INCA, 8 kHz bought polling granularity but not lower motion delay (8K was 0.3 ms *worse* than 2–4K at the time). Any "8K consistency" work must be re-measured, not assumed.
- INFERRED: TechPowerUp's "no smoothing in wired testing" conflicts with XBAB's claim that the stock PAW3950 applies 2 frames of smoothing above 5000 DPI and 16 frames for ~450 ms after set-down (Q6). Possible reasons: LAMZU already disables it, TechPowerUp's method missed it, or the set-down transient is outside TechPowerUp's test. This needs our own measurement.

### Gaps
- Receiver silicon is unconfirmed: which chip does the high-speed USB, and is the radio an nRF52-class part? It needs a receiver teardown or a USB descriptor dump (bcdUSB, bInterval, max packet size).
- Over-the-air packet rate and format in 8K mode (one packet per 125 µs, or aggregated) is unknown.
- I could not see TechPowerUp's exact figures for MotionSync cost at each polling rate on the INCA.

---

## Q1. PixArt "MotionSync": what it actually does, measured cost, and why it matters less at 8K

### Takeaway
MotionSync times sensor motion output against the host poll so that each report holds one poll-interval's worth of motion (low SPI timing jitter). The measured cost is roughly **0.6–0.9 of a polling interval**, a bit more than the popular "half an interval" model. At 8 kHz the cost shrinks to ~0–0.2 ms, and on some LAMZU/Scyrox firmware it does nothing at all.

### Cited Findings
- CONFIRMED (manufacturer-run, open tool): Finalmouse's XLAT database for UltralightX fw v8.0.3 gives motion latency **off vs on**: 0.5K 1258 vs 3122 µs; 1K 836 vs 1475 µs; 2K 677 vs 1006 µs; 4K 479 vs 668 µs; 8K off = 444 µs (8K-on not listed). There are 100 samples each. Older fw v2.0.8 shows the same pattern (1K 833 vs 1665 µs). — [teamfinalmouse/xlat Latency database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database)
- REPORTED: TechPowerUp describes MotionSync as synchronising SPI reads with USB polls "at the cost of up to an entire interval of added motion delay". It measured +~0.5 ms on the Finalmouse UltralightX and ~1 ms on the Pulsar X2, with 0.5–1 ms common across reviews. — [TechPowerUp UltralightX p.5](https://www.techpowerup.com/review/finalmouse-ultralightx/5.html); [TechPowerUp Pulsar X2 p.5](https://www.techpowerup.com/review/pulsar-x2/5.html)
- REPORTED: Scyrox V8 (PAW3950): MotionSync adds a bit more than 0.5 ms at 1000 Hz, 0.2 ms at 4000 Hz and **0 at 8000 Hz**. — [geargeeksgaming compilation of TechPowerUp data](https://geargeeksgaming.com/mice/motion-sync/); [TechPowerUp Scyrox V8 p.5](https://www.techpowerup.com/review/scyrox-v8/5.html)
- REPORTED (most rigorous mechanism text found): XBAB says MotionSync aims to make every SPI read return exactly one SPI-interval's worth of motion. A frame finishes at an arbitrary phase relative to the SPI read, so its data waits a variable time. XBAB also says the Motion Sync register **does not change SPI timing**, because the MCU starts SPI transactions, and that "Motion Sync is far more than synchronizing SPI." — [XBAB "Firmware (part 1)"](https://xbabtech.com/blog/firmware/); [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/) (both via search extracts)
- REPORTED: A US patent (US 11,962,898, inventor Tan Zi Hao; assignee not confirmed in results) describes the sensor using "dummy reads" around each poll and computing the motion delta for the interval between two dummy reads. The delta is output in a window around the poll, explicitly to reduce motion-reporting latency and "non-synchronization between the frame rate and the polling". — [Justia US11962898](https://patents.justia.com/patent/11962898)
- REPORTED (vendor blogs, model only): the "half a polling interval" rule (T = 1/(2·rate): 0.5 ms at 1K, 0.0625 ms at 8K) is widely repeated, but sources call it a model, not a measurement. — [Attack Shark](https://attackshark.com/blogs/knowledges/motion-sync-8k-polling-input-lag-impact); [Rapoo guide](https://shop.rapoo.com/blogs/mouse-guides/what-is-motion-sync-mouse)
- REPORTED/UNRELIABLE: a search extract of RTINGS' Finalmouse ULX Pro review gave motion-start delay 10 ms (MS on) vs 11.4 ms (off). The numbers point the wrong way and the extract was internally inconsistent, so do not use them. — [RTINGS ULX Pro Series](https://www.rtings.com/mouse/reviews/finalmouse/ulx-pro-series)

### Inferences
- INFERRED from XLAT: penalty ÷ interval = 639/1000 (0.64) at 1K, 329/500 (0.66) at 2K, 189/250 (0.76) at 4K, 1864/2000 (0.93) at 0.5K. **The measured cost is ~0.65–0.9 interval, not 0.5.** That is consistent with "align to the poll plus some processing".
- INFERRED: At 8K the theoretical cost is ≤125 µs, and some firmwares (LAMZU Maya, Scyrox V8) show ~0. For an 8K-first project, MotionSync is low-value. It is reachable on INCA through LAMZU's existing setting (already supported), so our work is to measure it, not re-implement it.
- INFERRED: MotionSync is a **sensor-side feature (PixArt register) plus MCU poll timing**. It needs no new silicon. On INCA it is "already supported", but its interaction with the 8K wireless path is firmware-defined and opaque.

### Gaps
- PixArt's register-level definition of MotionSync on the PAW3950 is not public (datasheet under NDA). I found no PixArt primary document.
- No XLAT/LDAT measurement of MotionSync on the INCA at 8K.

---

## Q2. XBAB Tech XA25 "SensorLock" (with tekkusai Kunai) and Razer "Frame Sync"

### Takeaway
SensorLock is a firmware technique that **controls the PAW3950/PAW3955 frame-capture timing so each frame lands just before a USB poll**. This differs from MotionSync, which only reshapes how data is reported. It aims to cut both jitter and latency. It runs on stock PixArt silicon, so in principle it is reproducible on other PAW3950 mice, but the frame-timing method is unpublished and the developers' numbers have not been checked independently. Razer's Frame Sync is the same idea built into Razer's own sensor.

### Cited Findings
- CONFIRMED (vendor statements): SensorLock was jointly developed by XBAB Tech and tekkusai. It "synchronizes sensor frame capture with USB polls to eliminate micro-stutters and minimize latency, inside the mouse". The XA25 and Kunai are the first mice with it. — [XBAB on X](https://x.com/xbabtech/status/2119671590539718708); [tekkusai on X](https://x.com/tekkusai/status/2119858766858293305)
- REPORTED (vendor): developed "as an alternative to FrameSync. The synchronization mechanism is different, and the frame-to-USB latency is lower by 163 µs, more than a full cycle at 8 kHz polling." — [XBAB on X](https://x.com/xbabtech/status/2107622164539306331)
- REPORTED (vendor blog via extracts): it reaches the same goal as Frame Sync, but the PAW3950/PAW3955 have no native Frame Sync. tekkusai "discovered and shared a method that controls sensor frame timing beyond setting a framerate". It works on PAW3950 (XA25) and PAW3955 (Kunai), "likely their variants as well". The wireless Kunai has **~80 µs** between frame capture and its USB poll. The wired XA25 is listed at **37 µs**, and physical measurements would read ~62.5 µs higher. — [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/)
- REPORTED: XBAB made the SensorLock and Motion Sync toggles mutually exclusive because "motion sync messes up sensorlock's operation". SensorLock ships as a firmware update through the web control panel (ctrl.xbabtech.com). — [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/); [XBAB on X](https://x.com/xbabtech/status/2125919226682843641)
- CONFIRMED (vendor spec): XA25 is 25 g, **wired**, 8000 Hz, PAW3950 "with smoothing and DPI downshift disabled, firmware overhead under 3 μs", $169, 500 units, firmware/PCB in-house. — [XBAB on X](https://x.com/xbabtech/status/2093005598334046218?lang=en); [TechPowerUp news](https://www.techpowerup.com/352068/xbab-tech-details-25-g-full-size-gaming-mouse-launching-on-september-22)
- REPORTED: "SensorLock is like NVIDIA Reflex inside your mouse" (marketing analogy). — [tekkusai on X](https://x.com/tekkusai/status/2107624282822000813)
- REPORTED: Razer Viper V4 Pro's Focus Pro 50K Gen-3 sensor "synchronizes sensor frames with polling and scanning". TechPowerUp found that at 4000 Hz the framerate "will typically be 4000, which may be doubled to 8000 at a higher motion velocity", and the sensor "rarely produces excess frames". Click latency was ~0.2 ms at 4 kHz wireless and 79 µs wired at 8 kHz. TechPowerUp listed **wireless polling instability** (non-periodic off-period polls) as a con. — [TweakTown](https://www.tweaktown.com/reviews/11398/razer-viper-v4-pro-wireless-gaming-mouse-built-for-competition/index.html); [TechPowerUp Viper V4 Pro p.5](https://www.techpowerup.com/review/razer-viper-v4-pro/5.html)
- Independent testing: I found none. Search results contained only enthusiast social posts. — [Sibs on X](https://x.com/SibsFPS/status/2125936447073177640); [Ares on X](https://x.com/A_R_E_S_Aim/status/2128396637001175161)

### Inferences
- INFERRED mechanism: (1) the MCU knows when the host poll happens: wired = USB SOF/microframe; wireless = a timing reference relayed by the receiver over the radio link. (2) The MCU uses an undisclosed PAW3950 control method to start or phase each frame so it completes a fixed short time before that poll. (3) The MCU reads the frame over SPI and pushes it immediately. That gives a frame-to-poll age that is short and constant, rather than uniformly spread over 0..frame-period.
- INFERRED reproducibility on INCA: no new silicon is needed (same sensor family, and Kunai shows it can be done wirelessly). It does need **(a) custom mouse firmware on the nRF52840, (b) custom receiver firmware that sends poll timing to the mouse, and (c) the frame-timing method, which is secret.** Classification: **requires custom firmware + reverse engineering**. It cannot be done through LAMZU's configuration protocol.
- INFERRED: SensorLock implies a fixed frame cadence locked to the poll. That costs battery and fights PAW3950 dynamic-framerate ("high performance") modes. Benefit is ≤1 frame-period of latency (~50–125 µs at 8–20 kfps) plus lower variance, which a tool like XLAT can measure.

### Gaps
- The exact PAW3950 frame-timing control (register or pin) is unpublished, and XBAB's blog could not be opened here.
- No independent XLAT/LDAT/oscilloscope verification of the 37 µs, 80 µs or "163 µs better than FrameSync" claims.
- Whether Kunai's wireless SensorLock uses Nordic hardware, and which radio protocol, is unknown.

---

## Q3. WLMouse "PureSync", Beast X / Beast X V2 / Huan, and nRF54-based 8K designs

### Takeaway
**"PureSync" is not a WLMouse technology.** It is a tiny third-party GitHub project: binary-only firmware for the Beast X V2, with no measurements. WLMouse's real advances are hardware: nRF54-series MCUs that have high-speed USB and a faster radio, plus PAW3955 HS sensors.

### Cited Findings
- CONFIRMED (repo inspection): PureSync is published by an individual GitHub user (shaiuxx), not WLMouse. It is an Electron + WebHID app with firmware as compiled `.hex` only (no firmware source). It had 4 stars, 0 forks, 4 commits, and no benchmarks or methodology. It claims "Locked / Raw (20,000 FPS) / Free" pipeline modes, cutting "factory post-landing smoothing from 450 ms to 6.25 ms", turning off low-speed DPI downshift, and running pipeline tuning "live in RAM" so it reverts on power cycle. It targets VID 0x36A7, PID 0xA856 (8K receiver) / 0xA857 (wired mouse). Firmware filenames contain "54LM20". The README warns against flashing other models. — [shaiuxx/WLMouse-Beast-X-V2-PureSync](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync); [v1.0.1 release](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync/releases/tag/v1.0.1)
- CONFIRMED (vendor): Beast X V2 uses a PAW3955 HS sensor, **Nordic 54LM20** MCU, optical encoder, Omron optical switches, and an 8K touchscreen-display receiver. — [WLMOUSE on X](https://x.com/wlmouseofficial/status/2099468216611565988); [TechPowerUp news](https://www.techpowerup.com/352697/wlmouse-reveals-beast-x2-48-g-wireless-magnesium-gaming-mouse-with-touch-screen-receiver)
- REPORTED (vendor listing): WLMouse HUAN uses an nRF54H20 with "native 8000Hz polling" both wired and wireless. — [WLMouse HUAN](https://www.wlmouse.com/products/huan)
- REPORTED (retail): other nRF54 8K mice include the Rapoo VT7/VT7 MAX (nRF54L15) and the Hitscan Hyperlight N (PAW3950 + nRF54L15, 8K dongle included). — [Rapoo VT7 listing](https://www.amazon.com/clp/B0FJRTQM7K); [Hitscan Hyperlight N](https://hitscan.com/products/hyperlight-n)

### Inferences
- INFERRED: PureSync's "450 ms" set-down smoothing figure matches XBAB's published PAW3950 finding (Q6). It probably reuses public XBAB research rather than anything WLMouse-specific. **Treat it as unverified, possibly AI-generated, marketing-style.**
- INFERRED (useful design pattern): its "volatile RAM-only tuning that reverts on power cycle" is a sound safety approach. A sensor-register tweak applied live and never written to flash cannot brick the device. That fits the user's "preserve original firmware" requirement, *if* the stock LAMZU protocol has a path to write sensor registers.
- INFERRED: WLMouse's "native 8K wired + wireless" depends on nRF54LM20/nRF54H20 high-speed USB. **INCA's nRF52840 cannot do native 8K wired.** That is a silicon limit.

### Gaps
- No independent tests of any PureSync claim, and the binaries are unaudited.
- No TechPowerUp/RTINGS measurement of the Beast X (original) 8K found.

---

## Q4. Finalmouse (UltralightX / ULX Pro / Starlight X, XLAT, 8K)

### Takeaway
Finalmouse's most useful contribution is **XLAT**, an open-source hardware latency tester plus a published database. Its mice use standard PixArt + Nordic parts (ULX: PAW3395 + nRF52840; Starlight X: custom "F1" sensor + nRF54LM20 + TMR switches). I found no evidence of a Finalmouse "frame lock" technology.

### Cited Findings
- CONFIRMED: XLAT runs on an XLAT board or an STM32F746G-DISCO. It times from the electrical left-click signal (wired out of a modified mouse) to arrival of the USB HID packet on its USB OTG host port, and reports average, SD and count. Only the left button is described, and the mouse must be modified. — [teamfinalmouse/xlat](https://github.com/teamfinalmouse/xlat)
- CONFIRMED (database, manufacturer-run): ULX fw v8.0.3 click latency is 344 µs @8K, 373 @4K, 344 @2K, 328 @1K, 319 @0.5K (1000 samples). Motion: 444 µs @8K with MotionSync off. — [XLAT Latency database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database)
- REPORTED: TechPowerUp says the UltralightX uses a PAW3395 + nRF52840, launched with 500–4000 Hz wireless and 8 kHz "promised later". MotionSync added a bit more than 0.5 ms, and there were no off-period polls. — [TechPowerUp UltralightX p.5](https://www.techpowerup.com/review/finalmouse-ultralightx/5.html)
- REPORTED (news): Finalmouse Starlight X is 38 g with **TMR switches**, an exclusive sensor and a Nordic MCU, at $179. A search summary names the sensor "F1" and the MCU nRF54LM20. — [TechPowerUp news](https://www.techpowerup.com/349335/finalmouse-reveals-38-g-starlight-x-wireless-gaming-mouse-tmr-switches-exclusive-sensor-and-nordic-mcu-for-usd-179)

### Inferences
- INFERRED: The ULX reached 8K on an **nRF52840 mouse** (XLAT fw v8.0.3 shows 8K rows), as INCA does. That is precedent that nRF52840-mouse + 8K-receiver designs work, with the high-speed USB on the receiver side.
- INFERRED: **XLAT is directly reusable** for this project's "before/after" benchmark requirement. It needs only a cheap STM32 dev kit and a solder tap on the INCA's left switch, not a debug probe. Motion latency needs a separate rig (XLAT covers only clicks).

### Gaps
- "Finalmouse Centerpiece" software features: I found no information. There is no ULX Pro-specific technical review.

---

## Q5. ATK (X1 / F1 Ultimate, ATK HUB features, NearLink)

### Takeaway
ATK HUB's "advanced" features (MotionSync, ripple control, angle snapping/straight-line, sensor mode Basic/Shard/MAX, LOD, debounce, sleep) are **mostly settings that map onto PixArt sensor registers or MCU firmware**. The community (OpenMouse) has decoded them byte-for-byte. NearLink (SparkLink) 8K is a different radio stack, with only marketing latency figures.

### Cited Findings
- CONFIRMED (hardware-validated by one contributor, 21 hand validations, read back in vendor HUB): on the ATK F1 Ultimate 2.0, the protocol exposes polling 125 Hz–8K (byte codes 0x08…0x40), sensor mode Basic/Shard/MAX (@0x00b5), MotionSync / straight-line / ripple flags (@0x00a9 offsets 2/6/8), angle snapping remapped to the straight-line flag, debounce up to 20 ms, LOD 1.0/1.5 mm (@0x000a), sleep timers, scroll anti-mistouch, and dongle LED. — [OpenMouse-Project/mouse-protocol PR #115](https://github.com/OpenMouse-Project/mouse-protocol/pull/115)
- REPORTED: other open tools (atk-software-opensource, compx-tray, atkctl) expose motion sync / angle snapping / ripple for ATK/VXE/MAD/Dragonfly ("COMPX") mice. Some are decoded but not hardware-tested. — [atk-software-opensource](https://github.com/atuuuuuuu/atk-software-opensource); [compx-tray](https://github.com/Brunovncs/compx-tray); [atkctl](https://github.com/xiehuc/atkctl); [OpenMouse PR #284](https://github.com/OpenMouse-Project/openmouse/pull/284)
- REPORTED (marketing only): ATK Blazing Sky X1 Ultimate NearLink claims dual 8 kHz wired/NearLink. A secondary overview claims NearLink offers "250 microsecond latency" and up to 12 Mbit/s. I found no independent measurement. — [VopTronics](https://www.voptronics.com/atk-blazing-sky-x1-ultimate-nearlink.html); [waimers notes](https://www.waimers.in/blogs/notes/07-connection-power)

### Inferences
- INFERRED: Ripple control (sensor-side noise/ripple suppression at high CPI) and angle snapping are PixArt sensor-register features on PAW33xx/39xx-class sensors. The vendor app just sets flags. On INCA they are **configuration-implementable only if LAMZU's firmware passes the flags through**. Otherwise they require firmware modification. The ATK "sensor mode" (Basic/Shard/MAX) likely maps to the PAW3950 power/framerate modes (low-power / high-performance / corded), the same idea as LAMZU "Competitive" and MCHOSE "Extreme Mode" (Q6).
- INFERRED: NearLink needs different radio silicon and a matching receiver, so it **cannot be reproduced on INCA**.
- INFERRED: The OpenMouse protocol work for ATK is a structural template for a LAMZU protocol map (command bytes, read-back verification).

### Gaps
- Which ATK models use nRF54 (vs. other MCUs): not confirmed in sources found.
- No measurements of ATK "MAX" mode's effect on motion delay.

---

## Q6. PAW3950 sensor-level knobs: smoothing, DPI downshift, framerate/"competitive" modes, LOD

### Takeaway
The PAW3950 has **undocumented register settings** for smoothing (2 frames above 5000 DPI; 16 frames for ~450 ms after set-down) and slow-speed **DPI downshift**. XBAB found how to turn both off, and Endgame Gear shipped toggles for them. Framerate behaviour depends on mode: "high performance" scales the framerate dynamically, while corded/"competitive" modes fix it at maximum. All of these are register writes from the MCU: firmware-reachable, no new hardware.

### Cited Findings
- REPORTED (XBAB blog via extracts): modern sensors still smooth at high DPI. "At least for PAW3950, it can be disabled". The register was found "through trial and error". With their settings, only "2 frames of smoothing for the 12 ms following set-down" remain. Stock PAW3950 applies 2 frames above 5000 DPI and 16 frames for ~450 ms after set-down, and stock settings drop a high DPI to a lower value during very slow movement (downshift). — [XBAB smoothing blog](https://xbabtech.com/blog/smoothing/); [XBAB on X](https://x.com/xbabtech/status/2093005598334046218?lang=en)
- REPORTED: Endgame Gear's OP1 / XM2 8K v2 firmware update added the "PAW3950 DPI Downshift + Smoothing toggles that we [XBAB] shared". — [XBAB on X](https://x.com/xbabtech/status/2094719380731101578)
- REPORTED: XBAB calls PAW3950 "high performance" mode "a mode with dynamic framerate scaling". — [XBAB smoothing blog](https://xbabtech.com/blog/smoothing/)
- REPORTED: on the MCHOSE A7 V2 Ultra, "Extreme Mode" engages corded mode and sets the sensor framerate to the applicable maximum. — [TechPowerUp MCHOSE A7 V2 Ultra p.5](https://www.techpowerup.com/review/mchose-a7-v2-ultra/5.html)
- REPORTED: Pulsar XS-1 is a customised PAW3950 (32,000 CPI, 750 IPS). In the TenZ review, motion delay was "slightly worse" than other mice using the same firmware solution. — [TechPowerUp Pulsar TenZ SE p.5](https://www.techpowerup.com/review/pulsar-tenz-signature-edition/5.html)
- REPORTED: Razer's "asymmetric cut-off" sets lift-off and landing distances separately (26 levels). It affects LOD behaviour, not click latency or polling. — search summary of [Razer Viper V3 Pro page](https://www.razer.com/ca-en/gaming-mice/razer-viper-v3-pro)
- REPORTED (Zaunkoenig M2K, PMW3360): SROM 5 adds 16 frames of smoothing at ≥3600 CPI (~1.5 ms), which shows that SROM/register choice directly controls smoothing latency. — [TechPowerUp M2K p.5](https://www.techpowerup.com/review/zaunkoenig-m2k/5.html)

### Inferences
- INFERRED: For INCA, "disable smoothing", "disable downshift", "fixed max framerate", "LOD steps" and possibly "asymmetric lift/landing" are **register-level PAW3950 features**. They are classed as *configuration* if LAMZU's HID protocol exposes them (LOD and "Competitive" already appear to be). If not, they need *firmware modification* (patch the nRF52840 sensor-init routine or add a vendor command that writes sensor registers). The register addresses are not public, so XBAB/Endgame Gear's discoveries would have to be rediscovered or learned from their firmware.
- INFERRED: These are the **highest value-to-risk** sensor improvements. They are measurable (smoothing shows as motion delay rising with CPI, and as a set-down transient), and they do not need radio or receiver changes.

### Gaps
- Exact PAW3950 register addresses/values for smoothing, downshift and frame timing. Not public (PixArt NDA). XBAB pages could not be opened.
- Whether the PAW3950 supports separate lift/land thresholds (needed for an "asymmetric cut-off" equivalent): unknown.

---

## Q7. Razer HyperPolling / HyperSpeed 8K, optical switches, and click paths

### Takeaway
Razer's 8K wireless uses a **dedicated HyperPolling dongle**. Optical switches remove the need for debounce. Measured click latency is ~0.2–0.5 ms at 8K wireless, not the marketed 0.125 ms. XLAT data shows 8K can make click latency *worse* when motion is buffered alongside.

### Cited Findings
- REPORTED (marketing): Razer claims "0.125 ms click latency", true 8000 Hz, and optical switches that need no debounce. — [Razer HyperPolling newsroom](https://www.razer.com/newsroom/product-news/razer-introduces-hyperpolling-technology-to-power-the-worlds-fastest-gaming-mouse); [Razer Viper 8KHz](https://www.razer.com/gaming-mice/razer-viper-8khz)
- REPORTED (measured, NVIDIA LDAT): Viper V3 HyperSpeed was 0.5 ms at 8000 Hz with the HyperPolling dongle and 1.1 ms with the standard dongle. — [TechPowerUp Viper V3 HyperSpeed p.5](https://www.techpowerup.com/review/razer-viper-v3-hyperspeed/5.html)
- CONFIRMED (XLAT): Viper Mini Signature Edition fw v1.04.00 click was 368 µs @8K (SD 71), but **481 µs "with motion" ("worse due to buffering in 8K mode")**. fw v1.03.00 with motion was 1067 µs (SD 340). @4K it was 580 µs. — [XLAT Latency database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database)
- REPORTED: Viper V4 Pro click latency was ~0.2 ms @4K and 79 µs wired @8K. Wireless polling instability was noted (Q2). — [TechPowerUp Viper V4 Pro p.5](https://www.techpowerup.com/review/razer-viper-v4-pro/5.html)

### Inferences
- INFERRED: The XLAT finding that click latency rises when motion is in flight shows that **8K click latency depends on how firmware queues and merges button and motion reports**. That is a firmware-level optimisation (send button changes immediately and preempt buffered motion) which INCA custom firmware could test. One firmware revision (v1.03 → v1.04) halved the penalty.
- INFERRED: Optical switches are hardware. INCA can only reach "0 ms debounce" with an eager/latch algorithm on its existing switches (Q9).

### Gaps
- HyperPolling radio internals (protocol, packet rate, chip) are not public in the sources found.

---

## Q8. 8K wireless architecture: radio, receiver and USB constraints (Nordic nRF52 vs nRF54) and other 8K implementations

### Takeaway
8 kHz needs **high-speed USB (125 µs microframes)** on whichever chip talks to the PC, plus a radio link that can move a report about every 125 µs. nRF52840 has only full-speed USB, so 8K needs a separate HS-USB chip in the receiver, as early open designs did with two MCUs. nRF54LM20/H20 have HS USB on-chip. Community reports say 8 kHz over Nordic ESB needs the nRF54's **4 Mbps unacknowledged** mode, with ~4 kHz as the ceiling if ACKs are required.

### Cited Findings
- REPORTED (community, DevZone): nRF Desktop can reach 8 kHz USB HID on **nRF54LM20A**. With the default setting it caps near 5.3 kHz, and reaches 8.0 kHz with a particular SOF setting. "8 kHz ESB" is only reachable at **4 Mbps, unacknowledged, plain mode**. "4kHz is the highest you can go if acknowledged messages are required." ESB support was incomplete in that reference. — [Nordic DevZone thread](https://devzone.nordicsemi.com/f/nordic-q-a/129092/can-caf-aem-handle-8-khz-usb-hid-on-nrf54lm20a/571168) (via search extract)
- REPORTED (official Nordic): nRF Desktop over BLE uses LLPM to reach a 1 ms connection interval (1000 Hz). — [Nordic nRF Desktop](https://www.nordicsemi.com/Products/Reference-designs/nRF-Desktop); [nRF Desktop board configuration](https://nrfconnectdocs.nordicsemi.com/ncs/latest/nrf/applications/nrf_desktop/board_configuration.html)
- REPORTED: an nRF52840 ESB receiver project enumerates as a full-speed HID device with bInterval = 1 (1.0 ms), i.e. 1 kHz. — [Monard2033/nRF52840-Receiver](https://github.com/Monard2033/nRF52840-Receiver)
- REPORTED: an early open-source 8 kHz wireless build used **two MCUs** because "there is no mcu supporting both a wireless radio and a high-speed usb controller" (at that time). It reported packets reaching the receiver within a <1 µs timing window. — [overclock.net "8kHz wireless"](https://www.overclock.net/threads/8khz-wireless.1791955/page-2)
- REPORTED: Scyrox V8 (PAW3950) at 8K had an advantage of up to 0.9 ms over the G403 and ~0.4 ms click latency. 8000 Hz needs ≥8000 counts/s of motion (≥1600 CPI advised), and "occasionally, a poll will be missed by multiple intervals" at 4K/8K. TechPowerUp suggested 2000 Hz for stability. — [TechPowerUp Scyrox V8 p.5/p.6](https://www.techpowerup.com/review/scyrox-v8/6.html)
- REPORTED: Pulsar X2 Crazylight click latency was 1.2 ms @1K vs 0.4 ms @8K. — [TechPowerUp X2 Crazylight p.5](https://www.techpowerup.com/review/pulsar-x2-crazylight/5.html)

### Inferences
- INFERRED: INCA = nRF52840 mouse (radio up to 2 Mbps, no 4 Mbps mode on nRF52) plus an 8K receiver with HS-USB silicon. Sending a full report every 125 µs at 2 Mbps with no ACK is only marginally possible. LAMZU may instead aggregate several samples per air packet, with the receiver re-pacing them onto 8 kHz USB. That would explain TechPowerUp's "larger buffer" finding. **This is unverified**, and it is the main unknown for "consistent wireless 8K".
- INFERRED: Wireless-consistency improvements (re-pacing, jitter buffer depth, timestamp-based scheduling) live **mostly in receiver firmware**. They need receiver RE and reflashing, which is riskier than mouse-side work because a bricked receiver ends 8K operation.
- INFERRED: A move to nRF54-class "native 8K" or 4 Mbps radio would need **different silicon**. That is a hardware modification and out of scope.

### Gaps
- Nordic primary documentation on 8 kHz ESB timing could not be fetched (DevZone blocked). The ESB figures are community statements.
- INCA receiver chip, air protocol and buffer depth are unknown.

---

## Q9. Click-latency technologies: debounce algorithms, optical, Hall/TMR/inductive, rapid trigger

### Takeaway
Electrical click latency on good 8K mice is ~0.2–0.5 ms. The firmware lever is the **debounce algorithm**: eager/latch registers on first contact and adds ~0 ms; defer adds the full debounce time. Optical, TMR and inductive switches remove bounce and enable adjustable actuation and rapid trigger, which saves *mechanical* travel time (milliseconds). Logitech's "up to 30 ms" is that mechanical/human effect, not electronics. All of these switch types are hardware.

### Cited Findings
- REPORTED: defer debounce waits for contacts to settle, adding latency equal to the debounce time. Eager reports the first contact and then ignores input for a lockout window, which can cause double-clicks as switches age. Mixed schemes exist (defer on press / eager on release, or the reverse). — [onlinemousetester](https://onlinemousetester.com/mouse-debounce-time-explained/); [clicktests.net](https://clicktests.net/guides/mechanical-vs-optical-mouse-switches); [note.com](https://note.com/legit_raven3477/n/nc2ca52e29176?hl=en)
- REPORTED (forum measurements): one EVGA mouse used ~3 ms deferred debounce on press. Logitech and Razer were said to use ~20 ms and ~30 ms *eager* debounce respectively. — [EVGA forums](https://forums.evga.com/Improving-the-EVGA-X12-Debounce-Algorithm-m3573784.aspx)
- REPORTED: Zaunkoenig M2K uses "latch debouncing, so no latency upon press or release is added". Its fw v1.3 release notes say "by delaying the polling of the sensor and switches the latency of the M2K has been reduced by a few tens of microseconds". — [TechPowerUp M2K p.5/p.6](https://www.techpowerup.com/review/zaunkoenig-m2k/6.html); [M2K firmware releases](https://github.com/zaunkoenig-firmware/m2k-firmware/releases) (GitHub page timed out; quote via search extract)
- CONFIRMED (XLAT): Logitech G Pro X Superlight 2 click: **optical mode** 488 µs vs **hybrid mode** 854 µs @2K; 727 vs 1097 µs @1K. — [XLAT Latency database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database); this **conflicts with** TechPowerUp, which found "no difference" between hybrid and optical-only (wired ~0.54 ms; wireless 1.4 ms @1K, 0.87 ms @8K) — [TechPowerUp G Pro X Superlight 2 p.5](https://www.techpowerup.com/review/logitech-g-pro-x-superlight-2/5.html)
- REPORTED: TechPowerUp later split latency into physical vs electrical. The Superlight 2 measured 7.0 ms physical + 0.9 ms electrical = 7.9 ms. — [TechPowerUp G Pro X2 Superstrike p.5](https://www.techpowerup.com/review/logitech-g-pro-x2-superstrike/5.html)
- REPORTED: Logitech G Pro X2 Superstrike ("HITS", described as inductive, not Hall) has haptic clicks, adjustable actuation and rapid-trigger reset. Logitech claims "up to 30 ms" improvement and a pro/non-pro gap shrinking from 14 to 3 ms. Independent results are mixed: Can Buy or Not saw a ~10 ms reaction-test gain vs a DeathAdder V4 Pro, and KitGuru found it 5.55 ms *behind* a Pulsar X2 Crazylight on a reflex test. — [PC Gamer](https://www.pcgamer.com/hardware/gaming-mice/logitech-g-pro-x2-superstrike-review/); [Can Buy or Not](https://www.canbuyornot.com/reviews/pc/logitech-g-pro-x2-superstrike-review-price/); [KitGuru](https://www.kitguru.net/peripherals/carlosribeiro/logitech-g-pro-x2-superstrike-review-three-months-later/); [Grokipedia (secondary)](https://grokipedia.com/page/Hall_effect_gaming_mouse)
- REPORTED (vendor): Keychron MagOptic switch has an optical mode plus a "linear magnetic" (Hall) mode with adjustable actuation and rapid trigger, used in the G6 HE UltraLight. Rapid-trigger "dynamic reset" was still in development. — [Keychron MagOptic](https://www.keychron.com/pages/new-micro-switch); [Keychron Hall-effect explainer](https://www.keychron.com/blogs/news/hall-effect-mouse-explained)
- REPORTED: Omron D2FP-FN2 optical switches are used in the Ninjutso Sora V2 and others (per the LAMZU Maya X review). The VXE MAD R uses optical switches. — [TechPowerUp Maya X p.8](https://www.techpowerup.com/review/lamzu-maya-x/8.html); [TechPowerUp forum](https://www.techpowerup.com/forums/threads/mchose-l7-pro.333182/)

### Inferences
- INFERRED: INCA already offers a 0 ms debounce setting and measured ~0.4 ms click latency (Q0), so press latency is near the floor. What remains for firmware: (a) confirm the algorithm is eager/latch on **both press and release** (release latency matters for spray/tap timing), (b) make sure button reports preempt queued motion at 8K (Q7), (c) add an optional "safe" mode with a short eager lockout to suppress double-clicks. (a) and (c) may be configuration if LAMZU exposes separate press/release debounce. Otherwise they need firmware modification.
- INFERRED: Rapid trigger and adjustable actuation **need analog-sensing switches** (Hall/TMR/inductive), i.e. a hardware modification. They are not reproducible on INCA's existing switches.

### Gaps
- INCA switch type (mechanical vs optical) and LAMZU's exact debounce algorithm were not found in the sources I could access.
- No independent electrical-latency measurement of Superstrike HITS beyond TechPowerUp's page title.

---

## Q10. Idle wake-up latency and "always on / competitive" modes

### Takeaway
Wake-from-sleep delay is real and separate from active sensor latency (RTINGS discards the first run for this reason), but **credible published measurements are scarce**. Vendor blogs quote 5–20 ms without data. "Competitive / Extreme / corded" modes keep the sensor at maximum framerate, and on INCA TechPowerUp measured a small motion-delay gain from it.

### Cited Findings
- REPORTED: RTINGS distinguishes "start of movement" delay from delay caused by the mouse entering a sleep/low-power state, and discards each test's first run to exclude low-power effects. RTINGS also removed start/end-of-movement measurements in a later test-bench update. — [RTINGS sensor latency test](https://www.rtings.com/mouse/tests/control/sensor-latency); [RTINGS Scyrox V8](https://www.rtings.com/mouse/reviews/scyrox/v8)
- REPORTED (vendor, unverified): wake delays of ~5–15 ms and an "8–20 ms" estimate. A "shallow sleep reduces wake latency from 2.1 ms to 0.15 ms at +18% consumption" figure is attributed to Nordic application notes I could not confirm. — [Attack Shark wake-up latency](https://attackshark.com/blogs/knowledges/wireless-mouse-wake-up-latency-explained); [Attack Shark MCU sleep latency](https://attackshark.com/blogs/knowledges/mcu-sleep-latency-8k-mice-sluggish-wake?shpxid=ceb3d283-e1b5-422d-9527-2082bda86eef)
- REPORTED (unsupported outlier): "300–500 ms" wake latency on entry-level mice, with no data. — [MostPC](https://mostpc.com/peripherals/wireless-gaming-mice-no-longer-compromise/)
- REPORTED: INCA "Competitive" mode slightly increased its motion-delay lead (≈0.5 ms → just over 0.5 ms vs G403). — [TechPowerUp Inca p.5](https://www.techpowerup.com/review/lamzu-inca/5.html)
- REPORTED: PixArt has a patent family on avoiding false wake-up from rest mode (US 12,333,097, title only). — [USPTO 12333097](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/12333097)

### Inferences
- INFERRED: Wake latency has three parts: sensor rest-mode exit (PixArt rest/run downshift timers, register-set), MCU sleep exit (nRF52840 System ON idle vs System OFF), and radio link re-establishment (receiver resync/channel). Sensor rest timers and the MCU sleep timeout are firmware/config. Radio-resync speed is firmware on both ends. On INCA: the sleep timeout is likely configuration (as in ATK HUB), while sensor rest-mode thresholds and a "never sleep while USB-powered or receiver-active" policy need firmware modification unless exposed.
- INFERRED: The measurement is easy to add to our benchmark: an XLAT-style click after N seconds idle, and first-motion after idle with a motorised or photodiode-gated rig.

### Gaps
- No independent, controlled wake-latency measurements for any 8K wireless mouse found.
- INCA's sleep/rest timers and what "Competitive" changes at register level are unknown.

---

## Q11. Other makers checked (Vaxee, Ninjutso, Mchose, VXE, Endgame Gear, G-Wolves, Hitscan)

### Takeaway
None of these shows a distinctive synchronisation technology beyond the patterns above: PixArt MotionSync, register-level smoothing/downshift toggles, corded/"Extreme" framerate modes, optical switches, and nRF52840 + 8K receiver or nRF54 single-chip 8K.

### Cited Findings
- REPORTED: Endgame Gear exposes PAW3950 smoothing and downshift toggles (OP1/XM2 8K v2). — [XBAB on X](https://x.com/xbabtech/status/2094719380731101578)
- REPORTED: MCHOSE "Extreme Mode" = corded mode at max framerate. — [TechPowerUp MCHOSE A7 V2 Ultra p.5](https://www.techpowerup.com/review/mchose-a7-v2-ultra/5.html)
- REPORTED: G-Wolves reviews explain that sensor smoothing averages motion across frames, reducing high-CPI jitter while adding motion delay, and that 8 kHz effective rate drops when motion counts are insufficient. — [TechPowerUp Fenrir Max 8K p.5](https://www.techpowerup.com/review/g-wolves-fenrir-max-8k/5.html); [TechPowerUp Hati-S2 8K p.6](https://www.techpowerup.com/review/g-wolves-hati-s2-8k/6.html)
- REPORTED: Ninjutso Sora V3 was teased for Feb 2026 with 8 kHz. No technical review of the Sora V2 8K, VXE MAD R or Vaxee wireless sync features was found. — [TechPowerUp news](https://www.techpowerup.com/345766/ninjutso-teases-sora-v3-gaming-mouse-coming-february-2026); [Vaxee XE V2 Wireless review](https://www.techpowerup.com/review/vaxee-xe-v2-wireless/7.html)

### Inferences
- INFERRED: The competitive frontier is (1) undocumented PAW3950/3955 register knowledge (XBAB/tekkusai, Endgame Gear) and (2) nRF54-class silicon. INCA can get (1) through firmware work. (2) is out of reach.

### Gaps
- No measured data for Vaxee, Ninjutso Sora V2 8K, VXE MAD R or Mchose 8K wireless pacing.

---

## Q12. Reproducibility verdict per technology for the LAMZU INCA (nRF52840 + PAW3950 + LAMZU 8K receiver)

### Takeaway
On INCA, the **real, measurable gains are at sensor-register and MCU-firmware level**: smoothing/downshift off, fixed framerate, latch debounce on press and release, button-preempts-motion at 8K, and optionally SensorLock-style frame phasing. Several of these may be reachable through LAMZU's existing protocol, and the rest need nRF52840 firmware patching. Radio-protocol and native-8K-wired features need new silicon. Haptic, rapid-trigger and Hall features need new switches.

### Cited Findings
(Each verdict rests on the findings cited in Q0–Q11. Verdict wording is INFERRED.)

| Technology | Where it runs | Measured benefit/cost (source) | INCA verdict |
|---|---|---|---|
| PixArt MotionSync | Sensor register + MCU poll timing | +0.64–0.93 interval at 0.5–4K; ~0–0.2 ms at 8K ([XLAT](https://github.com/teamfinalmouse/xlat/wiki/Latency-database), [Scyrox via geargeeks](https://geargeeksgaming.com/mice/motion-sync/)) | **Already supported** (LAMZU toggle). Value at 8K is ≈0; measure, don't build |
| XBAB/tekkusai SensorLock | MCU firmware controlling PAW3950 frame timing; wireless needs receiver-relayed poll timing | Vendor claims 37 µs (wired) / 80 µs (wireless) frame-to-poll; −163 µs vs FrameSync; unverified ([XBAB](https://x.com/xbabtech/status/2107622164539306331)) | **Requires custom firmware (mouse + receiver) + RE** of an unpublished sensor method. Same silicon class, so plausible, not proven |
| Razer Frame Sync | Native in Razer Focus Pro Gen-3 sensor | Framerate ≈ polling rate; wireless off-period polls noted ([TechPowerUp](https://www.techpowerup.com/review/razer-viper-v4-pro/5.html)) | **Impossible as-is** (sensor hardware). SensorLock is the PAW3950 substitute |
| WLMouse "PureSync" | Third-party binary firmware for Beast X V2 | None published ([repo](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync)) | **Unverified / marketing**. Not transplantable (nRF54LM20 target). Its RAM-only tuning idea is worth copying |
| PAW3950 smoothing & downshift disable | Sensor registers via MCU | Stock: 2 frames >5000 DPI, 16 frames ~450 ms post-set-down ([XBAB](https://xbabtech.com/blog/smoothing/)) | **Config if LAMZU exposes it, else firmware modification + RE** (register values unpublished). High value |
| Fixed max framerate / corded "Competitive" mode | Sensor mode register | INCA Competitive: small gain ([TechPowerUp](https://www.techpowerup.com/review/lamzu-inca/5.html)) | **Already supported** (verify and measure) |
| Ripple control / angle snapping | Sensor registers | Not measured; ATK exposes as flags ([OpenMouse PR](https://github.com/OpenMouse-Project/mouse-protocol/pull/115)) | Config if exposed; else firmware. Low value (angle snapping should stay off) |
| LOD / asymmetric lift-landing | Sensor registers | n/a | LOD: **already supported**. Asymmetric: **unverified** (unknown PAW3950 support) |
| 8K wireless pacing/consistency | Mouse radio scheduling + receiver buffer + HS-USB re-pacing | INCA 8K: 0.3 ms more motion delay than 2–4K; no periodic off-period polls ([TechPowerUp](https://www.techpowerup.com/review/lamzu-inca/6.html)) | **Requires receiver + mouse firmware RE**. Highest-risk area |
| Native 8K wired / 4 Mbps ESB / NearLink | nRF54 HS-USB + radio; NearLink radio | — ([DevZone](https://devzone.nordicsemi.com/f/nordic-q-a/129092/can-caf-aem-handle-8-khz-usb-hid-on-nrf54lm20a/571168)) | **Requires hardware (different silicon)**; impossible on nRF52840 |
| Latch/eager debounce, press + release | MCU firmware | INCA 0 ms setting: ~0.4 ms wireless click ([TechPowerUp](https://www.techpowerup.com/review/lamzu-inca/8.html)); M2K latch = 0 added ([TechPowerUp](https://www.techpowerup.com/review/zaunkoenig-m2k/6.html)) | Press: **already supported**. Release/algorithm choice: config if exposed, else firmware |
| Button preempts buffered motion at 8K | MCU + receiver firmware | Razer 368 → 481 µs with motion; fw fix halved penalty ([XLAT](https://github.com/teamfinalmouse/xlat/wiki/Latency-database)) | **Firmware modification**. Measure first with XLAT |
| Optical / Hall / TMR / inductive switches, rapid trigger, haptics | Switch hardware + ADC/firmware | Superstrike: claims up to 30 ms (mechanical); mixed independent results | **Hardware modification** (out of scope) |
| Sleep / wake latency, "always on" | Sensor rest timers, MCU sleep, radio resync | No credible measurements found | Sleep timer: likely **config**. Rest-mode and resync tuning: **firmware**. Must measure |
| SPI-read-just-before-poll timing (Zaunkoenig v1.3) | MCU firmware | "few tens of µs" (vendor) ([M2K releases](https://github.com/zaunkoenig-firmware/m2k-firmware/releases)) | **Firmware modification**. A simpler stepping stone toward SensorLock |

### Inferences
- INFERRED priority for INCA (value ÷ risk): (1) build XLAT-style click and motion benchmarking first; (2) map LAMZU's HID protocol for already-exposed knobs (MotionSync, Competitive, LOD, debounce, sleep) and measure each at 1K/2K/4K/8K; (3) RE the nRF52840 firmware's sensor-init to find or confirm PAW3950 smoothing/downshift registers, ideally applied as **volatile, RAM-only** writes through a vendor command; (4) button-preempts-motion and release-debounce in mouse firmware; (5) SensorLock-style frame phasing, which needs receiver timing relay and is the hardest; (6) receiver pacing changes last.
- INFERRED: Many "premium" claims (PureSync, NearLink 250 µs, Razer 0.125 ms, Logitech 30 ms) are **marketing or measure different quantities**. Only XLAT- and TechPowerUp-style electrical measurements should drive decisions.

### Gaps
- All INCA-specific verdicts depend on (a) what LAMZU's HID protocol exposes, (b) whether the nRF52840 firmware can be read out (APPROTECT state) and backed up without a debug probe, and (c) receiver silicon. None of these was in scope for this competitor research.
- Several key primary pages (xbabtech.com, rtings.com, techpowerup.com, devzone.nordicsemi.com, patents.google.com) were unreachable from this session. Numbers from them come from search-engine extracts and should be re-checked once those hosts are allowed.
