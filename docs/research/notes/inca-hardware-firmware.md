# LAMZU INCA hardware, receiver silicon, official software and firmware (as of 2026-12-16)

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

> No files were downloaded and no SHA-256 values were recorded. Plan mode forbids writes, and WebFetch could not reach `fccid.io` or `www.techpowerup.com` because the session's network allowlist blocks them. GitHub repo-contents API calls were also refused for third-party repos. GitHub code-search text fragments did work, and that is how the OpenMouse, Driverless, SuperLamzu and battery-hub evidence below was read. Web evidence comes from search-engine extracts of the cited pages, not full-page reads.
> Labels: **CONFIRMED** = primary evidence (an official LAMZU statement or document, a regulatory filing, or a byte-level capture from real hardware). **REPORTED** = secondary or community source (reviewer teardown text whose photos I could not view, retailer listing, forum or aggregator). **INFERRED** = my own reasoning from the cited facts.

## 1. Which MCU / wireless SoC is in the INCA mouse, and which chip(s) are in the 8K receiver?

### Takeaway
The INCA mouse is built on a Nordic nRF52840 (LAMZU internal project code DM147). The regulatory test record, TechPowerUp's teardown and LAMZU's retail listing all agree on this. Nobody has published the chip identity of the INCA's own 8K receiver (37B0:0010). LAMZU has said officially that its 8K dongles use a Nordic nRF52820. The nRF52820 has only Full-Speed USB, though, so a second USB High-Speed-capable chip is almost certainly in the dongle (or the statement is incomplete). That second chip has not been identified.

