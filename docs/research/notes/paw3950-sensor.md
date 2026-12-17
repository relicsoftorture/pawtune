# PixArt PAW3950 sensor: register-level capabilities, MCU-configurable knobs, and measured behaviour (as of Dec 2026)

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

> Access caveats: TechPowerUp, lamzu.com, pixart.com, epsglobal.com, LCSC/szlcsc and payda.krakow.pl (the PAW3395 datasheet mirror) were blocked by the session network (proxy 403 / DNS failure). Their figures come from search-engine snippets of those pages, not full-page reads. GitHub raw files were readable, and the register-level evidence comes from open-source driver code read directly.
>
> Tags: **CONFIRMED** = official/distributor spec sheet or directly read source code. **REPORTED** = third-party review, vendor blog or search snippet. **INFERRED** = my reasoning from the evidence.

## 1. Official specs, variants, and PAW3950 vs PAW3395

### Takeaway
The PAW3950 (part PAW3950DM-T5QU) is consistently specified at 30,000 CPI max in 50-CPI steps, 750 IPS (High Performance mode) and 50 G. The PAW3395 is 26,000 CPI / 650 IPS. PixArt has published no frame rate, and every FPS figure in circulation comes from retailers. "8K" is a property of the MCU/RF/USB, not the sensor. Variant names (3950HS, 3950MAX, "3950 Ultra") are largely vendor/OEM labels with no public PixArt documentation. The PAW3955 is a real successor with documented differences: 1-CPI steps, 60 G, and native HP 1K/2K/4K modes.

### Cited Findings
- REPORTED (distributor listing, via search snippet): PAW3950DM-T5QU has 750 IPS tracking in High Performance mode, 50 G acceleration, up to 30,000 CPI — [EPS Global PAW3950DM-T5QU](https://www.epsglobal.com/products/semiconductors/sensing-and-haptics/optical-navigation/paw3950dm-t5qu-optical-gaming-navigation-chip)
- CONFIRMED (code): an LPC11U35 bring-up driver rejects CPI >30000 or <50. It encodes CPI as `(cpi-50)/50` into X registers 0x48/0x49 and Y registers 0x4A/0x4B, then writes 0x47=0x01 to apply. That gives 50-CPI granularity and independent X/Y registers — [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c)
- REPORTED: PAW3950 30,000 DPI vs PAW3395 26,000; 750 vs 650 IPS — [GamesRadar](https://www.gamesradar.com/hardware/gaming-mice/pixart-paw-3395-vs-paw-3950); TechPowerUp's Maya X review also cites 30,000 CPI — [TechPowerUp LAMZU Maya X](https://www.techpowerup.com/review/lamzu-maya-x/5.html)
- REPORTED (conflict on acceleration): Keychron and EloShapes give PAW3950 = 50 G and PAW3955 = 60 G — [Keychron PAW3950 vs PAW3955](https://www.keychron.com/blogs/news/paw3950-vs-paw3955-what-s-actually-new), [EloShapes 3950 vs 3955](https://www.eloshapes.com/mouse/sensors/compare?p=pixart-paw3950-vs.-pixart-paw3955). Some aggregated retailer content says 70 G for the 3950/3955 class, and ATK's blog says the 3955 "shares the 750 IPS and 70G limits" — [ATK store blog](https://www.atk.store/blogs/news/paw3955-master-vs-paw3950-ultra). The 50 G figure has distributor backing. 70 G looks like marketing.
- REPORTED: PAW3955 moves to 1-DPI increments (3950 = 50-DPI steps), up to 40,000 DPI, and adds native sensor-level HP 1K/2K/4K operating modes — [Keychron](https://www.keychron.com/blogs/news/paw3950-vs-paw3955-what-s-actually-new)
- REPORTED: "PAW3950HS" is listed at 30,000 DPI / 50 G, i.e. headline specs identical to the 3950 — [EloShapes PAW3950 HS](https://www.eloshapes.com/mouse/sensors/compare?p=pixart-paw3950-hs), [WLMouse blog](https://www.wlmouse.com/blogs/news/paw3950hs-vs-paw3955hs-why-huan-m-is-built-for-next-gen-8k-gaming)
- REPORTED (conflicting, vendor): "PAW3950MAX" is quoted at 42,000 DPI / 750 IPS on one AttackShark page and 26,000 DPI / 650 IPS on another, with a "static scan rate up to 20,000 FPS" in a vendor "Hunting Shark" mode. The same table gives ~16,000 FPS for the PAW3395 — [AttackShark guide](https://attackshark.com/blogs/knowledges/paw3395-vs-paw3950max-pro-tracking-guide), [AttackShark collection FAQ](https://attackshark.com/collections/pixart-pmw3950max), [AttackShark JP comparison](https://attackshark.com/ja/blogs/%E7%9F%A5%E8%AD%98/paw3395-vs-paw3950-sensor-specs-comparison); Newegg lists a PAW3950MAX mouse at 42,000 DPI / 50 g / 8000 Hz — [Newegg listing](https://www.newegg.com/p/0TP-031F-00303)
- REPORTED: "PAW3950 Ultra" appears only as ATK marketing naming (blog URL/title); I found no PixArt source — [ATK store blog](https://www.atk.store/blogs/news/paw3955-master-vs-paw3950-ultra)
- REPORTED: PAW3395 datasheet modes: High-Performance Gaming, Low Power Gaming, Corded Gaming, Office — [EPS Global PAW3395DM-T6QU](https://www.epsglobal.com/products/semiconductors/sensing-and-haptics/optical-navigation-(1)/paw3395dm-t6qu); PAW3395 has a 4-wire SPI interface — [Flux.ai PAW3395 part page](https://www.flux.ai/adrian95/paw3395dm-t6qu~yza.md)
- CONFIRMED (code, from an NDA-library wrapper header): the PAW3950 vendor library exposes op modes High Performance, Low Power, Office, **Corded <7k DPI** and **Corded ≥7k DPI** — [badjeff zmk-paw3950-driver lib header](https://github.com/badjeff/zmk-paw3950-driver/blob/main/lib/paw3950/include/paw3950.h). A second wrapper exposes `enum paw3950_mode { HIGH_PERFORMANCE=0x00, LOW_POWER=0x01, OFFICE=0x02 }` — [efogdev zmk-paw3950-driver header](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/lib/paw3950/include/paw3950.h)
- CONFIRMED (code): PAW3950 Product_ID (reg 0x00) = **0x53**; PAW3395 Product_ID = 0x51 (Inverse_Product_ID 0x5F = 0xAE) — [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c), [ttwards PAW3395 header](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.h)
- REPORTED: "PAW3950 pinout is *kind of* compatible to PAW3395"; one open breakout board targets both PAW3395DM-T6QU and PAW3950DM-T5QU — [badjeff zmk-paw3950-driver README](https://github.com/badjeff/zmk-paw3950-driver), [badjeff paw3395-pcb](https://github.com/badjeff/paw3395-pcb)
- REPORTED: an unverified secondary blog cites 1.7 mA PAW3395 run current "from the datasheet" — [AttackShark power blog](https://attackshark.com/blogs/knowledges/paw3395-power-draw-8k-polling-battery-impact)

### Inferences
- INFERRED: The sensor has no polling rate. "Wireless 8K" on a PAW3950 mouse means the MCU reads the sensor over SPI up to 8,000 times/s and the RF link plus receiver deliver 8,000 reports/s. Sensor frame rate (likely 10–20k+ fps, adaptive) is a separate quantity.
- INFERRED: "Corded <7k / ≥7k DPI" modes imply PixArt tunes internal processing differently above ~7,000 CPI. This is the obvious place where CPI-dependent filtering or ripple behaviour would live. A custom configuration that uses wired-oriented ("corded") modes while wireless would trade battery for something, and that something has to be measured.
- INFERRED: Since the 3950 and 3395 share the register-addressing scheme (bank select 0x7F, motion 0x02, deltas 0x03–0x06, burst 0x16, reset 0x3A=0x5A, CPI 0x47–0x4B), PAW3395 register knowledge is a strong but not authoritative proxy for the 3950. Bank-specific tuning registers clearly differ (see Q2).

### Gaps
- No official PixArt PAW3950 datasheet or product page could be read (pixart.com blocked; the datasheet is NDA-only anyway). No official frame-rate figure, SPI max clock, supply voltage or current consumption for the 3950 was found.
- What "HS", "MAX" and "Ultra" actually change in silicon or firmware is unverified. They may be binning, different init tables, or pure marketing.
- Which PAW3950 variant/marking is in the LAMZU INCA is not established by these sources. It needs a teardown photo or a Product_ID/Revision_ID read.

## 2. Datasheet availability and register map (PAW3950 vs PAW3395/PMW33xx carry-over)

### Takeaway
The PAW3950 datasheet is NDA-only. Open-source ZMK drivers ship it as a closed static library and state explicitly that register values are withheld under PixArt's NDA. Still, a PAW3950 power-up init table, Product_ID, CPI registers and the Lift_Config location (bank 0x18 / reg 0x7A with 0.7/1.0/2.0 mm values) are public in GitHub code. A near-complete PAW3395 register map (ripple, angle snap, rest/downshift timers, raw-data output, axis control, lift config) is also public and very likely carries over at the page-0 level.

### Cited Findings
- CONFIRMED (code/README): "Any register address and control value regarding to PAW3950 datasheet is not available in this module under PixArt's NDA". The module wraps "a non-disclosed PAW3950 driver library" — [badjeff zmk-paw3950-driver](https://github.com/badjeff/zmk-paw3950-driver). The same NDA statement appears for the PAW3395 module — [badjeff zmk-paw3395-driver](https://github.com/badjeff/zmk-paw3395-driver). The efogdev fork notes "The static library is built for nRF52 family + Zephyr 3.5" — [efogdev zmk-paw3950-driver](https://github.com/efogdev/zmk-paw3950-driver)
- CONFIRMED (code): PAW3950 power-up sequence from an open LPC11U35 driver:
  - wait ≥50 ms, toggle NCS, write 0x3A=0x5A (Power_Up_Reset), wait 5 ms, read 0x00 three times and expect 0x53;
  - write init block 0 (bank 0x07 regs 0x40–0x53), wait 1 ms;
  - write a long init block 1 across banks 0x0E, 0x01, 0x05, 0x06, 0x08, 0x09, 0x0A, 0x0C, 0x0D, 0x10, 0x14, 0x15, 0x16, 0x18, 0x19, 0x00, 0x07, then poll reg 0x6C until it reads 0x80 (≤45 × ~1 ms);
  - write block 2 (0x22=0x00, 0x55=0x00, 0x40=0x00, 0x68=0x01);
  - read 0x02–0x06 to clear motion, then set CPI.
  
  SPI is mode 3 (CPOL=1, CPHA=1), address MSB=1 for write. This driver used plain register reads of 0x02 (bit 7 = motion), then 0x03–0x06. Its motion-burst function is a commented-out stub — [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c)
- CONFIRMED (code): PAW3950 **Lift_Config is bank 0x18, reg 0x7A**: `0x00` = 0.7 mm (the default after chip init), `0x85` = 1.0 mm, `0x8F` = 2.0 mm — [efogdev paw3950.h](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/lib/paw3950/include/paw3950.h). Cross-check: the independent 123x4 init table writes `{0x7F,0x18} … {0x7A,0x00}`, consistent with 0.7 mm as the post-init default — [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c)
- CONFIRMED (code): the PAW3950 vendor library exposes `set_cpi`, `set_axis` (swap/invert), `set_performance(bool)`, `set_mode`, `set_lift_config`, `set_ripple_control(bool)`, `shutdown`, `clear_motion_pin_state`, and `motion_burst_read`. Its burst layout is DX at bytes 2–3 and DY at 4–5 (little-endian). The driver reads a 7th byte because "SQUAL [is] at index 6" — [efogdev header](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/lib/paw3950/include/paw3950.h), [efogdev src/paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c). Driver comments mention setting "downshift time (run, rest1, rest2)" and "enable rest mode" during init, and a manual-calibration behavior is defined but its library call is commented out — [efogdev src/paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c)
- CONFIRMED (code, PAW3395 register map with datasheet defaults) — [ttwards/mambo paw3395.h](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.h):
  - 0x00 Product_ID (0x51), 0x01 Revision_ID, 0x02 Motion, 0x03–0x06 Delta_X/Y L/H
  - 0x07 SQUAL, 0x08 RawData_Sum, 0x09 Maximum_RawData, 0x0A Minimum_RawData, 0x0B/0x0C Shutter_Lower/Upper
  - 0x15 Observation, 0x16 Motion_Burst, 0x3A Power_Up_Reset, 0x3B Shutdown
  - 0x40 Performance, 0x47 Set_Resolution, 0x48–0x4B Resolution X/Y
  - 0x56 Angle_Snap (default 0x0D), 0x58 RawData_Output, 0x59 RawData_Status, 0x5A Ripple_Control, 0x5B Axis_Control (default 0x60), 0x5C Motion_Ctrl (default 0x02), 0x5F Inverse_Product_ID
  - 0x77 Run_Downshift (0x14), 0x78 Rest1_Period (0x01), 0x79 Rest1_Downshift (0x90), 0x7A Rest2_Period (0x19), 0x7B Rest2_Downshift (0x5E), 0x7C Rest3_Period (0x3F), 0x7D Run_Downshift_Mult (0x07), 0x7E Rest_Downshift_Mult (0x55)
  - bank 0x05: 0x77/0x78 Angle_Tune1/2; bank 0x0C reg 0x4E Lift_Config (default 0x08)
- CONFIRMED (code): PAW3395 ripple control is enabled by setting **bit 7 of reg 0x5A**. Lift-off is set by writing bank 0x0C, reg 0x4E (0x01 for "high" / 0x00). Corded-gaming mode is a multi-register sequence ending in **0x40 = 0x83**. The power-up init writes 0x40 = 0x41 → 0x80 → … → 0x00/0x40 — [ttwards/mambo paw3395.c](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.c). Note the inconsistency: the header gives Lift_Config default 0x08 but the function writes 0x00/0x01. The exact bit meaning is unverified.
- CONFIRMED (code, PAW3395 timing constants from datasheet): tSRAD 2 µs, tSRW/tSRR 2 µs, tSWW 5 µs, tSWR 5 µs, tNCS-SCLK ~120 ns, tBEXIT 500 ns. Motion Burst: lower NCS → send 0x16 (MOSI static thereafter) → wait tSRAD → read up to **12 bytes** → raise NCS. "Motion burst data can be read from the Burst_Motion_Read register even in run or rest mode". Motion register bits 0–1 are OP_MODE (run/rest state) — [kirltrz PAW3395_Arduino_ESP32](https://github.com/kirltrz/PAW3395_Arduino_ESP32/blob/HEAD/PAW3395.cpp)
- CONFIRMED (code): SPI clocks used in practice: 4 MHz (badjeff 3950 example), 8 MHz (efogdev 3950 example), 10 MHz (a PAW3395 Arduino driver, `SPISettings(10000000, MSBFIRST, SPI_MODE3)`), 1 MHz (123x4 3950 bring-up) — [badjeff README](https://github.com/badjeff/zmk-paw3950-driver), [efogdev README](https://github.com/efogdev/zmk-paw3950-driver), [AsakiRain health_monitor_mouse_arduino PAW3395.cpp](https://github.com/AsakiRain/health_monitor_mouse_arduino/blob/HEAD/lib/PAW3395/PAW3395.cpp), [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c)
- REPORTED: a PAW3395 datasheet copy's table of contents includes "7.3 Gaming and Office Mode Setting" (search snippet; mirror not reachable) — [payda.krakow.pl datasheet mirror](https://payda.krakow.pl/mpattachment/file/download/id/1236)
- REPORTED: older PixArt parts (PMW3360 family) document manual lift-cut-off calibration with 2 mm/3 mm options and a calibration procedure. QMK's PMW33xx driver exposes runtime lift-off and a rotational-transform angle, CPI 50–16000 in steps of 50 — [LCSC PMW3360 datasheet](https://wmsc.lcsc.com/wmsc/upload/file/pdf/v2/lcsc/2404021016_PixArt-PMW3360DM-T2QU_C20612443.pdf), [QMK PMW33xx commit mirror](https://demo.gitea.com/lunny/qmk_firmware-mirror/commit/3c58f989295e17d03b66db9a154e02cde7336ece)
- REPORTED (lead only): a public repo named `Stallion77RepoOfficial/repel_paw3950_driver_re` (a "PAW3950 driver reverse-engineering" project) exists. Its README returned 404, so the contents were not reviewed — found via GitHub repo search.

### Inferences
- INFERRED: The PAW3950 keeps the PixArt page-0 layout (0x00–0x16 identity/motion/burst, 0x3A/0x3B reset/shutdown, 0x40 performance, 0x47–0x4B resolution) because the 3950 bring-up code uses those same addresses. Page-0 registers 0x56 (Angle_Snap), 0x5A (Ripple_Control), 0x5B (Axis), 0x77–0x7E (rest/downshift) are *probably* at the same addresses on the 3950. But the 3950 moved Lift_Config from bank 0x0C/0x4E (3395) to bank 0x18/0x7A. Any 3395-derived address must be verified on a 3950 before writing.
- INFERRED: LAMZU's stock firmware necessarily contains PixArt's NDA init table and mode/LOD/ripple sequences. Extracting them from a firmware dump, then diffing against the public 123x4 table and the efogdev/badjeff library behaviour, is the realistic way to recover the INCA's actual sensor configuration without the datasheet.
- INFERRED: The efogdev/badjeff static libraries (nRF52/Cortex-M4 objects) could be disassembled to recover the register writes for ripple, modes, performance and the corded <7k/≥7k sequences. The licensing/NDA implications are unclear.

### Gaps
- No PAW3950 register addresses were found for ripple control, angle snap, the motion-sync register, the performance register's bit semantics, rest-mode timers or raw-data output. Only the library function names exist publicly.
- The bit-level meaning of the PAW3395 0x40 Performance register (0x00 vs 0x40 vs 0x83) and the Lift_Config encoding is not documented in any source I could read.
- The official maximum SPI clock for 3395/3950 is not confirmed. The 10 MHz figure is from a hobby driver, not the datasheet.

## 3. What vendor toggles map to (ripple, motion sync, LOD, HP/"competitive" mode, glass mode, angle snap): in-sensor vs MCU-side

### Takeaway
Ripple control, angle snapping, LOD/lift cut-off, and HP/LP/Office/Corded operating modes are **in-sensor** register settings that the MCU writes over SPI. "Motion Sync" is *also* a sensor-side register (a buffering/re-timing feature per XBAB), but its benefit depends on the MCU timing SPI reads to USB/RF frames. Polling rate, debounce, SPI-read scheduling and RF buffering are **MCU-side**. "Glass mode" has no PAW3950 register evidence. It is probably a vendor tuning profile (shutter/exposure/LOD) rather than a single PixArt bit.

### Cited Findings
- CONFIRMED (code): ripple control on the 3950 is a vendor-library call `set_ripple_control(bool)` exposed to devicetree as `ripple-control`. LOD uses `liftoff-dist = PAW3950_LIFT_CONFIG_{07,10,20}MM`, and power-mode is selected per sensor with runtime toggling behaviour — [efogdev zmk-paw3950-driver README/header](https://github.com/efogdev/zmk-paw3950-driver). On the 3395, ripple = reg 0x5A bit 7 — [ttwards paw3395.c](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.c)
- REPORTED: LAMZU's own FAQ describes ripple control as the sensor internally compensating displacement at high CPI (search snippet) — [LAMZU FAQ: Ripple Control, Angle Snapping and Motion Sync](https://lamzu.com/blogs/faq/ripple-control-angle-snapping-motion-sync); Corsair describes ripple control as filtering to reduce jitter/"ripple" at very high DPI — [Corsair explainer](https://www.corsair.com/eu/bp/explorer/gamer/mice/understanding-advanced-mouse-sensor-features-motion-sync-lod-angle-snapping-and-ripple-control/)
- REPORTED: XBAB's firmware article states that the **Motion Sync register does not change SPI timing**, because the MCU controls when SPI reads happen. It also notes the original Logitech G502/G303 synced SPI reads to USB frames long before "Motion Sync" was a marketing term — [XBAB Tech: Firmware (part 1)](https://xbabtech.com/blog/firmware/)
- REPORTED: XBAB says Motion Sync, per a PixArt patent, **buffers motion data to remove aliasing** caused by the non-integer ratio between sensor frame rate and polling rate. This removes micro-stutter at the cost of about one polling interval of latency. XBAB made SensorLock and Motion Sync mutually exclusive because Motion Sync interferes with SensorLock — [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/) (summarised via search; vendor, partisan)
- REPORTED: PixArt patent US11385069B2 ("Optical navigation device and optical navigation method") addresses frame rate ≠ USB polling frequency causing unequal per-report motion. It adjusts the motion report so it goes out at a fixed report rate — [Google Patents US11385069](https://patents.google.com/patent/US11385069). Related PixArt patents: US9342158 (sub-frame accumulation to keep reporting error consistent across frame rates) — [Google Patents US9342158](https://patents.google.com/patent/US9342158); US11962898 (frame timing vs MCU polling mismatch = "motion reporting latency") — [USPTO 11962898](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/11962898)
- REPORTED: TechPowerUp (Pulsar X2, PAW3395) found that enabling MotionSync synchronised SPI reads with USB polls, giving very low SPI timing jitter, with a ~1 ms motion-delay penalty — [TechPowerUp Pulsar X2](https://www.techpowerup.com/review/pulsar-x2/5.html) (search snippet)
- REPORTED (theoretical, not measured): common guides put the Motion Sync penalty at ~half a polling interval (0.5 ms at 1 kHz, ~0.0625 ms at 8 kHz) — [GearTP](https://geartp.com/motion-sync-mouse-explained/). This contradicts XBAB's "about one polling interval".
- CONFIRMED (code): the 3950 library has distinct HP / LP / Office / Corded <7k / Corded ≥7k modes plus a separate `set_performance(bool)` — [badjeff lib header](https://github.com/badjeff/zmk-paw3950-driver/blob/main/lib/paw3950/include/paw3950.h)
- REPORTED: TechPowerUp's INCA test refers to a "competitive mode" in LAMZU software that lowers wireless motion delay (search snippet) — [TechPowerUp LAMZU Inca p6](https://www.techpowerup.com/review/lamzu-inca/6.html)

### Inferences
- INFERRED mapping table (needs verification on the INCA):

  | Vendor toggle | Most likely implementation | Where |
  |---|---|---|
  | DPI/CPI (50-step) | Res X/Y regs 0x48–0x4B + 0x47 latch | Sensor (MCU writes) |
  | LOD 0.7 / 1 / 2 mm | Lift_Config bank 0x18 reg 0x7A = 0x00/0x85/0x8F | Sensor |
  | Ripple control | Ripple register bit (3395: 0x5A[7]) | Sensor (in-sensor filtering → adds smoothing/latency at high CPI) |
  | Angle snapping | Angle_Snap register (3395: 0x56) | Sensor |
  | Motion Sync | Sensor buffering register + MCU reading SPI aligned to SOF/RF slot | Both |
  | "High performance" / "Competitive" mode | Sensor op mode (HP or Corded) and/or `set_performance(true)` (likely disables rest/downshift), plus MCU not sleeping between polls | Both |
  | Sleep/idle timers | Run/Rest downshift registers (3395: 0x77–0x7E) + MCU/RF sleep | Both |
  | Polling rate, debounce, click handling, RF buffering | MCU firmware | MCU / receiver |
  | "Glass mode" | Vendor shutter/exposure/LOD profile; no 3950 bit found | Probably sensor tuning sequence |

- INFERRED: On the INCA, the toggles LAMZU already exposes (DPI, LOD, ripple, angle snap, motion sync, polling, debounce, competitive mode) are config-level. They are reachable through the existing vendor HID protocol without firmware modification. Undocumented options are firmware-patch territory: corded-mode-while-wireless, custom rest timers, SQUAL readout, intermediate LOD encodings, and SensorLock-style frame/poll phase-locking.

### Gaps
- No direct evidence of what LAMZU's "competitive mode" writes to the sensor (HP vs Corded mode, rest-mode disable, or MCU-only).
- Whether the PAW3950 accepts an external frame-sync trigger, which is what SensorLock implies ("synchronizes sensor frame capture with USB polls"), or whether SensorLock only exploits SPI-read timing plus buffering. The patent claims and XBAB's method were not read in full.
- No PAW3950 "glass mode" register evidence found.

## 4. Measured behaviour of PAW3950 mice (latency, smoothing, jitter, 8K stability, motion-sync penalty)

### Takeaway
TechPowerUp measured the INCA itself and found:
- no smoothing anywhere from 1600 to 30,000 CPI;
- +1.3 % CPI deviation;
- motion-delay differential of 0 at 1600 CPI and ~0.5 ms at 30,000 CPI;
- wireless click latency 0.4 ms at minimum debounce, independent of polling rate.

At 8000 Hz wireless the motion-delay advantage shrank (0.9 → 0.6 ms vs a G403 reference), which the reviewer attributes to a larger buffer, so **2–4 kHz had the lowest motion delay**. High-CPI jitter was reduced by later firmware. No independent measurement of PAW3950 Motion Sync or SensorLock latency was found. All motion-sync numbers are theoretical or vendor-measured.

### Cited Findings
- REPORTED (TechPowerUp INCA review, sensor page, search snippet): xCount/xSum plots at 1600 and 30,000 CPI showed no kinks, "strongly suggesting there is no smoothing across the entire CPI range". Any CPI can be used without a latency penalty. CPI deviation was +1.3 % (tested using adjusted steps 400/800/1600/3150). Without MotionSync, the motion delay differential was 0 at 1600 CPI and roughly 0.5 ms at 30,000 CPI, "in line with what to expect from a sensor lacking any smoothing". Jitter at higher CPI steps "was reduced in later firmware" and is now in line with competitors using the same sensor — [TechPowerUp LAMZU Inca p5](https://www.techpowerup.com/review/lamzu-inca/5.html)
- REPORTED (TechPowerUp INCA, 8000 Hz page, search snippet): wireless, competitive mode on, MotionSync off: 0.9 ms motion-delay advantage over the Logitech G403 reference. At 8000 Hz the advantage dropped to 0.6 ms, "likely due to a larger buffer to prevent missed polls". Polling was largely stable: at ≤1000 Hz occasional elevated noise but no missed polls, at 2000/4000 Hz occasional elevated variance. The reviewer recommends 2000/4000 Hz for lowest motion delay. Wireless click latency is unaffected by polling rate at **0.4 ms** at the lowest debounce. 500 Hz wireless was added later — [TechPowerUp LAMZU Inca p6](https://www.techpowerup.com/review/lamzu-inca/6.html), [p8](https://www.techpowerup.com/review/lamzu-inca/8.html)
- REPORTED: GamingTalk observed that "at 4000Hz or higher, things can get a bit unstable" on the INCA — [GamingTalk Lamzu Inca review](https://gamingtalk.com/lamzu-inca-review)
- REPORTED: RTINGS rates INCA click and sensor latency as very low and consistent (raw performance 9.4/10, click 9.8, sensor 9.5). Exact ms values are paywalled. RTINGS measures click latency with a USB protocol analyzer to isolate device latency — [RTINGS LAMZU Inca](https://www.rtings.com/mouse/reviews/lamzu/inca), [RTINGS test changelog 1.5.1](https://www.rtings.com/mouse/tests/changelogs/1-5-1), [RTINGS OP1 8k vs Inca compare](https://www.rtings.com/mouse/tools/compare/endgame-gear-op1-8k-lamzu-inca/50314/96641) (ms columns ambiguous in snippet: ~1.5 ms receiver / ~1.8 ms wired, unconfirmed)
- REPORTED (context for PixArt smoothing): TechPowerUp describes smoothing as averaging motion data over several frames at higher CPI, detected as kinks in xCount/xSum plots. It reported the PMW3389 with 32 frames of smoothing at ≥1900 CPI, and another sensor with ~1.5 ms rising to ~3 ms motion-delay differential once smoothing kicks in — [TechPowerUp review search results (e.g., SPC Gear LIX Plus)](https://techpowerup.com/review/spc-gear-lix-plus-wireless/5.html)
- REPORTED (vendor-measured, unverified): XBAB claims SensorLock on its XA25 (PAW3950/3955 class) at **37 µs** over wired 8k vs **205 µs** for Razer "Frame Sync" on the Viper V4 Pro, and says it is still optimising — [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/), [XBAB on X](https://x.com/xbabtech/status/2119671590539718708)
- REPORTED: TechPowerUp measured ~1 ms MotionSync penalty on a PAW3395 mouse (Pulsar X2), presumably at 1 kHz — [TechPowerUp Pulsar X2](https://www.techpowerup.com/review/pulsar-x2/5.html)
- REPORTED: TechPowerUp's Maya X (PAW3950) review is another 3950 data point (page not readable here) — [TechPowerUp LAMZU Maya X](https://www.techpowerup.com/review/lamzu-maya-x/5.html)

### Inferences
- INFERRED: Methodology. TechPowerUp's "motion delay differential" compares the test mouse against a reference (Logitech G403) moved simultaneously, read from paired xCount plots. It measures *relative* end-to-end motion delay, not absolute sensor latency. RTINGS uses USB analyzers for click latency and its own rig for sensor latency. For the PawTune project, a reproducible home benchmark is achievable with paired reference-mouse logging (raw input timestamps) without a high-speed camera, plus USB-analyzer-free polling interval histograms.
- INFERRED: The ~0.5 ms differential at 30,000 CPI with no smoothing kinks suggests the 3950's high-CPI behaviour is dominated by internal processing (possibly ripple/filter or the corded ≥7k path), not classic multi-frame smoothing. This should be re-measured on current INCA firmware with ripple on/off.
- INFERRED: The 8K wireless result (smaller advantage than 2–4K) implies the INCA's RF stack adds buffering at 8 kHz. That is an MCU/RF-side latency source, not a sensor one, and it is the single most relevant measured target for "wireless 8K consistency" work. The user's priority on 8K wireless must be weighed against this objective evidence that 2–4 kHz had lower motion delay on the tested firmware.
- INFERRED: Because jitter improved via firmware update, LAMZU's firmware does change sensor-side tuning (or MCU filtering). Firmware version matters for any baseline. The user's 0.0.0.19 should be benchmarked as-is first.

### Gaps
- Exact TechPowerUp numbers per polling rate, the firmware version tested, and graphs were not readable (techpowerup.com blocked).
- RTINGS ms values are paywalled.
- No independent high-speed-camera or LDAT measurement of PAW3950 sensor latency, Motion Sync penalty at 8 kHz, or SensorLock was found.
- No published measurement of the PAW3950 ripple-control latency cost or of jitter vs CPI with ripple on/off.
- No published PAW3950 LOD measurements (0.7/1/2 mm actual heights).

## 5. Sensor-to-MCU synchronisation (MOTION pin vs polling, burst timing, accuracy limits)

### Takeaway
The PAW3950 signals new motion via an active-low MOTION pin, and data is pulled by an SPI Motion Burst (DX/DY at bytes 2–5, SQUAL at byte 6, up to 12 bytes on the 3395). The sensor free-runs at its own adaptive frame rate. The MCU decides when to read, either on the MOTION interrupt or on a fixed schedule aligned to USB SOF or the RF slot. Accuracy is limited by three things:
- the phase/beat between the sensor frame period and the 125 µs 8K report period (aliasing → per-report count jitter);
- burst-read duration and timing jitter (µs-scale at 4–10 MHz SPI);
- RF/receiver buffering.

Motion Sync (sensor buffering) and SensorLock (frame/poll locking) are PixArt-patent-based answers to the first item.

### Cited Findings
- CONFIRMED (code): ZMK PAW3950 drivers use `irq-gpios … GPIO_ACTIVE_LOW | GPIO_PULL_UP` with a **level-active** interrupt. On interrupt they disable the IRQ, submit work that performs a motion burst, accumulate dx/dy, emit, then re-enable — [efogdev src/paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c). The LPC11U35 3950 driver configures MOTION as an input and reads Motion (0x02, bit 7 = motion) then 0x03–0x06 — [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c)
- CONFIRMED (code): an optional `CONFIG_PAW3950_REPORT_INTERVAL_MIN` rate-limits reports and accumulates deltas between them, an example of MCU-side cadence decoupled from sensor frames — [efogdev src/paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c), [badjeff README](https://github.com/badjeff/zmk-paw3950-driver)
- CONFIRMED (code, 3395 datasheet procedure): the burst read sequence and timings (tSRAD 2 µs; up to 12 bytes; tBEXIT 500 ns). Burst can be read in run or rest mode — [kirltrz PAW3395.cpp](https://github.com/kirltrz/PAW3395_Arduino_ESP32/blob/HEAD/PAW3395.cpp)
- REPORTED: XBAB's worked example: a 20 kHz-frame sensor feeding 8 kHz reports yields 2.5 frames per SPI read (125 µs of motion per report). The non-integer ratio causes alternating 2/3-frame reports (aliasing/micro-stutter). XBAB estimates minimum motion latency for current PixArt sensors in the single-digit µs range — [XBAB SensorLock blog](https://xbabtech.com/blog/sensorlock/)
- REPORTED: PixArt patents describe the frame-rate vs USB-rate mismatch problem (unequal per-report motion, "motion reporting latency") and fixed-rate report adjustment — [US11385069](https://patents.google.com/patent/US11385069), [US11962898](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/11962898)
- REPORTED: MotionSync-enabled mice show SPI reads synchronised to USB polls (low SPI timing jitter) at a latency cost — [TechPowerUp Pulsar X2](https://www.techpowerup.com/review/pulsar-x2/5.html)

### Inferences
- INFERRED (arithmetic from cited timings): a 7-byte 3950 burst at 8 MHz SPI takes ≈ 2 µs (tSRAD) + 8 bytes × 1 µs ≈ 9–10 µs. A full 12-byte burst takes ≈ 14–15 µs. At 4 MHz it is ~18–28 µs. Either fits comfortably inside a 125 µs 8K slot. The burst itself is not the latency bottleneck. *When* it happens relative to the RF transmit slot is the bottleneck.
- INFERRED: For an 8K wireless mouse the best-practice MCU design is to schedule the burst read a fixed, minimal lead time before each RF transmit (time-locked to the receiver's USB SOF via the RF protocol), rather than read on MOTION interrupts at arbitrary phase. Doing this requires the mouse firmware to know the receiver's SOF phase. That is an RF-protocol/firmware feature, not a sensor register, so it requires firmware modification on the INCA.
- INFERRED: SensorLock-like "frame capture locked to poll" behaviour would additionally need either (a) a sensor mechanism to align frame capture (possibly what US11385069 enables in 3950/3955 silicon), or (b) choosing a sensor frame period that is an integer divisor of 125 µs. Both depend on undocumented 3950 registers. Classify as **requires reverse engineering** (unverified feasibility).
- INFERRED: Disabling rest/downshift (HP/"performance" mode) is what minimises idle wake-up latency: in rest modes the sensor frame period is much longer. The trade-off is battery, and it is configurable at the sensor level via run/rest downshift registers (3395 addresses; 3950 equivalents unconfirmed).

### Gaps
- The PAW3950 native frame rate(s), whether it is adaptive, and the rest-mode frame periods/units are undocumented publicly.
- Whether the 3950 exposes any sync input or frame-timing register (beyond the motion-sync buffering register) is unknown.
- The INCA's MCU (and whether its firmware reads on MOTION IRQ or on an RF/SOF-locked timer) is outside this note's evidence. It needs firmware analysis (other workstream).

## 6. Can raw frames / SQUAL be read through a mouse's normal firmware?

### Takeaway
At the sensor level, yes: SQUAL is byte 6 of the PAW3950 motion burst (confirmed in open driver code), and PixArt sensors in this family support a raw-pixel dump (PAW3395: 36×36 via RawData_Output 0x58 / RawData_Status 0x59, stationary only). Through LAMZU's stock firmware, no: I found no evidence any stock vendor protocol exposes SQUAL, shutter or raw frames. Doing so requires a firmware patch (SQUAL/shutter = cheap and realistic; raw frames = slow, stationary-only, wired/diagnostic mode only).

### Cited Findings
- CONFIRMED (code): "The library's public PAW3950_BURST_SIZE (6) omits SQUAL. Read one extra byte so the surface-quality value at index 6 is available for diagnostics". The driver accumulates SQUAL samples for a shell diagnostic — [efogdev src/paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c)
- CONFIRMED (code, PAW3395): raw-frame procedure: write 0x7F=0x00, 0x40=0x80, wait until Motion OP_MODE bits = 0, write 0x50=0x01, 0x55=0x04, 0x58=0xFF, poll 0x59 for PG_FIRST|PG_VALID, then read 36×36 = 1,296 pixels from 0x58 (polling PG_VALID each time), then restore 0x40/0x50/0x55 = 0. "The mouse must be stationary during RawData output" — [kirltrz PAW3395.cpp](https://github.com/kirltrz/PAW3395_Arduino_ESP32/blob/HEAD/PAW3395.cpp)
- CONFIRMED (code, PAW3395): page-0 diagnostic registers SQUAL 0x07, RawData_Sum 0x08, Max/Min RawData 0x09/0x0A, Shutter 0x0B/0x0C — [ttwards paw3395.h](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.h)
- REPORTED: third-party utilities for PAW3950 8K mice speak the vendor HID config protocol (e.g., a Linux GTK tool for the MCHOSE A7 V2 Ultra). These tools set DPI/polling-type settings, not sensor diagnostics — [A-jota07/mchose-a7-linux](https://github.com/A-jota07/mchose-a7-linux) (repo description only)

### Inferences
- INFERRED: A firmware patch that appends SQUAL (and, if the 3950 matches the 3395 burst layout, shutter/raw-sum/min/max from bytes 7–11) to a vendor-defined HID diagnostic report is low-risk. It needs only a longer burst read. It would enable surface-quality diagnostics and objective "surface-specific tuning" in the app.
- INFERRED: Raw-frame capture halts tracking (0x40=0x80 forces a non-run state) and needs ~1,300+ status-polled register reads. It is feasible only as an explicit, wired, stationary "diagnostic capture" mode in custom firmware, and the 3950 RawData register addresses/array size are unverified. Classify as **requires firmware modification + reverse engineering**.

### Gaps
- No evidence about whether LAMZU's stock HID protocol has hidden/debug commands that expose sensor registers. This needs the INCA protocol capture/firmware dump (other workstream).
- The PAW3950 raw-frame array dimensions and RawData register addresses are unconfirmed (3395 values assumed).