### Cited Findings
- **REPORTED (regulatory test record seen via search extract):** device.report's INCA entry lists a test report for model "INCA" with hardware version tagged "DM147" and "NRF52840", rated 3.7 V. — [device.report: Lamzu INCA](https://device.report/lamzu/inca)
- **REPORTED (teardown text; photos not viewed):** TechPowerUp's INCA disassembly page identifies the MCU as a Nordic nRF52840. — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED (retail listing):** The Amazon listing title reads "Lamzu Inca Gaming Mouse, 8K Polling Rate, Optical Switches, TTC Encoder, Paw3950 IC, Nordic 52840 MCU … 8K Dongle Included". — [Amazon B0F18KGJGS](https://www.amazon.com/Lamzu-Symmetrical-High-Hump-Recommended-Claw-Grip/dp/B0F18KGJGS); also [Lume Keebs listing](https://lumekeebs.com/collections/gaming-1/products/lamzu-inca-8k-ultra-lightweight-wireless-gaming-mouse-black)
- **REPORTED:** RTINGS confirms the PAW3950 sensor and 8000 Hz support out of the box. — [RTINGS INCA review](https://www.rtings.com/mouse/reviews/lamzu/inca)
- **CONFIRMED (official LAMZU statement, 2024, about LAMZU 8K dongles in general and not INCA-specific):** "Old 4K dongle cannot update to 8K dongle, the reason is that 8K dongles usd Nordic 52820 MCU, and 4K dongles us Nordic 52810 MCU." — [LAMZU Gear on X](https://x.com/Lamzugear/status/1810194805324140865)
- **REPORTED (teardown text):** TechPowerUp's original Maya review says the 8K dongle "is in fact physically different, in that a Nordic nRF52820 MCU is used instead of a Nordic nRF52810." — [TechPowerUp Maya review p.2](https://www.techpowerup.com/review/lamzu-maya/2.html)
- **CONFIRMED (vendor documentation):** The nRF52820 implements a Full Speed (12 Mbps) USB 2.0 device. — [Nordic nRF52820 product page](https://www.nordicsemi.com/products/nrf52820); [nRF52820 product brief](https://www.mouser.com/datasheet/2/297/nRF52820_SoC_PB_v1_2-1957448.pdf)
- **REPORTED (community design precedent):** The UFA project (ZMK for gaming mice) describes Endgame Gear XM2w / OP1W 4K V2 / Darmoshark 4K/8K receivers as dual-chip: an nRF52820 for radio plus a Nuvoton M483 for high-speed USB, with the nRF52820 not wired directly to USB. — [GitHub 0zLloen/ufa](https://github.com/0zLloen/ufa)
- **REPORTED (community design precedent):** An Overclock.net 8 kHz receiver build pairs an nRF52840 (radio) with an STM32F723 (HS USB) over SPI. The author notes that, at the time, no single chip offered both a radio and HS USB. — [Overclock.net "8kHz wireless"](https://www.overclock.net/threads/8khz-wireless.1791955/)
- **REPORTED (FCC listing):** FCC ID 2A8LL-8KDONGLE ("Mouse Receiver", Shenzhen Lamzu Electronic Technology) was granted 2024-08-20. The filing includes an Internal Photos PDF and a Waltek test report with "EUT INTERNAL PHOTOGRAPHS". I could not open those exhibits. — [electric.garden 8KDONGLE](https://electric.garden/shenzhen-lamzu-electronic-2a8ll/mouse-receiver-8kdongle); [fccid.io grantee 2A8LL](https://fccid.io/2A8LL)
- **REPORTED (FCC listing):** A newer FCC ID, 2A8LL-CRYSTALWII, is titled "8K Dongle" with a grant date of 2026-08-12. — [fccid.co 2A8LL-CRYSTALWII](https://fccid.co/fcc/2A8LL-CRYSTALWII)
- **REPORTED (community firmware project, Dec 2026, a different LAMZU generation):** SuperLamzu ships stock LAMZU firmware images named `LAMZU_Thorn_V2_8K_Mouse_radcode_54H20_v00.00.01.16_20260731.hex`, `LAMZU_Thorn_Dongle_capuapp/capurad_code_V2_v0.0.1.16_20260730.hex` and `LAMZU_DM141_Maya_X_V2_8K_Dongle_54LM20_App_v0.0.3.0_20261009.hex`. Its Maya X V2 target is named "LAMZU MAYA X V2 54LM20 0.0.3.0". — GitHub code search of [Nuitfanee/SuperLamzu](https://github.com/Nuitfanee/SuperLamzu) (`superlamzu/target.py`, `MAYA_X_V2/target.py`, `firmware/`)
- **REPORTED:** LAMZU's Japanese account said in July 2025 that the Aurora web driver was being extended to "Nordic MCU搭載マウス" (Nordic-MCU mice): Atlantis OG V2, Atlantis Mini, Thorn and Maya. — [LAMZU JP on X](https://x.com/LamzuJP/status/1946853725114716439)

### Inferences
- **INFERRED:** USB Full-Speed interrupt endpoints are serviced at most once per 1 ms frame, so an nRF52820 on its own cannot deliver 8000 reports/s. TechPowerUp measured true 8000 Hz wireless on the INCA (see Q6), so the INCA's 8K receiver must contain a USB 2.0 High-Speed-capable device. Either LAMZU's dongle is dual-chip (nRF52820 radio plus an unidentified HS USB MCU or bridge) or it uses a different radio SoC than the 2024 statement describes. Do not assume single-chip nRF52820.
- **INFERRED:** The newer LAMZU "V2" products (Thorn V2, Maya X V2, 8K Dongle V2 at 37B0:002E) moved to the Nordic nRF54 family: nRF54H20 for Thorn V2 ("cpuapp"/"cpurad" cores) and nRF54LM20 for Maya X V2 mouse and dongle. Both have integrated USB High-Speed, which would remove the need for a bridge. This is a different platform from the nRF52840-based INCA, so V2 firmware patches and tools are not transferable to the INCA.
- **INFERRED:** The "DM1xx" strings are LAMZU's internal project codes (DM141 = Maya X V2 per the firmware filename; DM147 = INCA per the test record).
- **INFERRED:** The nRF52840's integrated USB is also Full-Speed only, which matches the INCA's 1000 Hz wired cap (Q6).

### Gaps
- No teardown or photo of the INCA 8K receiver (37B0:0010) chip markings was found. Reading the FCC internal photos for 2A8LL-8KDONGLE (and whichever FCC ID covers the INCA mouse) is the cheapest next step, but fccid.io was not reachable from this session.
- It is not confirmed that the 2A8LL-8KDONGLE filing is the same hardware as the INCA's bundled receiver. It may be the 2024 Maya-era 8K dongle.
- I found no FCC ID that explicitly names the INCA mouse.
- The identity of the HS-USB chip in any LAMZU nRF52-era 8K dongle is unknown.

## 2. Which LAMZU mice share the platform and the receiver (VID/PID landscape)?

### Takeaway
LAMZU uses three USB vendor IDs across generations: 0x3554 ("Compx", early Atlantis/Maya/Thorn), 0x373E (shared "CompX ODM" VID, used for example by the Maya X) and 0x37B0 (LAMZU's own VID, introduced with the INCA). The INCA has model-specific identities: wired 0x0009, 8K receiver 0x0010, 1K receiver 0x000F, mouse DFU bootloader 0x000A and receiver DFU bootloader 0x0002. TACHI, PARO, the 37B0 Maya and the INCA follow the same per-model wired / 1K-receiver / 8K-receiver PID-triplet pattern and speak the same CompX-framed config protocol.

### Cited Findings
- **REPORTED (byte-level hardware capture, community):** "Vendor id 0x37b0 is new — it is not the shared CompX ODM id 0x373e that the existing Lamzu, CRDRAKO, and Attack Shark products enumerate under. Lamzu's own configurator confirms both are live: its DeviceInitFilterVID is 373E;37B0." INCA PIDs: 0x0009 mouse on cable (seen on hardware), 0x000f 1K receiver (vendor table only), 0x0010 8K receiver (seen on hardware), 0x000a mouse DFU bootloader, 0x0002 receiver DFU bootloader. "The two bootloader ids are the identities the mouse and dongle take while firmware is being flashed." — [OpenMouse-Project/mouse-protocol docs/lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED:** The OpenMouse source comments call 0x37B0 "Lamzu's own vendor id, introduced with the Inca 8K". — [OpenMouse src/lamzu/index.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/lamzu/index.ts)
- **REPORTED (community model table, triplets = wired PID, 1K receiver PID, 8K receiver PID):** Maya X 373E:001C/001D/001E; TACHI 37B0:0005/000B/000C; INCA 8K 37B0:0009/000F/0010; Maya 37B0:0011/0013/0015; PARO 37B0:0007/000D/000E. — [milo417/Driverless lib/protocols/compx-candidates.ts](https://github.com/milo417/Driverless/blob/main/lib/protocols/compx-candidates.ts)
- **REPORTED:** battery-hub treats 37B0 PIDs 0x0001 / 0x0003 / 0x0009 / 0x000F / 0x0010 as LAMZU Aurora devices, with 0x0001/0x0003 special-cased. Its README lists "Aurora 1K/8K Receivers" as shared receivers and says the tool "excludes DFU bootloaders, enforces 1000 Hz cap on 1K receivers". It labels early 0x3554 devices as "Early LAMZU CompX (Atlantis / Maya / Thorn)". — [Leonade112/battery-hub](https://github.com/Leonade112/battery-hub) (`src/protocol/lamzu.rs`, `README_en.md`, `src/registry.rs`)
- **REPORTED:** Linux udev rules name the INCA receiver input device "LAMZU LAMZU INCA 8K Receiver" (plus "Consumer Control" and "System Control" children). The older 0x3554 dongle appears as "Compx LAMZU 8K Dongle". — [passionofcrisis/Lamzu-Webdriver-Aurora-Linux-fix](https://github.com/passionofcrisis/Lamzu-Webdriver-Aurora-Linux-fix)
- **REPORTED:** The 8K Dongle V2 enumerates as `37b0:002e LAMZU LAMZU 8K Dongle V2 Dongle`. — [ak4duy/lamzu-linux-udev](https://github.com/ak4duy/lamzu-linux-udev)
- **REPORTED (V2 generation, not INCA):** SuperLamzu constants: Thorn V2 mouse app PID 0x0040, bootloader 0x0041 ("verified_bootloader b0.00.05.01 (37B0:0041)"); receiver app PID 0x002E, bootloader 0x0033; Maya X V2 flash app PIDs mouse 0x0044 / receiver 0x0048 and factory PIDs 0x0045 / 0x0049. — [Nuitfanee/SuperLamzu](https://github.com/Nuitfanee/SuperLamzu) (`superlamzu/target.py`, `superlamzu/receiver.py`, `MAYA_X_V2/target.py`)
- **CONFIRMED (official FAQ, list as of the indexed snapshot):** Aurora-compatible mice: Maya X, Tachi, Inca, Paro Aurora, Maya Doodle, Atlantis Mini [champion edition], Lamzu+Fnatic Maya 8k, Atlantis Mini Pro/4k, Atlantis OG V2 PRO/4k, Thorn, Maya, Paro. The FAQ says "Aurora tech is better than Crystal Wireless tech". — [LAMZU FAQ: What is Aurora?](https://lamzu.com/blogs/faq/what-is-aurora)

### Inferences
- **INFERRED:** Each 37B0 model ships with its own receiver PIDs (INCA 0x000F/0x0010, PARO 0x000D/0x000E, TACHI 0x000B/0x000C). That suggests per-model receiver firmware images, even if the receiver hardware is common. A receiver from another model may not be interchangeable without LAMZU's tooling. Shared "Aurora 1K/8K receivers" (possibly 0x0001/0x0003) also appear to exist.
- **INFERRED:** "CompX"/"Compx" (VID 0x3554, and the "CompX ODM" 0x373E) looks like a firmware/solution provider whose HID protocol framing LAMZU kept when it moved to its own VID. "CompX framing" therefore describes the protocol, not necessarily the silicon.
- **INFERRED:** 2A8LL-CRYSTALWII ("8K Dongle", 2026) is probably a "Crystal Wireless II" receiver generation, consistent with the FAQ's "Crystal Wireless" naming.

### Gaps
- The meaning of 37B0:0001 and 0x0003 is not documented in anything I could read.
- I could not tell whether the INCA's 0x0010 receiver hardware is identical to the TACHI/PARO 8K receivers.
- Whether an INCA works with the 8K Dongle V2 (0x002E) is unknown.

## 3. Switches, encoder, battery and other latency-relevant components

### Takeaway
The main buttons use Omron D2FP-FN2 optical switches (mechanically bounce-free, so 0 ms debounce is viable). The side buttons use TTC low-profile mechanical switches, the scroll wheel uses a TTC encoder, and the battery is about 250 mAh. These details come from reviewer teardowns; I could not view the photos myself.

### Cited Findings
- **REPORTED (teardown text):** "A pair of Omron D2FP-FN2 (China) optical switches are used", described as immune to wear-induced double-clicking. — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED:** Side buttons use "a set of 2-pin, low-profile switches from TTC (brown, blue plunger)". — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED:** "The Inca comes with a TTC encoder of the blue/yellow core variety" (not the LAMZU-branded encoder of the Maya X). — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html). EloShapes instead calls it a "TTC Gold mechanical encoder" and rates the optical switches at 70 M clicks. — [EloShapes INCA](https://www.eloshapes.com/mouse/compare?p=lamzu-inca)
- **REPORTED:** "The Inca utilizes a 250 mAh battery instead of the 300 mAh battery found on the Maya X." — [TechPowerUp INCA review](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED:** The test record lists a rated voltage of 3.7 V (consistent with a single Li-ion/LiPo cell). — [device.report: Lamzu INCA](https://device.report/lamzu/inca)
- **REPORTED:** Disassembly requires removing screws under the front and rear skates and releasing five clips on the sides and rear. A cable links the top and bottom shells. — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED:** A rattle from the main buttons is audible when the mouse is shaken. — [TechPowerUp INCA review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **REPORTED (conflicting, low reliability):** EsportsMice lists "Huano Transparent" switches, 48 g and 80 h battery, which conflicts with the sources above. — [esportsmice.com INCA](https://esportsmice.com/mice/lamzu-inca)
- **REPORTED:** Weight is about 40 g and dimensions 122 × 63 × 40 mm. — [BuildCores](https://www.buildcores.com/products/Mouse/33ghda64g/LAMZU-Inca)

### Inferences
- **INFERRED:** Because the main switches are optical, the firmware's debounce for left and right click can stay at 0 ms with no bounce risk. TechPowerUp reports a "slam-click prevention algorithm" (Q5) that is described as adding no latency. Side buttons and the encoder are mechanical, so they do need debounce. Whether the single "Debounce" field (page 0x00, cmd 0x88) applies to all buttons or only the main ones is unknown.

### Gaps
- No primary photo of the switch, encoder or battery markings was viewed.
- PCB layout details (SWD test pads on mouse or receiver, sensor SPI routing, crystal) were not found. These matter for any recovery path that needs SWD.
- The battery cell part number and connector type are unknown.

## 4. How LAMZU distributes software and firmware; version history; bricking and recovery

### Takeaway
INCA configuration is done through LAMZU's "Aurora" WebHID web driver at lamzu.net (Chrome/Edge). LAMZU also distributes an Aurora desktop app that carries a device table with an INCA record. Firmware is published as per-model archives on lamzu.com (for example `LAMZU_INCA_00.00.00.19.rar`, about 5.7 MB, posted on LAMZU's site 2026-06-05). Public changelogs are generic. Known INCA versions: 0.0.0.14, 0.0.0.15, 0.0.0.16 (added 20K FPS, temporarily pulled after user reports), 0.0.0.18 (seen on hardware) and 0.0.0.19. LAMZU warns that wrong firmware can disable a device. The only official recovery advice I found is generic: re-pair, use a second mouse, contact support.

### Cited Findings
- **CONFIRMED (official LAMZU posts):** Aurora web driver launch: "Aurora Web Driver is here ⚡ Atlantis V2/MINI, Thorn, and Maya now support our web-based driver." — [LAMZU Gear on X](https://x.com/Lamzugear/status/1946640076110274794). It was first published for the Maya X only. — [LAMZU JP on X](https://x.com/LamzuJP/status/1838499865640444015)
- **REPORTED:** The hub URL is `https://www.lamzu.net/#/project/items` (from a community Electron wrapper of the official site). — [aronjanosch/lamzu-aurora-electron](https://github.com/aronjanosch/lamzu-aurora-electron)
- **REPORTED:** Reviews say the driver uses WebHID and works only on Chromium browsers. RTINGS says CPI, polling and macros are configured through the web-based Aurora software. — [TechPowerUp INCA review p.7](https://www.techpowerup.com/review/lamzu-inca/7.html); [RTINGS INCA review](https://www.rtings.com/mouse/reviews/lamzu/inca)
- **REPORTED (community capture that read the official app):** "The Aurora desktop app carries a device table with an INCA record." Fields include `PIDWireless4K8K=0010`, `DPIMax=30000`, `PollingRateWired=125;250;500;1000`, `_8KDonglePollingRate=500;1000;2000;4000;8000`, `LOD=0.7;1;2`, `SleepTimeGrade=10s;30s;1min;5min;10min;30min`, `DPIMaxStageNum=5`, `DeviceInitFilterVID=373E;37B0`. — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED (driver aggregator mirroring LAMZU downloads):** INCA firmware 00.00.00.19 is file `LAMZU_INCA_00.00.00.19.rar`, about 5.7 MB, published on LAMZU's site 2026-06-05 (mirrored 2026-06-16). The changelog is generic. Earlier INCA entries 00.00.00.14 and 00.00.00.15 also exist. PARO Aurora also has a 00.00.00.19 entry. — [TousLesDrivers INCA 0.0.0.19](https://touslesdrivers.com/index.php?v_code=86010&v_page=23); [INCA 0.0.0.15](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81534&v_langue=en); [INCA 0.0.0.14](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81192&v_langue=en); [PARO Aurora 0.0.0.19](https://www.touslesdrivers.com/index.php?v_page=23&v_code=86011&v_langue=en)
- **REPORTED:** RTINGS (Oct 2025) said its unit was on 0.0.0.15 and that "the new update available that has the 20k FPS (the 0.0.0.16) has been pulled out from their website due to some users reports". — [RTINGS INCA review](https://www.rtings.com/mouse/reviews/lamzu/inca)
- **REPORTED:** TechPowerUp tested on firmware 0.0.0.16 with the "20K FPS" mode. — [TechPowerUp INCA review p.5](https://www.techpowerup.com/review/lamzu-inca/5.html)
- **REPORTED (hardware capture):** The firmware query (page 0x00, cmd 0x81) returned dongle `00 00 00 12 00 37 b0 00 10 …` and mouse `00 00 00 12 00 09`, decoded as dongle 0.18 and mouse 0.18. The dongle payload echoes its VID/PID at bytes 5–8. — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **CONFIRMED (official download page):** It warns that flashing incorrect firmware may disable the device and gives service@lamzu.com as the contact. — [LAMZU Software Download](https://lamzu.com/pages/download)
- **CONFIRMED (official, older and not INCA-specific):** LAMZU's Mini 4K & Pro download page acknowledges users who could not update, mice "bricked during the update", and "unrecognized device" after pairing. The workaround is to use two mice for the update and re-pair the dongle afterwards. — [LAMZU Mini 4K & Pro Download](https://lamzu.com/pages/mini-4k-pro-download)
- **CONFIRMED (official):** LAMZU publishes an 8K-dongle pairing FAQ. — [LAMZU FAQ: pair the 8K dongle](https://lamzu.com/blogs/faq/how-to-pair-the-8k-dongle-with-the-lamzu-mouse)
- **CONFIRMED (official):** LAMZU driver release notes pages exist, one of which mentions a separately updatable receiver firmware version. — [Details for this new driver](https://lamzu.com/pages/details-for-this-new-driver); [Driver update Nov 14 2023](https://lamzu.com/pages/details-for-new-driver-update-in-oct-31-2023)
- **REPORTED (third-party guide):** Says LAMZU also offers a packaged installable application besides the web driver, and that the downloadable driver is not Mac-compatible. — [gearinsightworks LAMZU software guide](https://gearinsightworks.com/lamzu-software-driver-guide/)
- **REPORTED (precedent from another LAMZU generation):** SuperLamzu, a community project for the nRF54-based Thorn V2 / Maya X V2, says its "restore stock" flashes the bundled stock image. It provides no live firmware backup or export, and lost boot, identity or pairing data cannot be restored. If neither APP nor Bootloader enumerates, USB recovery is not guaranteed (translated from `docs/flashing.md`). — [Nuitfanee/SuperLamzu](https://github.com/Nuitfanee/SuperLamzu)

### Inferences
- **INFERRED:** The firmware version byte is the 4th byte of the 0x81 reply. 0x12 = 0.0.0.18, so the user's reported 0.0.0.19 should read back as `00 00 00 13`. Mouse and dongle versions are reported separately, so a version check should verify both.
- **INFERRED:** INCA updates are delivered as a model-specific .rar (about 5.7 MB) containing a Windows updater with embedded images, not as a raw hex. The flasher re-enumerates mouse and dongle as DFU bootloader PIDs 0x000A and 0x0002. It is not known whether the update protocol accepts unsigned images or whether image readback (backup) is possible.
- **INFERRED:** No LAMZU source describes a user-accessible firmware readback or backup. LAMZU's tools appear to be write-only. A "verified backup" of the original INCA firmware may therefore only be possible by archiving LAMZU's official update packages plus the device's config/pairing state via the config protocol, unless a readback command or SWD access exists.

### Gaps
- No changelog contents for 0.0.0.17, 0.0.0.18 or 0.0.0.19 were found. LAMZU's text for 0.0.0.19 is generic.
- I could not confirm whether 0.0.0.16 or the 20K FPS mode was re-released, or whether it is present in 0.0.0.19.
- The updater package contents (exe name, embedded image format, encryption or signatures, bootloader name, image size) could not be inspected: no download was possible in this session.
- I found no INCA-specific brick reports or official INCA recovery procedure.

## 5. Settings LAMZU officially exposes for the INCA

### Takeaway
LAMZU exposes these INCA settings: DPI (up to 30,000, 5 stages, separate X/Y axes), polling (wired 125–1000 Hz; 8K receiver 500–8000 Hz), LOD 0.7/1/2 mm, Motion Sync, Ripple Control, Angle Snapping, debounce 0–15 ms (1 ms steps), a sleep timer (10 s–30 min), "Competitive" mode versus default "High-Speed" mode, a "Hyper" mode, and a firmware-gated "20K FPS" sensor mode. Each setting has a known read command on the CompX-framed config channel (MI_02, feature report 0, 64-byte payload).

### Cited Findings
- **REPORTED (byte-level hardware capture):** The config channel is interface MI_02, usage page 0xFFFF, usage 0x0000, feature report ID 0. It accepts only a 65-byte buffer (report ID 0 plus a 64-byte CompX packet). The header is `status, _, target, length, page, command`, with OK status 0xA1, mouse target 0x02 and dongle target 0x00. MI_00 is the boot mouse. MI_01 holds Consumer (0x0C/0x01), System (0x01/0x80), Keyboard (0x01/0x06) and vendor collections 0xFFA0/0x0001 and 0xFFFF/0x0001, which reject `HidD_SetFeature`. — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED (same capture, read-only commands, target 0x02):**
  - page 0x00: 0x81 firmware; 0x83 battery (`00 64` = 100 %); 0x85 active profile (`01`); 0x87 sleep timeout (`01 00 3c` = 60 s); 0x88 debounce (`01 00` = 0 ms)
  - page 0x01: 0x80 polling (`01 40` = 4000 Hz in the 8K family); 0x81 DPI stages (5 stages, big-endian X/Y pairs 400, 2000, 1600, 3200, 6400); 0x82 active stage; 0x84 angle snapping; 0x88 LOD (`01 01`); 0x89 motion sync; 0x8A ripple control; 0x8B hyper mode; 0x8D separate axes; 0x93 competitive mode
  - Polling codes come in two families: 0x01 = 1000 Hz in the 125/250/500/1000 family, and 0x10 = 1000 Hz in the 1000/2000/4000/8000 family. The cable answered 0x01 and the 8K receiver 0x40.

  — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED (official app table, read by the capture author):** LOD options 0.7/1/2 mm; sleep grades 10 s, 30 s, 1 min, 5 min, 10 min, 30 min; DPI max 30000; 5 DPI stages. — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED (reviewer):** Debounce range is 0–15 ms in 1 ms steps. The reviewer recommends 0 ms because optical switches don't bounce and "a slam-clicking prevention algorithm that does not add any latency has been implemented". Wireless click latency is 0.4 ms at the lowest debounce. — [TechPowerUp INCA review p.7](https://www.techpowerup.com/review/lamzu-inca/7.html)
- **REPORTED (reviewer):** "MotionSync" synchronizes SPI reads with USB polls, at the cost of up to one polling interval of added motion delay. — [TechPowerUp INCA review p.7](https://www.techpowerup.com/review/lamzu-inca/7.html)
- **REPORTED (reviewer):** Enabling "Competitive" instead of the default "High-Speed" mode puts the INCA "ahead by slightly more than 0.5 ms" at both 1600 and 30,000 CPI. The "20K FPS" mode "retains corded mode, but increases maximum framerate from around 14,000 to 20,000", still subject to framerate scaling. Its downsides are more jitter, possibly reduced low-velocity accuracy, and higher power draw. — [TechPowerUp INCA review p.5](https://www.techpowerup.com/review/lamzu-inca/5.html)
- **REPORTED (reviewer):** "For polling rates above 1000 Hz, corded mode is selected by default", so the power-mode settings only affect framerate scaling there. — [TechPowerUp INCA review](https://www.techpowerup.com/review/lamzu-inca/6.html)
- **REPORTED:** RTINGS says the INCA tracks on glass (versus the OP1 8k). — [RTINGS comparison](https://www.rtings.com/mouse/tools/compare/endgame-gear-op1-8k-lamzu-inca/50314/96641)

### Inferences
- **INFERRED:** "Hyper mode" (page 0x01, cmd 0x8B) is the most likely protocol switch for the "20K FPS" feature, and "Competitive mode" (0x93) matches TechPowerUp's Competitive vs High-Speed toggle. Neither mapping has been confirmed by a write test.
- **INFERRED:** Every user-facing INCA setting has a readable protocol field. A PawTune configuration layer can therefore read, back up and restore the full user configuration without firmware modification. Writes have not been characterised by OpenMouse (it captured reads only), but Driverless reports verified DPI and polling writes on INCA 8K.
- **INFERRED:** Settings that the official table does not expose cannot be reached through configuration alone: sensor framerate or run-mode registers beyond Competitive/Hyper, LOD values other than 0.7/1/2, surface tuning, and direct PAW3950 register access. These need hidden commands (unknown) or firmware patches.

### Gaps
- No captured write semantics for motion sync, ripple, hyper, competitive or separate-axes.
- No evidence of hidden or debug commands (for example raw sensor-register access) in the INCA protocol.
- Whether debounce has separate press and release values, or per-button values, is unknown.
- I did not find LAMZU's official description of what "Hyper" and "Competitive" change at the sensor level.

## 6. Is 8K wired or wireless-only? Battery impact of 8K

### Takeaway
8000 Hz is available only through the 8K wireless receiver. Wired mode is capped at 1000 Hz, which matches the nRF52840's Full-Speed USB. TechPowerUp measured true, stable 8000 Hz wireless but only about 0.6 ms of motion-delay benefit at 8K. Battery is about 250 mAh. TechPowerUp estimated about 40 h at 1000 Hz with 20K FPS enabled; RTINGS expects roughly 20 h. Neither source gives an 8K-specific figure.

### Cited Findings
- **CONFIRMED (official manual, via retailer manual mirror):** The INCA supports 2.4 GHz wireless up to 8K polling and wired mode at 1K. — [manuals.plus INCA manual](https://manuals.plus/asin/B0F18KGJGS)
- **REPORTED (official app table):** `PollingRateWired = 125;250;500;1000` and `_8KDonglePollingRate = 500;1000;2000;4000;8000`. On hardware, the cable used the 1K family and the 8K receiver the 8K family. — [OpenMouse lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **REPORTED (reviewer):** Up to 8000 Hz is supported wirelessly and wired tops out at 1000 Hz. True 8000 Hz wireless polling was observed, and stability was "flawless" at 2000 and 4000 Hz. 8000 Hz gave only about 0.6 ms of motion-delay advantage, "likely due to a larger buffer to prevent missed polls". — [TechPowerUp INCA review p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)
- **REPORTED (reviewer):** At 1000 Hz with 20K FPS enabled, the battery dropped 10 % every 4 h, which TechPowerUp projected as about 40 h. Higher polling rates lower battery life. — [TechPowerUp INCA review p.7](https://www.techpowerup.com/review/lamzu-inca/7.html)
- **REPORTED:** RTINGS does not test battery directly but expects about 20 h of continuous use, and expects 8000 Hz battery life to be underwhelming compared with larger flagships. — [RTINGS INCA review](https://www.rtings.com/mouse/reviews/lamzu/inca)
- **REPORTED (general 8 kHz precedent):** A DIY 8 kHz build reported roughly three times higher power draw at 8 kHz with an overclocked sensor. — [Overclock.net "8kHz wireless"](https://www.overclock.net/threads/8khz-wireless.1791955/)

### Inferences
- **INFERRED:** Because the wired path is Full-Speed USB on the nRF52840, wired 8K is impossible on this hardware even with firmware changes. The 8K path will always be mouse → 2.4 GHz → receiver (HS USB). This supports the user's wireless-first priority.
- **INFERRED:** TechPowerUp's "larger buffer" observation suggests receiver-side buffering or latency at 8K that may be tunable only in receiver firmware. Its existence and size are unverified.
- **INFERRED:** The 1K receiver (0x000F) enforces a 1000 Hz cap, so INCA owners using a 1K receiver cannot get 8K.

### Gaps
- No measured battery life at 4K or 8K for the INCA was found.
- I found no data on wireless packet loss or jitter at 8K under interference, or on how the receiver behaves with buffered or missed packets.
- I found no LAMZU statement on the radio protocol (proprietary 2.4 GHz ESB-like versus other), channel hopping, or link timing.
