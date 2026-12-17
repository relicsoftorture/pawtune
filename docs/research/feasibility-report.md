# PawTune wins through configuration, not firmware

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

A custom Windows app can safely reach everything LAMZU's stock firmware already exposes on the INCA, but nothing beyond it. Every Aurora setting sits behind one documented **64-byte CompX feature report on interface MI_02**: polling (500–8000 Hz through the 8K receiver, 125–1000 Hz wired), five DPI stages up to 30,000, lift-off 0.7/1/2 mm, Motion Sync, ripple control, angle snapping, press debounce 0–15 ms, the sleep timer, and the Hyper and Competitive/"20K FPS" sensor modes. A real INCA answers reads on all of them. Sister CompX mice accept writes with read-back verification. That is enough for a verified snapshot → write → read-back → restore configuration layer and a rigorous software-only polling and tracking benchmark. The changes that would actually lower latency need firmware: disabling the PAW3950's undocumented smoothing and slow-speed DPI downshift, SensorLock-style frame phasing, letting button reports jump ahead of buffered motion at 8K, release-debounce control, and fixing the receiver's 8K buffering. Each one means patching the **Nordic nRF52840** mouse firmware or the receiver's **unidentified High-Speed USB chip**. For the INCA there is no verified flashing protocol and no known recovery chord, and a byte-exact backup is unlikely to be possible without a debug probe. Wired 8K is impossible on this silicon because the nRF52840's USB is Full-Speed. The user's own setup is just as limiting: software-only click timing, no second mouse and no debug hardware mean PawTune can measure report delivery but **cannot measure click latency or motion latency at all**. It could not prove a firmware latency gain even if one were achieved. The defensible path is to ship the configuration layer and the delivery benchmark, treat firmware as gated static research, and re-verify the TechPowerUp, XBAB and LAMZU figures this session could not reach.

## The INCA pairs a Full-Speed nRF52840 with an unidentified 8K receiver

Three independent secondary sources say the mouse runs a **Nordic nRF52840**: TechPowerUp's teardown text ([TechPowerUp INCA p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)), the Amazon listing title "Nordic 52840 MCU" ([Amazon](https://www.amazon.com/Lamzu-Symmetrical-High-Hump-Recommended-Claw-Grip/dp/B0F18KGJGS)), and a regulatory record tagged "DM147" and "NRF52840" ([device.report](https://device.report/lamzu/inca)). Nobody has published a photo-verified chip marking, so the identity is REPORTED, not CONFIRMED. The silicon sets hard limits. The nRF52840 is a 64 MHz Cortex-M4F with a **Full-Speed (12 Mbps) USB 2.0 controller** ([Nordic nRF52840](https://www.nordicsemi.com/Products/nRF52840)). Full-Speed interrupt endpoints poll at most once per 1 ms frame, while High-Speed microframes allow 125 µs ([Arm MDK USB concepts](https://arm-software.github.io/MDK-Middleware/main/USB/USB_Concepts.html); [Microchip USB frames](https://developerhelp.microchip.com/xwiki/bin/view/applications/usb/how-it-works/frame/)). The INCA manual, LAMZU's Aurora device table and a hardware capture all agree: wired mode tops out at 1000 Hz, and 8000 Hz exists only through the receiver ([manuals.plus INCA manual](https://manuals.plus/asin/B0F18KGJGS); [OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)). **Wired 8K is not a firmware problem. It would need a different MCU.**

The receiver (37B0:0010) is the bigger unknown. In 2024 LAMZU said its 8K dongles use a **Nordic nRF52820** ([LAMZU on X](https://x.com/Lamzugear/status/1810194805324140865); [TechPowerUp Maya p.2](https://www.techpowerup.com/review/lamzu-maya/2.html)). But that chip also has only Full-Speed USB ([Nordic nRF52820](https://www.nordicsemi.com/products/nrf52820); [nRF52820 brief](https://www.mouser.com/datasheet/2/297/nRF52820_SoC_PB_v1_2-1957448.pdf)), and TechPowerUp observed true 8000 Hz wireless polling on the INCA ([TechPowerUp INCA p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)). So a High-Speed-capable chip must also be in the dongle. Comparable designs pair:

| Radio chip | High-Speed USB chip | Example | Source |
|---|---|---|---|
| nRF52820 | Nuvoton M483 | Endgame Gear and Darmoshark receivers | [UFA](https://github.com/0zLloen/ufa) |
| nRF52840 | WCH CH32V305 | A CompX-ecosystem record | [OpenMouse Hitscan identity](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/hitscan/HID-IDENTITY.md) |
| nRF54L15 | Artery AT32F405 | RAWM Leviathan V4 | [TechPowerUp RAWM Leviathan V4](https://www.techpowerup.com/review/rawm-leviathan-v4/4.html) |

The FCC filing 2A8LL-8KDONGLE includes internal photos that would settle the question, but fccid.io was unreachable, and the filing may cover the older Maya-era dongle ([electric.garden 8KDONGLE](https://electric.garden/shenzhen-lamzu-electronic-2a8ll/mouse-receiver-8kdongle); [fccid.io 2A8LL](https://fccid.io/2A8LL)). A newer filing, 2A8LL-CRYSTALWII ("8K Dongle"), was granted in August 2026 ([fccid.co](https://fccid.co/fcc/2A8LL-CRYSTALWII)). LAMZU's newer V2 products moved to nRF54H20 and nRF54LM20 parts with on-chip High-Speed USB. Community firmware tools for those products, such as SuperLamzu, do not carry over to the INCA ([SuperLamzu](https://github.com/Nuitfanee/SuperLamzu)).

LAMZU moved to its own vendor ID with the INCA. Earlier models enumerate under the shared CompX ODM ID 0x373E, and LAMZU's configurator filter accepts both ([OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md); [OpenMouse lamzu/index.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L136-L196)).

| Role | VID:PID | Seen on hardware? | Source |
|---|---|---|---|
| INCA, wired | 37B0:0009 | Yes | [OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md) |
| INCA 8K receiver | 37B0:0010 | Yes | same |
| INCA 1K receiver (capped at 1000 Hz) | 37B0:000F | No, vendor table only | same; [Driverless](https://github.com/milo417/Driverless/blob/main/lib/protocols/compx-candidates.ts) |
| Mouse DFU bootloader | 37B0:000A | No, vendor table only | [OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md) |
| Receiver DFU bootloader | 37B0:0002 (shared with the PARO 8K dongle) | No, vendor table only | same |

LAMZU distributes INCA firmware as per-model Windows updater archives. The user's version is `LAMZU_INCA_00.00.00.19.rar`, about 5.7 MB, posted 2026-06-05 with a generic changelog ([TousLesDrivers 0.0.0.19](https://touslesdrivers.com/index.php?v_code=86010&v_page=23)). The known version history:

| Version | What is known | Source |
|---|---|---|
| 0.0.0.14, 0.0.0.15 | Published builds | [TousLesDrivers 0.0.0.14](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81192&v_langue=en); [0.0.0.15](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81534&v_langue=en) |
| 0.0.0.16 | **Introduced 20K FPS; pulled after user reports.** The build TechPowerUp tested | [RTINGS INCA](https://www.rtings.com/mouse/reviews/lamzu/inca); [TechPowerUp INCA p.5](https://www.techpowerup.com/review/lamzu-inca/5.html) |
| 0.0.0.18 | Only public byte capture; mouse and receiver both read `00 00 00 12` | [OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md) |
| 0.0.0.19 | User's build; should read `00 00 00 13` (INFERRED) | — |

Mouse and receiver report their versions separately. LAMZU warns that flashing the wrong firmware can disable the device ([LAMZU download page](https://lamzu.com/pages/download)). Its only published recovery advice, written for older models, is to re-pair and to update using a second mouse ([LAMZU Mini 4K & Pro](https://lamzu.com/pages/mini-4k-pro-download)). The rest of the hardware, per TechPowerUp's teardown ([TechPowerUp INCA p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)):

| Component | Part | Note |
|---|---|---|
| Main buttons | **Omron D2FP-FN2 optical switches** | Bounce-free. EsportsMice lists Huano switches instead ([EsportsMice](https://esportsmice.com/mice/lamzu-inca)) |
| Side buttons | TTC mechanical | Need debounce |
| Scroll wheel | TTC encoder | Mechanical |
| Battery | 250 mAh | — |

The bootloader is the crux of the firmware question, and it is the least documented part. Both DFU identities come from LAMZU's configurator table, not from anything seen on USB. The only probe-free bootloader documented on this OEM platform is the **CompX nRF52840 resident HID bootloader**. It was reverse-engineered on one Glorious Series One Pro (VID 0x258A) in November 2026 ([OpenMouse Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md); [mouse-firmware-re bootloader protocol](https://github.com/0zLloen/mouse-firmware-re/blob/814bb58c3e0c0fd19ede39fafbcdaa9e3743a476/platforms/compx-nrf52/bootloader-protocol.md)):

| Element | Behaviour on the Glorious unit |
|---|---|
| Entry | Application packet: page 0, command 0x00, argument 0xB0. Writes a magic value to RAM and resets |
| `Program` (0x02) | ≤32-byte chunks XORed with 0x55, for addresses 0x6000–0x4D7FF, staged in a second copy |
| `VerifyByAddress` (0x83) | Reads back only the staging copy |
| `Exit` (0x04) | Copies the staging copy over the application **with no image validation** |
| Recovery chord | Back+Forward+DPI held at plug-in forces the bootloader |
| Readout protection | `UICR.APPROTECT` enabled |

This is not Nordic Secure DFU, which would require signed init packets ([nRF5 SDK DFU validation](https://docs.nordicsemi.com/bundle/sdk_nrf5_v16.0.0/page/lib_bootloader_dfu_validation.html)). Whether the INCA's 37B0:000A speaks this protocol is **unverified**. LAMZU's table flags the INCA family `IsNewProtocol: 1, IsCompx: 0`, which hints at a different lineage ([OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)).

## Every Aurora setting rides one 64-byte feature report on MI_02

A byte-level capture from a real INCA on Windows 11, firmware 0.0.0.18, pins down the configuration channel ([OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)). The device exposes seven HID collections, and the cable and the receiver expose identical sets:

| Interface | Collections | Note |
|---|---|---|
| MI_00 | Boot mouse | Opened exclusively by Windows |
| MI_01 | Consumer, system and keyboard collections, plus two vendor collections | The vendor collections reject feature reports |
| **MI_02** | **Usage page 0xFFFF, usage 0x0000** | Configuration channel. **Accepts exactly one buffer size: 65 bytes** (report ID 0 plus a 64-byte CompX packet) |

**Packet format.** Each packet has a six-byte header `[status, 0, target, length, page, command]` followed by arguments, and **no checksum** ([codec.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/compx/codec.ts#L1-L22); [Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md)).

| Status | Meaning |
|---|---|
| 0xA1 | OK |
| 0xA0 | Pending |
| 0xA2 | Unsupported |
| 0xA3 | "Busy" according to OpenMouse; "no handler" according to the Glorious notes |
| 0xA4 | Link down |

**Targets.** 0x02 addresses the mouse; through the receiver it is relayed over the radio. 0x00 addresses the receiver itself and 0x01 pairing.

**Transaction.** One `HidD_SetFeature`, then up to 12 `HidD_GetFeature` polls: three 30 ms apart, then 300 ms apart to wake a sleeping mouse. A reply is accepted only when its status is 0xA1 and it echoes the request's page and command ([hid.ts transaction](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L1087-L1116)).

**PawTune architecture.** Windows' Raw Input Manager opens mouse collections exclusively ([Microsoft HID architecture](https://learn.microsoft.com/windows-hardware/drivers/hid/hid-architecture); [TLCs opened for system use](https://docs.microsoft.com/windows-hardware/drivers/hid/top-level-collections-opened-by-windows-for-system-use)), so the app splits cleanly into three parts:

| Part | How it works |
|---|---|
| Configuration | MI_02 through hidapi or hid.dll `HidD_SetFeature`/`HidD_GetFeature` ([HidD_SetFeature](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidsdi/nf-hidsdi-hidd_setfeature)), with no elevation |
| Measurement | Raw Input in a foreground window |
| ETW | Optional elevated helper |

The command set below comes from OpenMouse's driver tables, with the INCA's own replies from the capture ([hid.ts command tables](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L127-L177); [polling codes](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L136-L196); [INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)). In every known pair, the write opcode is the read opcode with bit 7 cleared. That is a pattern, not a guarantee.

| Setting | Page | Read | Write | Encoding | INCA reply (fw 0.0.0.18) |
|---|---|---|---|---|---|
| Firmware version | 0x00 | 0x81 | — | Bytes 0–3 = version; then PID (mouse) or VID+PID (receiver) | Mouse `00 00 00 12 00 09`; receiver `00 00 00 12 00 37 b0 00 10` |
| Battery | 0x00 | 0x83 | — | [charging, percent] | `00 64` = 100 % |
| Active profile | 0x00 | 0x85 | LunaFury path only | 1-based | `01` |
| Sleep timeout | 0x00 | 0x87 | 0x07 | Big-endian seconds; vendor steps 10 s–30 min | `01 00 3c` = 60 s |
| Debounce (press) | 0x00 | 0x88 | 0x08 | ms, 0–15 | `01 00` = 0 ms |
| Polling rate | 0x01 | 0x80 | 0x00 | Wired 08/04/02/01 = 125/250/500/1000 Hz; receiver 10/20/40/80 = 1000/2000/4000/8000 Hz | Receiver `01 40` = 4000 Hz; cable `01 01` = 1000 Hz |
| DPI stages | 0x01 | 0x81 | 0x01 | Big-endian X/Y pairs, step 50, max 30,000, up to 5 stages | 5 stages |
| Active DPI stage | 0x01 | 0x82 | LunaFury path only | 1-based | `01 02` |
| Angle snapping | 0x01 | 0x84 | 0x04 | bool | Off |
| Lift-off distance | 0x01 | 0x88 | 0x08 | 0x87 = 0.7 mm, 0x01 = 1 mm, 0x02 = 2 mm | `01 01` = 1 mm |
| Motion Sync | 0x01 | 0x89 | 0x09 | bool | Off |
| Ripple control | 0x01 | 0x8A | 0x0A | bool | Off |
| Hyper mode | 0x01 | 0x8B | 0x0B | bool | Off |
| Separate X/Y DPI | 0x01 | 0x8D | Unknown | bool | Off |
| Competitive / "20K FPS" / TrackingMode | 0x01 | 0x93 | 0x13 | bool | Off |

**INCA writes are still unproven.** The capture is read-only, and its author states that "Writes are entirely uncaptured… every setter this driver inherits is still unproven on an Inca" ([OpenMouse INCA capture](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)). The write encoding is strongly evidenced on a sister CompX PAW3950 8K mouse, the Vancer Akitsu. There, every write was confirmed by read-back **through the 8K receiver** and survived a power cycle: polling at 500/2000/4000/8000 Hz, sleep, debounce, angle snapping, Motion Sync, ripple and 20K FPS ([OpenMouse Vancer notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)). The Driverless project's CompX table lists the INCA's PID triplet and is said to have exercised DPI and polling writes, which this research could not confirm ([Driverless](https://github.com/milo417/Driverless/blob/main/lib/protocols/compx-candidates.ts)). OpenMouse's setters write, re-read and throw on mismatch ([hid.ts setters](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L787-L940)). That gives PawTune its post-change verification pattern.

**Four protocol traps matter:**

| Trap | Detail | Source |
|---|---|---|
| Profile-scoped writes | Must target the active profile: "writing to profile 1 is silently ignored when a different onboard profile is active" | [hid.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts) |
| Polling codes | 1000 Hz has two codes: 0x01 wired, 0x10 on the receiver | [polling codes](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L136-L196) |
| Receiver relay | Tens of milliseconds per exchange and transient 0xA4 link drops. On a Glorious CompX receiver, a sequence-wrap bug can replace the real reply with a stale one. Every reply must be echo-checked and retried | [Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md) |
| Read-back limits | Read-back proves a value was stored, not that the firmware acts on it. On Glorious classic firmware one "get" opcode actually writes, so each read opcode must be validated per device | same |

**Some opcodes are dangerous.** On the same platform:

| Command | Effect |
|---|---|
| Page 0, command 0x00, argument 0xB0 | Enters the bootloader |
| Page 0, command 0x00, argument 0xA0 | Enters RF test mode |
| Receiver command 0x0A | Rewrites the RF ID and unpairs the mouse |

Source: [Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md). PawTune must therefore run from a hard allow-list and never probe low write opcodes.

**Read probing is the cheap way to find hidden capabilities.** Read opcodes are 0x80 and above, and an unsupported read answers 0xA2. Sister LunaFury firmware has commands worth probing ([lunafury.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/lunafury.ts); [LunaFury testing](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lunafury-testing.md)):

| Read opcode | LunaFury function |
|---|---|
| 0x92 | Per-button debounce with two timing fields, likely press and release |
| 0x94 | Sensor angle tuning, ±30° |
| 0x98 | "Lightning trigger" mode |
| 0x99 | Wheel guard |

No public CompX code contains a raw PAW3950 register passthrough.

**The mode labels conflict.** Three sources name these toggles differently:

| Source | What it says |
|---|---|
| Sister web hubs | Command 0x93 is "TrackingMode", shown in the UI as "20K FPS"; LunaFury calls it "20 kHz Tracking Mode" ([Vancer notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)) |
| OpenMouse | Command 0x8B is "Hyper (High-Speed)" mode |
| TechPowerUp | A "Competitive" mode replaces the default "High-Speed" mode, and a separate "20K FPS" mode raises the maximum framerate from about 14,000 to 20,000 fps ([TechPowerUp INCA p.5](https://www.techpowerup.com/review/lamzu-inca/5.html)) |

Which opcode drives which Aurora toggle on 0.0.0.19 is unresolved. A practical way to settle it: write one flag with PawTune, close PawTune, then open Aurora alone and see which toggle changed (INFERRED procedure).

**Notification channel.** On CompX Glorious mice, usage page 0xFFA0 carries input report 4 with DPI-button and link up/down events. The INCA's MI_01 vendor collection is probably the same channel, but this is unconfirmed ([hid.ts notifications](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L250-L274)).

**Licensing.** OpenMouse and its protocol library are AGPL-3.0-or-later ([OpenMouse](https://github.com/OpenMouse-Project/openmouse); [mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol); [package.json](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/package.json)). Reusing its code makes PawTune AGPL, network clause included. Reimplementing from the documented wire facts avoids that. This is not legal advice.

## Firmware patching hinges on a bootloader nobody has seen on an INCA

The strongest prior art is the Glorious result. A **patched application was flashed over USB with no probe and no signature check, read back, booted, and then the official image was restored the same way**. That was done on one retail unit, over the cable only, and the receiver's bootloader was never seen on USB ([Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md); [mouse-firmware-re](https://github.com/0zLloen/mouse-firmware-re)). The INCA shares the CompX configuration framing, the MCU family and a separate DFU PID, so the same path is plausible. Three things are unknown: whether the INCA bootloader accepts unsigned images, what its address map is, and how to enter it. **No LAMZU-specific custom or patched firmware exists publicly**, so the INCA would be the first.

The alternatives fit worse:

| Route | Why it does not fit this user | Source |
|---|---|---|
| ZMK "UFA" on commercial nRF52840 mice | Needs an SWD programmer, erases the chip, and does not work with CompX dongles, so it gives up the 8K receiver | [aroum/ufa](https://github.com/aroum/ufa) |
| Keychron ZGM | Still in early setup | [Keychron/zgm](https://github.com/Keychron/zgm) |
| Nordic nRF Desktop | Reference design reaches only 1 ms over BLE | [nRF Desktop](https://www.nordicsemi.com/Products/Reference-designs/nRF-Desktop) |

**A true backup is not available.** On the Glorious CompX unit, `UICR.APPROTECT` is set to `0xFFFFFF00`, so SWD cannot back up the chip without mass-erasing it ([Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)). Nordic documents that APPROTECT is cleared only by ERASEALL, which wipes flash. On newer nRF52840 silicon the debug port stays locked after reset unless the firmware opens it ([Nordic IN-141](https://infocenter.nordicsemi.com/pdf/in_141_v1.1.pdf?cp=5_0_2_9); [nRF52840 debug interface](https://docs.nordicsemi.com/r/bundle/ps_nrf52840/page/dif.html)). The published bypass, CVE-2020-27211, is a voltage glitch that needs capacitor removal and glitch hardware, and must be repeated after every reboot ([Black Hat EU 2020](https://i.blackhat.com/eu-20/Wednesday/eu-20-LimitedResults-Debug-Resurrection-On-nRF52-Series.pdf); [NVD](https://nvd.nist.gov/vuln/detail/CVE-2020-27211)). The CompX `VerifyByAddress` command reads only the 0x55-XORed staging copy, which may hold the last image flashed rather than the one running. The staging area also overlaps the settings pages, so a flash can wipe settings ([Glorious notes](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)). For this user, "backup" therefore means four things:

1. Archive LAMZU's official packages with SHA-256 hashes.
2. Snapshot every readable setting.
3. Record the mouse and receiver version strings.
4. Only if the bootloader turns out to match: read back the staging region.

None of this is a byte-exact image of the running firmware.

**Recovery is equally thin.** The CompX design survives an interrupted flash because it keeps two copies. But it performs **no image validation**, so a complete but broken image is marked valid and boots, and only a hardware chord can rescue the mouse. No INCA chord is known. The bootloader region is protected from USB writes, but if it is ever corrupted, recovery needs a probe the user does not have. Other brands show both outcomes: Razer Viper 8K owners recovered with a power-up button chord, while others needed an RMA ([Razer Insider Viper 8K](https://insider.razer.com/questions/2320); [Razer DeathAdder V3 Pro](https://insider.razer.com/razer-support-45/my-deathadder-v3-pro-bricked-after-a-falling-firmware-update-89003)). LAMZU's update guides for the Maya X and older models use separate mouse and receiver tools and assume a second mouse ([Maya X update tools](https://lamzu.com/blogs/faq/how-do-i-use-the-maya-x-firmware-update-tools); [Maya tools](https://lamzu.com/pages/maya-tools)). The user has no second mouse. Keyboard navigation, or using the INCA wired while the receiver updates, is the workaround (INFERRED).

**What a patch would target.** On the mouse side:

| Target | Effect |
|---|---|
| Sensor init routine | Turn off the smoothing and downshift registers; change rest-mode timers |
| SPI-read scheduling | Read the sensor just before each radio slot |
| Debounce algorithm | Separate press and release behaviour |
| Button handling | Button reports skip ahead of queued motion |
| Diagnostics | A new report that carries SQUAL |

On the receiver, the target is 8K pacing and buffer depth. Every one of these means disassembling an nRF52840 image with no symbols, and without SWD each experiment is a full flash cycle with brick risk.

PAW3950 register knowledge is partial:

| Item | Status | Source |
|---|---|---|
| Datasheet | NDA-only. Open drivers ship the register logic as closed libraries | [badjeff zmk-paw3950-driver](https://github.com/badjeff/zmk-paw3950-driver) |
| Power-up init table | Public | [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c) |
| Product ID | 0x53 | same |
| CPI registers | 0x47–0x4B | same |
| Lift_Config | Bank 0x18, register 0x7A: 0x00 = 0.7 mm, 0x85 = 1.0 mm, 0x8F = 2.0 mm | [efogdev paw3950.h](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/lib/paw3950/include/paw3950.h) |
| Vendor-library modes | HP, LP, Office, Corded <7k DPI and Corded ≥7k DPI | [badjeff lib header](https://github.com/badjeff/zmk-paw3950-driver/blob/main/lib/paw3950/include/paw3950.h) |
| PAW3395 register map | Ripple control at 0x5A bit 7, angle snap 0x56, rest/downshift timers 0x77–0x7E. A strong but unverified proxy for the 3950, which already moved Lift_Config elsewhere | [ttwards paw3395.h](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.h) |
| Smoothing and downshift registers | Unpublished. XBAB found them by trial and error | [XBAB smoothing](https://xbabtech.com/blog/smoothing/) |

The realistic reverse-engineering path is static analysis of the stock image inside LAMZU's package, diffing its sensor init against the public 123x4 table. One more pattern is worth noting. The "PureSync" project's RAM-only tuning reverts on power cycle and so cannot brick a device ([PureSync](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync)). That is the safest way to apply register tweaks. But the INCA has no command that writes sensor registers, so even RAM-only tuning needs patched firmware first.

**Legal and anti-cheat.**

| Topic | Finding | Source |
|---|---|---|
| EU law | Decompilation is allowed where indispensable for interoperability, within strict limits | [Directive 2009/24/EC Art. 6](https://www.legislation.gov.uk/eudr/2009/24/article/6); [2025 non-paper](https://interoperable-europe.ec.europa.eu/sites/default/files/discussion/attachment/2025-05/Non-paper%20PES%202025-05-09%20on%20updating%20Directive%202009-24-EC%20v01.pdf) |
| US DMCA §1201(f) | Text not retrieved | — |
| LAMZU warranty | Terms not retrieved | — |
| FACEIT | Judges in-game behaviour and blocks vulnerable drivers; does not target mouse firmware | [FACEIT HID FAQ](https://support.faceit.com/hc/en-us/articles/28929483475612-Human-Input-Detection-FAQ); [FACEIT blocked drivers](https://support.faceit.com/hc/en-us/articles/360014237259--Forbidden-driver-error-message-and-blocked-drivers) |
| Firmware-ban claims | Vendor speculation only | [Attack Shark](https://attackshark.com/blogs/knowledges/budget-firmware-false-positives-anti-cheat-bans) |

Keeping USB descriptors byte-identical and adding no host filter driver or input injection keeps exposure lowest (INFERRED).

## Most competitor advantages are hidden sensor registers or newer silicon

**PixArt Motion Sync** is the best-measured technology, and its cost scales with the polling interval. Finalmouse's XLAT database on an UltralightX gives motion latency with it off versus on ([XLAT database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database)):

| Polling | Off | On | Added cost | Share of one interval |
|---|---|---|---|---|
| 500 Hz | 1258 µs | 3122 µs | 1864 µs | 0.93 |
| 1 kHz | 836 µs | 1475 µs | 639 µs | 0.64 |
| 2 kHz | 677 µs | 1006 µs | 329 µs | 0.66 |
| 4 kHz | 479 µs | 668 µs | 189 µs | 0.76 |

So **Motion Sync costs about 0.64–0.93 of a polling interval**, more than the popular "half an interval" model ([Attack Shark model](https://attackshark.com/blogs/knowledges/motion-sync-8k-polling-input-lag-impact); [GearTP](https://geartp.com/motion-sync-mouse-explained/)). At 8 kHz it shrinks toward zero: TechPowerUp data put it at 0 ms on the PAW3950 Scyrox V8 ([geargeeksgaming](https://geargeeksgaming.com/mice/motion-sync/); [TechPowerUp Scyrox V8](https://www.techpowerup.com/review/scyrox-v8/5.html)) and reported "no effect at 8000 Hz" on the LAMZU Maya ([TechPowerUp Maya p.8](https://www.techpowerup.com/review/lamzu-maya/8.html)). The INCA extracts disagree with each other, at about 0.5 ms versus 0.1 ms ([TechPowerUp INCA p.6](https://www.techpowerup.com/review/lamzu-inca/6.html)). Motion Sync is already a LAMZU toggle, so PawTune's job is to measure it, not rebuild it. XBAB argues the Motion Sync register re-times the sensor's output, not when the SPI read happens ([XBAB firmware](https://xbabtech.com/blog/firmware/)). PixArt patents describe the frame-rate versus poll mismatch it addresses ([US11385069](https://patents.google.com/patent/US11385069); [US11962898 at Justia](https://patents.justia.com/patent/11962898)).

**XBAB/tekkusai SensorLock** controls when the PAW3950/PAW3955 captures each frame, so that the frame lands just before the USB poll. Vendor claims, none independently verified ([XBAB SensorLock](https://xbabtech.com/blog/sensorlock/); [XBAB on X](https://x.com/xbabtech/status/2107622164539306331); [tekkusai on X](https://x.com/tekkusai/status/2119858766858293305)):

| Claim | Figure |
|---|---|
| Frame-to-poll age, wired XA25 | **37 µs** |
| Frame-to-poll age, wireless Kunai | About 80 µs |
| Advantage over Razer Frame Sync | 163 µs |
| Interaction with Motion Sync | Mutually exclusive |
| XA25 extras | Ships with smoothing and DPI downshift disabled; "firmware overhead under 3 μs" ([XBAB on X](https://x.com/xbabtech/status/2093005598334046218?lang=en)) |

The frame-timing method is unpublished. Reproducing it on the INCA would need three things: custom nRF52840 firmware, custom receiver firmware that relays poll timing, and the secret method. **That puts SensorLock in reverse-engineering territory.** It runs on the same sensor family, so it is plausible but not proven. **Razer Frame Sync** is built into Razer's own Focus Pro Gen-3 sensor, and TechPowerUp still noted wireless polling instability on the Viper V4 Pro ([TechPowerUp Viper V4 Pro](https://www.techpowerup.com/review/razer-viper-v4-pro/5.html)). It cannot be ported to the INCA.

**"PureSync" is not a WLMouse technology.** It is a four-star third-party repository with binary-only firmware for the Beast X V2. That mouse uses an nRF54LM20 and VID 0x36A7. The repository publishes no measurements. Its "450 ms to 6.25 ms" set-down smoothing claim echoes XBAB's public finding ([PureSync](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync); [release v1.0.1](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync/releases/tag/v1.0.1)). WLMouse's real advantage is silicon. The Beast X V2 runs an nRF54LM20, and the HUAN an nRF54H20 with native 8000 Hz both wired and wireless ([WLMOUSE on X](https://x.com/wlmouseofficial/status/2099468216611565988); [WLMouse HUAN](https://www.wlmouse.com/products/huan)). That is a hardware change for the INCA.

The other makers fit the same pattern:

| Maker or tech | What it is | On the INCA | Source |
|---|---|---|---|
| Finalmouse XLAT | Open electrical click tester plus published database | Reusable tool, but needs soldering | [XLAT](https://github.com/teamfinalmouse/xlat) |
| Finalmouse UltralightX | PAW3395 + nRF52840 with an 8K receiver | Precedent that the INCA's architecture can reach 8K | [TechPowerUp UltralightX](https://www.techpowerup.com/review/finalmouse-ultralightx/5.html) |
| ATK HUB | Motion Sync, ripple, straight-line and Basic/Shard/MAX sensor modes. These are sensor-register flags, decoded byte for byte | Same class as LAMZU's toggles | [OpenMouse PR #115](https://github.com/OpenMouse-Project/mouse-protocol/pull/115) |
| ATK NearLink | Different radio | Impossible | [VopTronics](https://www.voptronics.com/atk-blazing-sky-x1-ultimate-nearlink.html) |
| MCHOSE "Extreme Mode" | Corded mode at maximum framerate, the same idea as LAMZU Competitive | Already a LAMZU toggle | [TechPowerUp MCHOSE A7 V2 Ultra](https://www.techpowerup.com/review/mchose-a7-v2-ultra/5.html) |
| Endgame Gear | Shipped XBAB's PAW3950 smoothing and downshift toggles | Firmware territory | [XBAB on X](https://x.com/xbabtech/status/2094719380731101578) |
| Zaunkoenig M2K | Latch debounce. Delaying sensor and switch polling cut "a few tens of microseconds" | Firmware territory | [TechPowerUp M2K](https://www.techpowerup.com/review/zaunkoenig-m2k/6.html); [M2K releases](https://github.com/zaunkoenig-firmware/m2k-firmware/releases) |
| Razer 8K click | XLAT on a Viper Mini SE: 368 µs click rose to 481 µs when motion was in flight, "worse due to buffering in 8K mode". One firmware revision cut the with-motion figure from 1067 µs | Proves button reports should skip ahead of queued motion. Firmware territory | [XLAT database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database) |
| Hall, TMR and inductive switches; rapid trigger; haptics | New switch hardware | Hardware change | [PC Gamer Superstrike](https://www.pcgamer.com/hardware/gaming-mice/logitech-g-pro-x2-superstrike-review/); [KitGuru](https://www.kitguru.net/peripherals/carlosribeiro/logitech-g-pro-x2-superstrike-review-three-months-later/) |

**The 8K radio constraint explains the INCA's measured 8K penalty.** Community reports on Nordic DevZone say 8 kHz over Nordic ESB needs the nRF54's 4 Mbps unacknowledged mode, and that "4kHz is the highest you can go if acknowledged messages are required" ([Nordic DevZone](https://devzone.nordicsemi.com/f/nordic-q-a/129092/can-caf-aem-handle-8-khz-usb-hid-on-nrf54lm20a/571168)). The nRF52840 has no 4 Mbps mode. The INCA probably sends several samples per radio packet and the receiver re-paces them onto 125 µs USB microframes (INFERRED, unverified). That fits TechPowerUp's finding:

| Polling (wireless, Competitive on, Motion Sync off) | Lead over the Logitech G403 reference |
|---|---|
| 2–4 kHz | About 0.9 ms |
| 8 kHz | About 0.6 ms, "likely due to a larger buffer to prevent missed polls" |

So **8K cost about 0.3 ms of motion delay** compared with 2–4K, and the reviewer recommended 2000–4000 Hz ([TechPowerUp INCA p.6](https://www.techpowerup.com/review/lamzu-inca/6.html); [p.8](https://www.techpowerup.com/review/lamzu-inca/8.html)). Fixing that is receiver-firmware work, the riskiest target on the device.

## Feasibility matrix: 14 of 27 required features need no firmware

**Primary labels:**

| Label | Meaning |
|---|---|
| Already supported | The INCA's stock firmware already provides the setting or capability. PawTune exposes and measures it |
| Implementable through configuration | PawTune can build it with existing protocol commands and standard Windows APIs, without touching firmware |
| Requires custom firmware modification | Needs patched mouse or receiver firmware |
| Requires reverse engineering | Needs knowledge nobody has published |
| Requires hardware modification | Needs different silicon or switches |
| Currently unverified or impossible | Not yet known to work, or ruled out |

**Evidence levels:**

| Level | Meaning |
|---|---|
| CONFIRMED | Primary source, code, or a byte-level INCA capture (firmware 0.0.0.18, one community unit) |
| REPORTED | Reviewer, vendor or community claim, often read through search extracts |
| INFERRED | Reasoning from cited facts |

The 14 are the six "Already supported" and eight "Implementable through configuration" rows among items 1–27. Items 28–30 are extras.

| # | Feature | Classification: primary (secondary) | Evidence | What PawTune can do without firmware | Expected performance impact | Risk |
|---|---|---|---|---|---|---|
| 1 | SensorLock-style frame sync | **Requires reverse engineering** (Requires custom firmware modification, mouse and receiver) | REPORTED: vendor claims, method unpublished, no independent test | Nothing beyond measuring delivery regularity | Vendor claims 37 µs wired / ~80 µs wireless frame-to-poll age; at most one frame period (~50–125 µs) less latency plus lower variance (INFERRED) | Very high: secret sensor method, receiver must relay poll timing, battery cost, no backup. Gains unmeasurable with the user's tools |
| 2 | Motion Sync | **Already supported** | CONFIRMED read handler 0x89 on INCA; REPORTED effect (XLAT, TechPowerUp) | Read, write and verify 0x89/0x09; A/B its effect on interval regularity | +0.64–0.93 of an interval at 0.5–4 kHz on other mice; ~0–0.2 ms at 8 kHz. Off is best for latency | Low. INCA write unverified |
| 3 | Smoothing / ripple control | **Already supported** (ripple toggle) | CONFIRMED read handler 0x8A; REPORTED function | Toggle and verify; measure stationary noise and the hard-stop tail at high CPI | In-sensor high-CPI filter trades jitter for delay. TechPowerUp saw no smoothing kinks on the INCA. Unmeasured on the PAW3950 | Low |
| 4 | Sensor framerate / "20K FPS" / Competitive and Hyper modes | **Already supported** (Currently unverified: opcode-to-mode mapping and presence on 0.0.0.19) | CONFIRMED read handlers 0x8B and 0x93; REPORTED effects (TechPowerUp, on 0.0.0.16) | Toggle and verify. Use battery drain (0x83) and stationary noise as crude proof a mode took effect. Arbitrary framerate values are not possible | Competitive: lead of "slightly more than 0.5 ms" over the G403. 20K FPS: maximum framerate ~14k → 20k fps, more jitter, shorter battery life | Low–medium: 0.0.0.16, the first 20K FPS build, was pulled after user reports |
| 5 | PAW3950 hidden smoothing and slow-speed DPI downshift | **Requires reverse engineering** (Requires custom firmware modification) | REPORTED (XBAB; Endgame Gear shipped toggles). Conflicts with TechPowerUp's "no smoothing" | Detect only: hard-stop and set-down tail tests at 8K, low-speed CPI deviation | Per XBAB, stock adds 2 frames above 5000 DPI and 16 frames for ~450 ms after set-down. 16 frames is about 0.8–1.1 ms at 14–20k fps (INFERRED) | High: registers unpublished, NDA datasheet, patch with no backup |
| 6 | Lift-off distance | **Already supported**: 0.7/1/2 mm (Requires reverse engineering for other or asymmetric values) | CONFIRMED: vendor table, INCA reads 1 mm; sensor register in public code | Write and verify; shim-stack LOD test | No latency effect; affects tracking when lifting | Low. The 0.7 mm code 0x87 is untested on the INCA |
| 7 | Surface-specific settings / profiles | **Implementable through configuration**: host-side profiles of LOD, DPI, ripple and modes (Requires reverse engineering for true surface tuning such as exposure or a "glass mode") | INFERRED from the CONFIRMED read set; on-device profile switching seen only on LunaFury | Store per-surface snapshots, apply and verify; measure stationary noise and CPI deviation per surface | Convenience and the right LOD per surface; no latency gain | Low. Write only to the active profile; flash wear from frequent switching is unknown |
| 8 | Advanced PAW3950 register configuration | **Requires reverse engineering** (Requires custom firmware modification) | CONFIRMED absence of any passthrough in public CompX code; REPORTED NDA status | None | Enables items 5, 11, 15, 17 and 19 | High: wrong writes could leave the sensor misconfigured. RAM-only writes are the safe pattern but still need patched firmware |
| 9 | USB polling consistency | **Implementable through configuration**: rate choice plus host environment (Requires reverse engineering for receiver pacing) | CONFIRMED rate codes; REPORTED: TechPowerUp says 2–4 kHz was stable, GamingTalk calls ≥4 kHz "a bit unstable" | Set and verify 500–8000 Hz; interval histograms in 125 µs bins; check the receiver's USB speed, xHCI port, foreground state and USB 3 neighbours | TechPowerUp recommends 2–4 kHz on the INCA. Above 1 kHz the host is often the limit | Low |
| 10 | Wireless receiver timing | **Requires reverse engineering** (Requires custom firmware modification, receiver) | INFERRED (receiver chips unknown); REPORTED "larger buffer" (TechPowerUp) | Measure only; prefer 2–4 kHz if the penalty reproduces | Could recover the ~0.3 ms 8K penalty TechPowerUp measured | Very high: unidentified dual-chip receiver, bootloader never seen on USB, a bricked receiver ends 8K, sister receivers have RF-ID-rewrite commands |
| 11 | Sensor-to-MCU sync (SPI read just before the radio slot) | **Requires custom firmware modification** (Requires reverse engineering) | INFERRED; REPORTED Zaunkoenig precedent | None. Motion Sync is the only exposed sync | Tens of µs | High |
| 12 | Click processing latency | **Requires custom firmware modification**: button reports skip ahead of buffered motion at 8K (Currently unverified: unmeasurable software-only) | REPORTED: INCA 0.4 ms wireless at minimum debounce (TechPowerUp); Razer +113 µs with motion (XLAT) | Set debounce to 0 ms; check whether button changes share reports with motion and in what order | INCA is already ~0.4 ms. Remaining headroom is ~0.1 ms-scale (INFERRED) | High, and gains cannot be verified without XLAT-class hardware |
| 13 | Debounce (press) | **Already supported**: 0–15 ms | CONFIRMED INCA read = 0 ms; REPORTED range (TechPowerUp) | Write and verify; rapid-tap chatter test | Optical main switches make 0 ms safe; ~0.4 ms click at minimum (TechPowerUp) | Low. Unknown whether the same value covers the mechanical side buttons, which could chatter at 0 ms |
| 14 | Release debounce | **Currently unverified or impossible** (Implementable through configuration if the INCA answers LunaFury's 0x92; otherwise Requires custom firmware modification) | REPORTED: 0x92 has two timing fields on sister firmware | Read-probe 0x92 (unsupported → 0xA2); measure the shortest press→release interval | Affects tap and spray timing; size unknown | Low to probe by reading; medium to write an unverified 19-byte layout |
| 15 | Idle wake-up latency | **Implementable through configuration**: sleep timer 10 s–30 min, plus Competitive mode (Requires custom firmware modification for sensor rest timers and radio resync) | CONFIRMED sleep read = 60 s; no credible wake measurements exist anywhere | Lengthen the sleep timer; compare the first report after idle with later ones (relative only) | Unknown. Vendor blogs claim 5–20 ms without data | Low (battery cost) |
| 16 | Wireless packet consistency | **Requires reverse engineering**: radio protocol and buffering (Implementable through configuration for measurement, receiver placement and rate) | REPORTED: TechPowerUp saw no periodic off-period polls, but outliers; Intel measured USB 3 raising the 2.4 GHz noise floor ~20 dB. INFERRED packet aggregation | Missed-slot and stall statistics; guided A/B of receiver placement, USB 2.0 extension cable, distance from USB 3 devices | Placement can remove interference-driven drops; protocol changes unknown | Low for measuring; very high for firmware |
| 17 | Stationary jitter filtering | **Requires custom firmware modification**: on-device filter (Implementable through configuration for diagnosing it and choosing LOD, CPI and ripple) | INFERRED; REPORTED that later firmware reduced high-CPI jitter | 60 s still capture; counts-per-minute histogram per surface | Mostly a high-CPI issue. A deadzone filter would delay micro-movements | Medium. A host-side filter driver would add anti-cheat and driver-signing risk |
| 18 | High-frequency smoothing filter | **Requires custom firmware modification** for a custom filter; ripple control is the existing in-sensor version | INFERRED | Use the ripple toggle; add no host filtering | Adds delay by design, against the user's goal | Medium. Not recommended |
| 19 | Tracking diagnostics | **Implementable through configuration**: host analysis of Raw Input (Requires custom firmware modification for SQUAL, shutter or raw frames) | CONFIRMED SQUAL is burst byte 6 in driver code; no stock command exposes it | CPI deviation, stationary noise, angle-snap share, zero-delta share, counts per report, hard-stop decay, malfunction swipes | Diagnostic only | Low on the host; medium for a patch that adds a SQUAL report |
| 20 | Device detection | **Implementable through configuration** | CONFIRMED 0x0009 and 0x0010 on hardware; REPORTED 0x000F, 0x000A and 0x0002 from the vendor table | Enumerate VID 0x37B0; pick MI_02 by usage 0xFFFF/0x0000 and the 65-byte feature length; flag bootloader PIDs and never send them config; detect Full-Speed vs High-Speed enumeration | None | Low |
| 21 | Firmware version detection | **Already supported** | CONFIRMED 0x81 on mouse (target 0x02) and receiver (target 0x00) | Read both; expect `00 00 00 13` on 0.0.0.19 (INFERRED); block writes on unknown versions | None | Low |
| 22 | Config management | **Implementable through configuration** | CONFIRMED reads; REPORTED writes (Vancer through the 8K receiver) | Snapshot → write active profile → read back → diff → export/import | None directly; makes A/B tests safe | Low–medium. Use an opcode allow-list; INCA writes still unproven |
| 23 | Firmware backup | **Currently unverified or impossible** (Implementable through configuration: archive official packages plus a settings snapshot) | CONFIRMED Nordic APPROTECT semantics; REPORTED APPROTECT on a sister CompX unit; INCA state unknown | Hash and archive LAMZU packages, record versions, snapshot settings | None | High if anyone mistakes the archive for a real backup |
| 24 | Stock restore | **Implementable through configuration** for settings (Already supported: re-flash the official image with LAMZU's updater) | CONFIRMED official updater and warning; INFERRED snapshot approach; no factory-reset opcode known | Restore the user's own pre-change snapshot, not assumed defaults; hand firmware restore to LAMZU's tool | None | Low for settings; medium for firmware (no INCA recovery chord known) |
| 25 | Post-change verification | **Implementable through configuration** | CONFIRMED write-then-read pattern; Vancer read-back and power-cycle persistence | Read back every write, then run a behavioural A/B benchmark | None | Low. Read-back proves storage, not effect; validate each read opcode |
| 26 | Firmware update / flashing | **Requires reverse engineering**: the INCA DFU protocol (Already supported for official images through LAMZU's updater) | REPORTED: vendor-table PIDs; Glorious CompX bootloader on one unit | Launch LAMZU's official updater; statically analyse the packages | Only enables other items | Very high: no probe, unknown chord, the documented CompX bootloader does no image validation, and the receiver is even less known |
| 27 | 8K wired | **Requires hardware modification**: a High-Speed USB MCU such as an nRF54LM20 or nRF54H20. Effectively impossible | CONFIRMED: nRF52840 Full-Speed USB, 1 ms Full-Speed frames, manual says wired 1K; REPORTED MCU identity | None; use the 8K receiver | — | n/a |
| 28 | 8K wireless polling selection (extra) | **Already supported** | CONFIRMED: vendor table and capture (0x40 = 4000 Hz) | Set and verify 500–8000 Hz with the receiver's code family | On 0.0.0.16, 8K had ~0.3 ms more motion delay than 2–4K | Low; battery |
| 29 | Angle snapping / separate X/Y DPI (extra) | **Already supported** (X/Y write opcode unknown) | CONFIRMED reads | Keep angle snapping off; set X/Y through the DPI stage table | Off preserves raw tracking | Low |
| 30 | LunaFury extras: angle tune 0x94, lightning trigger 0x98, wheel guard 0x99 (extra) | **Currently unverified or impossible** | REPORTED on sister firmware | Read-probe only | Unknown | Low to read |

## Software-only benchmarks measure delivery, not latency

Windows gives a user-mode app no device timestamp. Raw Input structures carry none, so tools such as MouseTester stamp each report with `QueryPerformanceCounter` when the `WM_INPUT` message is handled ([MouseTester RawMouse.cs](https://github.com/microe1/MouseTester/blob/master/MouseTester/MouseTester/RawMouse.cs); [valleyofdoom fork](https://github.com/valleyofdoom/MouseTester)). That stamp includes xHCI interrupt moderation, ISR/DPC scheduling and message-queue delay. TechPowerUp reports moderation at about 50 µs on Windows 8 and later, and notes that above 1000 Hz polling performance "is a function of one's system, not the mouse" ([TechPowerUp Darmoshark M5](https://techpowerup.com/review/darmoshark-m5/6.html); [TechPowerUp EVGA X17](https://techpowerup.com/review/evga-x17/6.html)). `GetRawInputBuffer` drains reports in batches, which SDL found essential at 8K ([GetRawInputBuffer](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getrawinputbuffer); [Using Raw Input](https://learn.microsoft.com/en-au/windows/win32/inputdev/using-raw-input); [libsdl](https://discourse.libsdl.org/t/sdl-use-getrawinputbuffer-instead-processing-raw-input-one-at-a-time/48106)). Batching collapses timestamps, so a perfect device can still produce a two-peaked interval histogram (INFERRED). Message timestamps are millisecond-granular and do not record when the device reported ([The Old New Thing](https://devblogs.microsoft.com/oldnewthing/20130927-00/?p=3103)).

The robust headline metric is therefore **count-based**: reports per second during steady motion. Interval percentiles are a secondary, host-measured metric. An optional elevated ETW helper can record kernel timestamps from the USBXHCI, UCX and USBHUB3 providers ([USB event trace](https://learn.microsoft.com/en-ie/windows-hardware/drivers/usbcon/how-to-capture-a-usb-event-trace); [USB ETW overview](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/usb-event-tracing-for-windows); [Microsoft USB blog](https://techcommunity.microsoft.com/blog/microsoftusbblog/capturing-usb-debug-traces/270840); [Xperf viewing](https://learn.microsoft.com/en-ie/windows-hardware/drivers/usbcon/viewing-a-usb-event-trace-in-xperf); [Xperf and Netmon](https://learn.microsoft.com/en-au/WINDOWS-HARDWARE/DRIVERS/usbcon/analyzing-usb-performance-issues-by-using-xperf-and-netmon)). Which event fields carry per-transfer completion times at 8 kHz is unverified.

**Windows 11 also throttles background listeners.** Since KB5028185 (July 2023), Windows 11 throttles and coalesces raw mouse input sent to background listeners ([TechPowerUp news](https://www.techpowerup.com/311178/windows-11-update-fixes-stuttering-problems-for-high-polling-rate-gaming-mice); [PC Gamer](https://www.pcgamer.com/julys-windows-11-update-could-be-the-solution-to-your-game-stuttering-woes); [HotHardware](https://hothardware.com/news/win11-update-fixes_game-stutters); [Blur Busters](https://forums.blurbusters.com/viewtopic.php?p=94890)). Three consequences for PawTune:

1. Record only in a focused foreground window, and invalidate any run that loses focus.
2. Register Raw Input only while a benchmark window is open, never as a tray listener.
3. Keep the configuration channel silent during captures, because configuration traffic shares the radio link with motion reports (INFERRED).

Browser polling testers are unreliable at 8 kHz ([Blur Busters](https://forums.blurbusters.com/viewtopic.php?p=58793); [dev.to](https://dev.to/umairaalam/what-browser-mouse-polling-rate-tests-actually-measure-4nei)).

**The protocol below is standard statistics applied to this case** (INFERRED unless cited). Each condition gets at least three 10-second steady-motion captures, about 80,000 intervals each at 8 kHz. Per run, PawTune reports:

| Metric | Definition |
|---|---|
| Report rate | Count of reports ÷ time |
| Interval percentiles | p50, p90, p99, p99.9 and max |
| Slot classes | Share of intervals at 1×, 2× and ≥3× the nominal 125 µs |
| Missed-slot rate | Sum of (k−1) over all intervals of k× nominal |
| Stalls | Count of gaps over 1 ms |
| Zero-delta share | Fraction of reports with no motion |

Run an A/A baseline first, interleave conditions A-B-A-B, bootstrap confidence intervals over whole runs or blocks, and never trim outliers silently. Micro-benchmarks vary a lot between Windows machines, which supports measuring per machine rather than prescribing fixed tweaks ([PC-Tuning research](https://github.com/valleyofdoom/PC-Tuning/blob/main/docs/research.md)).

**Tracking tests need only the user's hand and household props:**

| Test | Method |
|---|---|
| Stationary noise | 60 s untouched |
| CPI deviation | Repeated slides along a ruler of known length |
| Angle-snap share | Slow freehand diagonal and near-horizontal strokes |
| Counts per report vs speed | Distribution of motion per report |
| Malfunction | Fast swipes, looking for spin-outs |
| LOD | Paper, card and CD shims |
| Smoothing tail | Flick, then hard stop |

The hard-stop test is the one proxy for the PAW3950 smoothing question. A 16-frame smoothing tail lasts about 0.8–1.1 ms, which is roughly 6–9 trailing reports at 8K. That should show up as counts decaying after the physical stop, but only as a screening result (INFERRED). Software-only click checks are limited to four things: the shortest press→release interval the firmware reports, chatter, whether button changes share reports with motion, and report ordering.

The user's three constraints decide what stays out of reach:

| Quantity | Why it cannot be measured on this setup | What would unlock it |
|---|---|---|
| Click latency (actuation → USB report); effect of debounce algorithm or release debounce | Software-only choice: no reference for when the switch closed | XLAT on an STM32F746G-DISCO with two soldered wires; its High-Speed/8K support is undocumented ([XLAT](https://github.com/teamfinalmouse/xlat)) |
| Motion latency, absolute or relative: TechPowerUp's ~0.3 ms 8K penalty, Motion Sync cost, Competitive and 20K FPS gains, smoothing delay | No second mouse, so TechPowerUp-style dual-mouse timing is impossible; no motion rig | A reference mouse moved together with the INCA, or a motorised sled with a photodiode |
| Absolute idle wake-up latency | The host never sees when movement or the click began | Same rigs as above |
| Sensor SPI timing jitter | Internal to the mouse | Logic analyser (debug hardware) |
| Radio packet behaviour (aggregation, retransmits) | Invisible to Windows | Radio sniffer, as in [mouse-firmware-re](https://github.com/0zLloen/mouse-firmware-re) |
| True USB arrival times at 125 µs | User-mode stamps include the host stack; ETW is only partial | Hardware High-Speed USB analyser |
| Byte-exact firmware backup; recovery from a corrupted bootloader | APPROTECT plus no SWD probe | SWD probe, and even then APPROTECT forces an erase |

Two crude software proxies help confirm that a mode write actually took effect. One is battery drain read through 0x83: TechPowerUp measured 10 % per 4 h at 1 kHz with 20K FPS enabled ([TechPowerUp INCA p.7](https://www.techpowerup.com/review/lamzu-inca/7.html)), against RTINGS' rough 20 h estimate ([RTINGS INCA](https://www.rtings.com/mouse/reviews/lamzu/inca)). The other is a rise in stationary noise, which TechPowerUp associates with 20K FPS. Any claim that a firmware or debounce change improved click or motion latency must be labelled **unverified** on this setup. Professional numbers come from instruments the user does not have: TechPowerUp uses NVIDIA LDAT ([TechPowerUp Glorious Series 2 Pro](https://techpowerup.com/review/glorious-series-2-pro-wireless/5.html)), and RTINGS uses USB protocol analysers ([RTINGS changelog 1.5.1](https://www.rtings.com/mouse/tests/changelogs/1-5-1)).

## Six blockers stand between PawTune and measurable gains

Six blockers decide what PawTune can deliver:

1. **INCA writes have never been captured** in any public source. This blocks the first release.
2. **Software-only measurement cannot see latency**, so firmware latency work cannot be validated.
3. **The INCA bootloader protocol is unknown.**
4. **A byte-exact backup is effectively impossible** without a probe.
5. **The receiver's chips are unidentified.**
6. **The PAW3950 registers that matter are NDA-only or unpublished.**

Smaller risks and their mitigations:

| Risk | Severity | Basis | Mitigation |
|---|---|---|---|
| A low page-0 write enters the bootloader (0xB0), RF test mode (0xA0), or a receiver command 0x0A unpairs the mouse | High | REPORTED on Glorious CompX | Hard opcode allow-list; read-probe only; never send page-0 command 0x00 except a known polling write |
| Firmware 0.0.0.19 behaves differently from the 0.0.0.18 capture | Medium | INFERRED | Version gate; re-capture all reads on the user's unit before any write |
| First INCA write is unverified | High | CONFIRMED gap | Milestone 1: toggle angle snapping and restore it over both cable and receiver; confirm it survives a power cycle |
| Hyper / Competitive / 20K FPS mapping is wrong | Medium | Conflicting sources | Determine the mapping through the Aurora UI before exposing labels |
| 20K FPS instability | Medium | REPORTED (0.0.0.16 pulled) | Default off; A/B with stationary noise |
| Receiver relay returns stale or dropped replies | Medium | REPORTED on Glorious | Serialise requests, echo-check, retry with backoff |
| Benchmark corrupted by background throttling or config traffic | Medium | REPORTED / INFERRED | Foreground-only capture; config channel silent during runs |
| A flash bricks the mouse or receiver | Critical | REPORTED / INFERRED | No flashing until three gates pass: a stock re-flash proven end to end, the INCA recovery chord found, and packages statically analysed. Receiver last, if ever |
| LAMZU's update flow assumes a second mouse | Medium | CONFIRMED for older models | Keyboard navigation; use the INCA wired during the receiver update (INFERRED) |
| AGPL obligations from reusing OpenMouse | Medium | CONFIRMED licence | Clean-room reimplementation, or accept AGPL |
| Warranty or legal exposure | Medium | Warranty text not retrieved | Never open the device; distribute binary diffs applied locally, not modified LAMZU images |
| Anti-cheat | Low–medium | REPORTED | Identical descriptors; no filter driver, input injection or background listener |
| Chatter on mechanical side buttons at 0 ms debounce | Low | INFERRED | Rapid-tap chatter test after each debounce change |

## Confirmed facts versus working assumptions

| Statement | Status | Basis |
|---|---|---|
| The INCA enumerates as 37B0:0009 wired and 37B0:0010 on the 8K receiver | CONFIRMED | Hardware capture plus the user's own report |
| The config channel is MI_02 (0xFFFF/0x0000), feature report 0, 65-byte buffer, 6-byte header, no checksum | CONFIRMED | Hardware capture; codec source |
| Read handlers exist for every setting in the command table, including 0x8B and 0x93 | CONFIRMED (fw 0.0.0.18, one unit) | Hardware capture |
| The receiver relays target 0x02 to the mouse and answers its own firmware query at target 0x00 | CONFIRMED | Hardware capture |
| Wired polling uses the 125–1000 Hz code family; the receiver uses 500–8000 Hz | CONFIRMED | Vendor table plus capture |
| nRF52840 and nRF52820 USB is Full-Speed only; 8 kHz requires High-Speed | CONFIRMED | Nordic and USB documentation |
| APPROTECT blocks SWD readout and is cleared only by erasing flash | CONFIRMED | Nordic documentation |
| Windows opens mouse TLCs exclusively; HidD_SetFeature works on other TLCs | CONFIRMED (primary Microsoft docs, read through search extracts) | Microsoft Learn |
| OpenMouse is AGPL-3.0-or-later | CONFIRMED | Repository |
| Motion Sync costs 0.64–0.93 of an interval at ≤4 kHz on an UltralightX | CONFIRMED (manufacturer-run, other mouse) | XLAT database |
| PAW3950 Product ID 0x53; Lift_Config at bank 0x18 register 0x7A; SQUAL is burst byte 6 | CONFIRMED | Open driver code |
| The INCA MCU is an nRF52840 | REPORTED (three agreeing sources, no photo) | TechPowerUp, Amazon, device.report |
| Optical Omron D2FP-FN2 main switches, TTC side switches and encoder, 250 mAh battery | REPORTED | TechPowerUp teardown text |
| 8K adds ~0.3 ms motion delay vs 2–4K; 0.4 ms click at minimum debounce; Competitive gives "slightly more than 0.5 ms" lead; 20K FPS raises max fps from ~14k to 20k | REPORTED (search extracts, fw 0.0.0.16) | TechPowerUp |
| Mouse and receiver DFU PIDs are 0x000A and 0x0002 | REPORTED (vendor table, never seen on USB) | Capture author |
| The CompX resident bootloader accepts unsigned patched images and has a recovery chord | REPORTED (one Glorious unit) | OpenMouse Glorious notes |
| Writes work through an 8K receiver and persist | REPORTED for the INCA; CONFIRMED on the sister Vancer Akitsu | OpenMouse Vancer notes |
| The stock PAW3950 smooths 2 frames above 5000 DPI and 16 frames after set-down, plus slow-speed downshift | REPORTED (vendor) | XBAB |
| SensorLock: 37 µs / 80 µs; 163 µs better than Frame Sync | REPORTED (vendor, unverified) | XBAB, tekkusai |
| The INCA receiver contains a second High-Speed USB chip | INFERRED | nRF52820 Full-Speed limit plus measured 8 kHz |
| The 8K penalty comes from radio-packet aggregation and receiver re-pacing | INFERRED | ESB data-rate limits plus TechPowerUp's buffer remark |
| 0.0.0.19 reads back as `00 00 00 13` | INFERRED | Version-byte pattern |
| Write opcode = read opcode with bit 7 cleared | INFERRED (holds for every known pair) | Command tables |
| The INCA bootloader is a CompX variant | INFERRED, with counter-evidence (`IsCompx: 0`) | Shared framing and MCU |
| No byte-exact INCA backup is possible without a probe | INFERRED | APPROTECT on a sister unit; INCA's own state unknown |
| Config traffic during capture perturbs 8K timing | INFERRED | Shared radio link |
| Opcode 0x93 = 20K FPS and 0x8B = Competitive/High-Speed toggle | UNRESOLVED | Conflicting labels |

## Seventeen unreachable hosts leave key numbers unverified

Plan mode blocked all downloads, so neither LAMZU firmware package was retrieved, hashed or inspected. The only SHA-256 values recorded are for streamed OpenMouse source files. The OpenMouse sources are pinned at mouse-protocol `69cc6b9d3476b5c5914bbe3df3c4b4162640a303`, openmouse `6891b93bf355a0c28b7953324bc79134ed94cd83` and mouse-firmware-re `814bb58c3e0c0fd19ede39fafbcdaa9e3743a476`.

| Host | What it holds | What must be re-verified |
|---|---|---|
| techpowerup.com | INCA review pp.4–8; Maya, Maya X, Scyrox, Pulsar, Darmoshark and Viper reviews; Windows 11 KB news | Exact INCA figures and firmware tested. Extracts conflict on: Motion Sync cost at 8K (0.5 vs 0.1 ms); default-mode lead at 1600 CPI (0 vs ~0.5 ms); 2–4 kHz stability ("flawless" vs "occasional elevated variance"). Teardown chip markings |
| lamzu.com (plus the Aurora host lamzu.net, not reached) | Firmware archives, Aurora bundle, FAQ pages, update guides, warranty | Package format, signature, encryption and SHA-256; full INCA command list; updater and bootloader packets; warranty terms |
| fccid.io | 2A8LL-8KDONGLE internal photos | Receiver chip identity; whether the filing covers the INCA receiver; the INCA mouse's FCC ID |
| xbabtech.com | Smoothing, SensorLock and firmware articles | Exact figures and mechanism wording |
| rtings.com | INCA review, sensor-latency method (ms values paywalled) | Click and sensor latency values; battery estimate |
| devzone.nordicsemi.com | 8 kHz ESB thread | The 4 Mbps unacknowledged and ~4 kHz acknowledged limits |
| patents.google.com | US11385069, US9342158 | Claims about Motion Sync and frame timing |
| pixart.com, epsglobal.com, LCSC/szlcsc, payda.krakow.pl | PAW3950 spec listing, PAW3395 datasheet mirror | 50 G vs 70 G rating; datasheet mode sections |
| hackaday.com, 8051enthusiast.github.io, en.akkogear.com | Firmware-hacking prior art | Details of earlier mouse firmware hacks |
| www.law.cornell.edu | US DMCA §1201(f) | Statute text |
| godotengine.org, ph3at.github.io | Godot high-polling-rate fix | Per-message cost claims |
| GitHub REST and code-search API (403); zaunkoenig-firmware releases (timed out) | Repository trees, code search for `37b0`; M2K release notes | Other INCA tools; OpenMouse capture folders; contents of Stallion77RepoOfficial/repel_paw3950_driver_re (README returned 404) |
| learn.microsoft.com (read only through search extracts) | Raw Input, ETW and HID documentation | ETW event fields for USB interrupt IN transfers; whether opening HID TLCs needs admin rights |

## Conclusion

The binding constraint is measurement, not access. A firmware patch to the INCA is conceivable through the CompX bootloader lineage. But on a setup with software-only click timing, no second mouse and no debug probe, any claimed latency gain from it would be unfalsifiable, while a brick would be unrecoverable. That reverses the usual modding priority. PawTune's credible deliverables are a verified configuration layer and a delivery-level benchmark that catches missed slots, stalls, noise and coarse smoothing tails. Firmware should wait until a reference instrument exists. The best evidence-backed latency gain available today is also a configuration choice: **2–4 kHz with Motion Sync off and Competitive on**. On the firmware TechPowerUp tested, the user's 8K-first preference cost about 0.3 ms. That result needs re-checking on 0.0.0.19 and cannot be confirmed on the user's bench.

The highest-information next steps touch nothing on the device:

1. Read-probe the LunaFury opcodes (0x92, 0x94, 0x98, 0x99). This reveals whether release debounce or angle tuning is already hidden in 0.0.0.19.
2. With lamzu.com reachable and plan mode off, download and hash `LAMZU_INCA_00.00.00.19.rar`, and look for XOR-0x55 layers, entropy and a Cortex-M vector table. This answers whether images are unsigned.
3. Diff the stock image's sensor init against the public PAW3950 init table. This shows whether LAMZU already applies XBAB-style smoothing and downshift settings before anyone risks a flash.

## Source index

All source URLs from the six research-note files, grouped by topic.

**LAMZU official, retail and INCA identity:** [LAMZU on X (8K dongle MCU)](https://x.com/Lamzugear/status/1810194805324140865) · [LAMZU on X (Aurora launch)](https://x.com/Lamzugear/status/1946640076110274794) · [LAMZU JP (Nordic MCU mice)](https://x.com/LamzuJP/status/1946853725114716439) · [LAMZU JP (Aurora for Maya X)](https://x.com/LamzuJP/status/1838499865640444015) · [LAMZU FAQ: What is Aurora](https://lamzu.com/blogs/faq/what-is-aurora) · [LAMZU download page](https://lamzu.com/pages/download) · [LAMZU Mini 4K & Pro download](https://lamzu.com/pages/mini-4k-pro-download) · [LAMZU FAQ: pair the 8K dongle](https://lamzu.com/blogs/faq/how-to-pair-the-8k-dongle-with-the-lamzu-mouse) · [LAMZU new driver details](https://lamzu.com/pages/details-for-this-new-driver) · [LAMZU driver update Nov 2023](https://lamzu.com/pages/details-for-new-driver-update-in-oct-31-2023) · [LAMZU FAQ: ripple, angle snap, motion sync](https://lamzu.com/blogs/faq/ripple-control-angle-snapping-motion-sync) · [LAMZU FAQ: Maya X update tools](https://lamzu.com/blogs/faq/how-do-i-use-the-maya-x-firmware-update-tools) · [LAMZU Maya tools](https://lamzu.com/pages/maya-tools) · [Fnatic help: update mouse and receiver](https://help.fnatic.com/support/solutions/articles/77000554469-how-to-update-mouse-and-receiver) · [manuals.plus INCA manual](https://manuals.plus/asin/B0F18KGJGS) · [Amazon INCA listing](https://www.amazon.com/Lamzu-Symmetrical-High-Hump-Recommended-Claw-Grip/dp/B0F18KGJGS) · [Lume Keebs listing](https://lumekeebs.com/collections/gaming-1/products/lamzu-inca-8k-ultra-lightweight-wireless-gaming-mouse-black) · [device.report INCA](https://device.report/lamzu/inca) · [electric.garden 8KDONGLE](https://electric.garden/shenzhen-lamzu-electronic-2a8ll/mouse-receiver-8kdongle) · [fccid.io 2A8LL](https://fccid.io/2A8LL) · [fccid.co 2A8LL-CRYSTALWII](https://fccid.co/fcc/2A8LL-CRYSTALWII) · [TousLesDrivers INCA 0.0.0.19](https://touslesdrivers.com/index.php?v_code=86010&v_page=23) · [TousLesDrivers INCA 0.0.0.15](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81534&v_langue=en) · [TousLesDrivers INCA 0.0.0.14](https://www.touslesdrivers.com/index.php?v_page=23&v_code=81192&v_langue=en) · [TousLesDrivers PARO Aurora 0.0.0.19](https://www.touslesdrivers.com/index.php?v_page=23&v_code=86011&v_langue=en) · [gearinsightworks LAMZU software guide](https://gearinsightworks.com/lamzu-software-driver-guide/) · [EloShapes INCA](https://www.eloshapes.com/mouse/compare?p=lamzu-inca) · [EsportsMice INCA](https://esportsmice.com/mice/lamzu-inca) · [BuildCores INCA](https://www.buildcores.com/products/Mouse/33ghda64g/LAMZU-Inca)

**INCA and LAMZU reviews:** [TechPowerUp INCA index](https://www.techpowerup.com/review/lamzu-inca/) · [p.4](https://www.techpowerup.com/review/lamzu-inca/4.html) · [p.5](https://www.techpowerup.com/review/lamzu-inca/5.html) · [p.6](https://www.techpowerup.com/review/lamzu-inca/6.html) · [p.7](https://www.techpowerup.com/review/lamzu-inca/7.html) · [p.8](https://www.techpowerup.com/review/lamzu-inca/8.html) · [TechPowerUp Maya p.2](https://www.techpowerup.com/review/lamzu-maya/2.html) · [TechPowerUp Maya p.8](https://www.techpowerup.com/review/lamzu-maya/8.html) · [TechPowerUp Maya X p.5](https://www.techpowerup.com/review/lamzu-maya-x/5.html) · [TechPowerUp Maya X p.7](https://techpowerup.com/review/lamzu-maya-x/7.html) · [TechPowerUp Maya X p.8](https://www.techpowerup.com/review/lamzu-maya-x/8.html) · [RTINGS INCA](https://www.rtings.com/mouse/reviews/lamzu/inca) · [RTINGS OP1 8k vs INCA](https://www.rtings.com/mouse/tools/compare/endgame-gear-op1-8k-lamzu-inca/50314/96641) · [GamingTalk INCA](https://gamingtalk.com/lamzu-inca-review)

**Protocol, OpenMouse and community tools:** [OpenMouse app](https://github.com/OpenMouse-Project/openmouse) · [mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol) · [package.json (pinned)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/package.json) · [INCA capture (pinned)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md) · [INCA capture (main)](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md) · [lamzu/index.ts (pinned)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L136-L196) · [lamzu/index.ts (main)](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/lamzu/index.ts) · [compx/codec.ts (pinned)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/compx/codec.ts) · [compx/codec.ts (main)](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/compx/codec.ts) · [drivers/lamzu/hid.ts (pinned)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts) · [hid.ts (main)](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/drivers/lamzu/hid.ts) · [lunafury.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/lunafury.ts) · [lunafury-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lunafury-testing.md) · [vancer-akitsu.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md) · [glorious-series-one-pro.md (HEAD)](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md) · [glorious-series-one-pro.md (main)](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md) · [hitscan/HID-IDENTITY.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/hitscan/HID-IDENTITY.md) · [mouse-protocol src tree](https://github.com/OpenMouse-Project/mouse-protocol/tree/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src) · [OpenMouse PR #115 (ATK)](https://github.com/OpenMouse-Project/mouse-protocol/pull/115) · [OpenMouse PR #284](https://github.com/OpenMouse-Project/openmouse/pull/284) · [TechPowerUp OpenMouse news](https://www.techpowerup.com/351361/openmouse-open-source-mouse-control-panel-announced-with-logitech-hits-support-incoming) · [KitGuru OpenMouse](https://www.kitguru.net/peripherals/mouse/joao-silva/openmouse-aims-to-replace-proprietary-gaming-mouse-software/) · [Driverless compx-candidates.ts](https://github.com/milo417/Driverless/blob/main/lib/protocols/compx-candidates.ts) · [battery-hub](https://github.com/Leonade112/battery-hub) · [Aurora Linux fix](https://github.com/passionofcrisis/Lamzu-Webdriver-Aurora-Linux-fix) · [lamzu-linux-udev](https://github.com/ak4duy/lamzu-linux-udev) · [Aurora Electron wrapper](https://github.com/aronjanosch/lamzu-aurora-electron) · [SuperLamzu](https://github.com/Nuitfanee/SuperLamzu) · [atk-software-opensource](https://github.com/atuuuuuuu/atk-software-opensource) · [compx-tray](https://github.com/Brunovncs/compx-tray) · [atkctl](https://github.com/xiehuc/atkctl) · [mchose-a7-linux](https://github.com/A-jota07/mchose-a7-linux) · [itsfoss Piper](https://itsfoss.com/piper-configure-gaming-mouse-linux) · [E-YOOSO RE write-up](https://mrpurple666.github.io/projects/eyoosore/)

**Firmware, bootloader, security and prior art:** [mouse-firmware-re](https://github.com/0zLloen/mouse-firmware-re) · [CompX bootloader protocol (pinned)](https://github.com/0zLloen/mouse-firmware-re/blob/814bb58c3e0c0fd19ede39fafbcdaa9e3743a476/platforms/compx-nrf52/bootloader-protocol.md) · [UFA (0zLloen)](https://github.com/0zLloen/ufa) · [UFA (aroum)](https://github.com/aroum/ufa) · [Keychron ZGM](https://github.com/Keychron/zgm) · [Notebookcheck ZGM](https://www.notebookcheck.net/Keychron-reveals-open-source-mouse-firmware-for-new-magnetic-switch-gaming-mouse.1354378.0.html) · [TechSpot ZGM](https://www.techspot.com/news/113289-keychron-building-open-source-gaming-mouse-firmware-maximize.html) · [Hackaday 2017](https://hackaday.com/2017/07/29/injecting-code-into-mouse-firmware-should-be-your-next-hack) · [8051enthusiast](https://8051enthusiast.github.io/2020/04/14/001-USB_Firmware.html) · [TechPowerUp Ploopy](https://techpowerup.com/review/ploopy-mouse/6.html) · [DevZone Gwolves open-source mouse](https://devzone.nordicsemi.com/f/nordic-q-a/85252/how-to-compile-firmware-and-upload-firmware-to-the-opensource-gwolves-mouse) · [Chroma debounce doc](https://docs.google.com/document/d/1BVQPBEpF3gRLZFOt3E5n6J2cbsEbwO4ZJ6fv2TC6qT0/export?format=pdf) · [Nordic IN-141](https://infocenter.nordicsemi.com/pdf/in_141_v1.1.pdf?cp=5_0_2_9) · [nRF52840 debug interface](https://docs.nordicsemi.com/r/bundle/ps_nrf52840/page/dif.html) · [DevZone APPROTECT](https://devzone.nordicsemi.com/f/nordic-q-a/124416/authenticated-debug-access-approtect) · [Black Hat EU 2020](https://i.blackhat.com/eu-20/Wednesday/eu-20-LimitedResults-Debug-Resurrection-On-nRF52-Series.pdf) · [NVD CVE-2020-27211](https://nvd.nist.gov/vuln/detail/CVE-2020-27211) · [Hackster ESP32 nRF52 tool](https://www.hackster.io/news/aaron-christophel-s-open-source-tool-unprotects-reads-and-flashes-any-nrf52-from-an-esp32-94d457b5a885) · [dev.to CVE-2020-27211](https://dev.to/cverports/cve-2020-27211-voltage-glitching-the-nordic-nrf52-how-a-zap-resurrected-the-debugger-4603) · [nRF5 SDK DFU validation](https://docs.nordicsemi.com/bundle/sdk_nrf5_v16.0.0/page/lib_bootloader_dfu_validation.html) · [Buttonless Secure DFU](https://docs.nordicsemi.com/r/bundle/nrf5_sdk_v17.1.1/page/service_dfu.html) · [Razer Insider Viper 8K](https://insider.razer.com/questions/2320) · [Razer DeathAdder V3 Pro brick](https://insider.razer.com/razer-support-45/my-deathadder-v3-pro-bricked-after-a-falling-firmware-update-89003) · [Logitech MX Master 3S update failure](https://hub.sync.logitech.com/mx-master-3s/post/mouse-or-keyboard-stopped-working-during-firmware-update-and-blinks-red-Oc0sCIk4Lg7BwnK)

**Legal and anti-cheat:** [Directive 2009/24/EC Art. 6](https://www.legislation.gov.uk/eudr/2009/24/article/6) · [EU 2025 non-paper](https://interoperable-europe.ec.europa.eu/sites/default/files/discussion/attachment/2025-05/Non-paper%20PES%202025-05-09%20on%20updating%20Directive%202009-24-EC%20v01.pdf) · [FACEIT HID FAQ](https://support.faceit.com/hc/en-us/articles/28929483475612-Human-Input-Detection-FAQ) · [FACEIT blocked drivers](https://support.faceit.com/hc/en-us/articles/360014237259--Forbidden-driver-error-message-and-blocked-drivers) · [PC Gamer Riot DMA](https://pcgamer.com/hardware/vr-hardware/riot-taunts-would-be-hackers-using-physical-hardware-to-cheat-congrats-to-the-owners-of-a-brand-new-usd6k-paperweight) · [Esports Heaven](https://www.esportsheaven.com/?p=9679) · [Attack Shark anti-cheat blog](https://attackshark.com/blogs/knowledges/budget-firmware-false-positives-anti-cheat-bans)

**PAW3950 sensor:** [EPS Global PAW3950](https://www.epsglobal.com/products/semiconductors/sensing-and-haptics/optical-navigation/paw3950dm-t5qu-optical-gaming-navigation-chip) · [EPS Global PAW3395](https://www.epsglobal.com/products/semiconductors/sensing-and-haptics/optical-navigation-(1)/paw3395dm-t6qu) · [Flux.ai PAW3395](https://www.flux.ai/adrian95/paw3395dm-t6qu~yza.md) · [123x4 PAW3950.c](https://github.com/123x4/LPC11U35FHI33-501_Study/blob/HEAD/src/PAW3950.c) · [badjeff zmk-paw3950-driver](https://github.com/badjeff/zmk-paw3950-driver) · [badjeff lib header](https://github.com/badjeff/zmk-paw3950-driver/blob/main/lib/paw3950/include/paw3950.h) · [badjeff zmk-paw3395-driver](https://github.com/badjeff/zmk-paw3395-driver) · [badjeff paw3395-pcb](https://github.com/badjeff/paw3395-pcb) · [efogdev zmk-paw3950-driver](https://github.com/efogdev/zmk-paw3950-driver) · [efogdev header](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/lib/paw3950/include/paw3950.h) · [efogdev paw3950.c](https://github.com/efogdev/zmk-paw3950-driver/blob/HEAD/src/paw3950.c) · [ttwards paw3395.h](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.h) · [ttwards paw3395.c](https://github.com/ttwards/mambo/blob/HEAD/drivers/sensor/paw3395/paw3395.c) · [kirltrz PAW3395.cpp](https://github.com/kirltrz/PAW3395_Arduino_ESP32/blob/HEAD/PAW3395.cpp) · [AsakiRain PAW3395.cpp](https://github.com/AsakiRain/health_monitor_mouse_arduino/blob/HEAD/lib/PAW3395/PAW3395.cpp) · [PAW3395 datasheet mirror](https://payda.krakow.pl/mpattachment/file/download/id/1236) · [LCSC PMW3360 datasheet](https://wmsc.lcsc.com/wmsc/upload/file/pdf/v2/lcsc/2404021016_PixArt-PMW3360DM-T2QU_C20612443.pdf) · [QMK PMW33xx mirror](https://demo.gitea.com/lunny/qmk_firmware-mirror/commit/3c58f989295e17d03b66db9a154e02cde7336ece) · [GamesRadar 3395 vs 3950](https://www.gamesradar.com/hardware/gaming-mice/pixart-paw-3395-vs-paw-3950) · [Keychron 3950 vs 3955](https://www.keychron.com/blogs/news/paw3950-vs-paw3955-what-s-actually-new) · [EloShapes 3950 vs 3955](https://www.eloshapes.com/mouse/sensors/compare?p=pixart-paw3950-vs.-pixart-paw3955) · [EloShapes 3950 HS](https://www.eloshapes.com/mouse/sensors/compare?p=pixart-paw3950-hs) · [WLMouse 3950HS blog](https://www.wlmouse.com/blogs/news/paw3950hs-vs-paw3955hs-why-huan-m-is-built-for-next-gen-8k-gaming) · [ATK 3955 vs 3950 Ultra](https://www.atk.store/blogs/news/paw3955-master-vs-paw3950-ultra) · [AttackShark 3950MAX guide](https://attackshark.com/blogs/knowledges/paw3395-vs-paw3950max-pro-tracking-guide) · [AttackShark 3950MAX collection](https://attackshark.com/collections/pixart-pmw3950max) · [AttackShark JP comparison](https://attackshark.com/ja/blogs/%E7%9F%A5%E8%AD%98/paw3395-vs-paw3950-sensor-specs-comparison) · [AttackShark power blog](https://attackshark.com/blogs/knowledges/paw3395-power-draw-8k-polling-battery-impact) · [Newegg PAW3950MAX mouse](https://www.newegg.com/p/0TP-031F-00303) · [Corsair sensor features explainer](https://www.corsair.com/eu/bp/explorer/gamer/mice/understanding-advanced-mouse-sensor-features-motion-sync-lod-angle-snapping-and-ripple-control/) · [US11385069](https://patents.google.com/patent/US11385069) · [US9342158](https://patents.google.com/patent/US9342158) · [USPTO 11962898](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/11962898) · [Justia US11962898](https://patents.justia.com/patent/11962898) · [USPTO 12333097](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/12333097) · [TechPowerUp SPC Gear LIX Plus](https://techpowerup.com/review/spc-gear-lix-plus-wireless/5.html) · Stallion77RepoOfficial/repel_paw3950_driver_re (GitHub repository found by search; README returned 404; no URL recorded)

**Competitor technologies:** [XBAB firmware](https://xbabtech.com/blog/firmware/) · [XBAB SensorLock](https://xbabtech.com/blog/sensorlock/) · [XBAB smoothing](https://xbabtech.com/blog/smoothing/) · [XBAB on X (SensorLock)](https://x.com/xbabtech/status/2119671590539718708) · [XBAB on X (vs FrameSync)](https://x.com/xbabtech/status/2107622164539306331) · [XBAB on X (exclusive with Motion Sync)](https://x.com/xbabtech/status/2125919226682843641) · [XBAB on X (XA25 spec)](https://x.com/xbabtech/status/2093005598334046218?lang=en) · [XBAB on X (Endgame Gear toggles)](https://x.com/xbabtech/status/2094719380731101578) · [tekkusai on X](https://x.com/tekkusai/status/2119858766858293305) · [tekkusai on X (Reflex analogy)](https://x.com/tekkusai/status/2107624282822000813) · [TechPowerUp XBAB news](https://www.techpowerup.com/352068/xbab-tech-details-25-g-full-size-gaming-mouse-launching-on-september-22) · [Sibs on X](https://x.com/SibsFPS/status/2125936447073177640) · [Ares on X](https://x.com/A_R_E_S_Aim/status/2128396637001175161) · [TweakTown Viper V4 Pro](https://www.tweaktown.com/reviews/11398/razer-viper-v4-pro-wireless-gaming-mouse-built-for-competition/index.html) · [TechPowerUp Viper V4 Pro](https://www.techpowerup.com/review/razer-viper-v4-pro/5.html) · [PureSync](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync) · [PureSync v1.0.1](https://github.com/shaiuxx/WLMouse-Beast-X-V2-PureSync/releases/tag/v1.0.1) · [WLMOUSE on X](https://x.com/wlmouseofficial/status/2099468216611565988) · [TechPowerUp Beast X2 news](https://www.techpowerup.com/352697/wlmouse-reveals-beast-x2-48-g-wireless-magnesium-gaming-mouse-with-touch-screen-receiver) · [WLMouse HUAN](https://www.wlmouse.com/products/huan) · [Rapoo VT7](https://www.amazon.com/clp/B0FJRTQM7K) · [Hitscan Hyperlight N](https://hitscan.com/products/hyperlight-n) · [XLAT](https://github.com/teamfinalmouse/xlat) · [XLAT latency database](https://github.com/teamfinalmouse/xlat/wiki/Latency-database) · [TechPowerUp UltralightX](https://www.techpowerup.com/review/finalmouse-ultralightx/5.html) · [TechPowerUp Starlight X news](https://www.techpowerup.com/349335/finalmouse-reveals-38-g-starlight-x-wireless-gaming-mouse-tmr-switches-exclusive-sensor-and-nordic-mcu-for-usd-179) · [geargeeksgaming Motion Sync](https://geargeeksgaming.com/mice/motion-sync/) · [GearTP Motion Sync](https://geartp.com/motion-sync-mouse-explained/) · [Attack Shark Motion Sync 8K](https://attackshark.com/blogs/knowledges/motion-sync-8k-polling-input-lag-impact) · [Rapoo Motion Sync guide](https://shop.rapoo.com/blogs/mouse-guides/what-is-motion-sync-mouse) · [RTINGS ULX Pro](https://www.rtings.com/mouse/reviews/finalmouse/ulx-pro-series) · [TechPowerUp Scyrox V8 p.5](https://www.techpowerup.com/review/scyrox-v8/5.html) · [p.6](https://www.techpowerup.com/review/scyrox-v8/6.html) · [TechPowerUp Pulsar X2](https://www.techpowerup.com/review/pulsar-x2/5.html) · [TechPowerUp X2 Crazylight](https://www.techpowerup.com/review/pulsar-x2-crazylight/5.html) · [TechPowerUp TenZ SE p.5](https://www.techpowerup.com/review/pulsar-tenz-signature-edition/5.html) · [VopTronics NearLink](https://www.voptronics.com/atk-blazing-sky-x1-ultimate-nearlink.html) · [waimers notes](https://www.waimers.in/blogs/notes/07-connection-power) · [TechPowerUp MCHOSE A7 V2 Ultra](https://www.techpowerup.com/review/mchose-a7-v2-ultra/5.html) · [Razer Viper V3 Pro page](https://www.razer.com/ca-en/gaming-mice/razer-viper-v3-pro) · [TechPowerUp M2K p.5](https://www.techpowerup.com/review/zaunkoenig-m2k/5.html) · [TechPowerUp M2K p.6](https://www.techpowerup.com/review/zaunkoenig-m2k/6.html) · [M2K firmware releases](https://github.com/zaunkoenig-firmware/m2k-firmware/releases) · [Razer HyperPolling news](https://www.razer.com/newsroom/product-news/razer-introduces-hyperpolling-technology-to-power-the-worlds-fastest-gaming-mouse) · [Razer Viper 8KHz](https://www.razer.com/gaming-mice/razer-viper-8khz) · [TechPowerUp Viper V3 HyperSpeed](https://www.techpowerup.com/review/razer-viper-v3-hyperspeed/5.html) · [onlinemousetester debounce](https://onlinemousetester.com/mouse-debounce-time-explained/) · [clicktests.net switches](https://clicktests.net/guides/mechanical-vs-optical-mouse-switches) · [note.com debounce](https://note.com/legit_raven3477/n/nc2ca52e29176?hl=en) · [EVGA debounce forum](https://forums.evga.com/Improving-the-EVGA-X12-Debounce-Algorithm-m3573784.aspx) · [TechPowerUp G Pro X Superlight 2](https://www.techpowerup.com/review/logitech-g-pro-x-superlight-2/5.html) · [TechPowerUp G Pro X2 Superstrike](https://www.techpowerup.com/review/logitech-g-pro-x2-superstrike/5.html) · [PC Gamer Superstrike](https://www.pcgamer.com/hardware/gaming-mice/logitech-g-pro-x2-superstrike-review/) · [Can Buy or Not Superstrike](https://www.canbuyornot.com/reviews/pc/logitech-g-pro-x2-superstrike-review-price/) · [KitGuru Superstrike](https://www.kitguru.net/peripherals/carlosribeiro/logitech-g-pro-x2-superstrike-review-three-months-later/) · [Grokipedia Hall-effect mouse](https://grokipedia.com/page/Hall_effect_gaming_mouse) · [Keychron MagOptic](https://www.keychron.com/pages/new-micro-switch) · [Keychron Hall-effect explainer](https://www.keychron.com/blogs/news/hall-effect-mouse-explained) · [TechPowerUp MCHOSE L7 Pro forum](https://www.techpowerup.com/forums/threads/mchose-l7-pro.333182/) · [RTINGS sensor latency test](https://www.rtings.com/mouse/tests/control/sensor-latency) · [RTINGS Scyrox V8](https://www.rtings.com/mouse/reviews/scyrox/v8) · [Attack Shark wake-up latency](https://attackshark.com/blogs/knowledges/wireless-mouse-wake-up-latency-explained) · [Attack Shark MCU sleep latency](https://attackshark.com/blogs/knowledges/mcu-sleep-latency-8k-mice-sluggish-wake?shpxid=ceb3d283-e1b5-422d-9527-2082bda86eef) · [MostPC](https://mostpc.com/peripherals/wireless-gaming-mice-no-longer-compromise/) · [TechPowerUp Sora V3 news](https://www.techpowerup.com/345766/ninjutso-teases-sora-v3-gaming-mouse-coming-february-2026) · [TechPowerUp Vaxee XE V2 Wireless](https://www.techpowerup.com/review/vaxee-xe-v2-wireless/7.html) · [TechPowerUp Fenrir Max 8K](https://www.techpowerup.com/review/g-wolves-fenrir-max-8k/5.html) · [TechPowerUp Hati-S2 8K](https://www.techpowerup.com/review/g-wolves-hati-s2-8k/6.html)

**8K, USB and Nordic architecture:** [Nordic nRF52840](https://www.nordicsemi.com/Products/nRF52840) · [Nordic nRF52820](https://www.nordicsemi.com/products/nrf52820) · [nRF52820 product brief](https://www.mouser.com/datasheet/2/297/nRF52820_SoC_PB_v1_2-1957448.pdf) · [Nordic DevZone 8 kHz on nRF54LM20A](https://devzone.nordicsemi.com/f/nordic-q-a/129092/can-caf-aem-handle-8-khz-usb-hid-on-nrf54lm20a/571168) · [Nordic nRF Desktop](https://www.nordicsemi.com/Products/Reference-designs/nRF-Desktop) · [nRF Desktop board configuration](https://nrfconnectdocs.nordicsemi.com/ncs/latest/nrf/applications/nrf_desktop/board_configuration.html) · [nRF52840 receiver project](https://github.com/Monard2033/nRF52840-Receiver) · [Overclock.net 8 kHz wireless](https://www.overclock.net/threads/8khz-wireless.1791955/) · [page 2](https://www.overclock.net/threads/8khz-wireless.1791955/page-2) · [Arm MDK USB concepts](https://arm-software.github.io/MDK-Middleware/main/USB/USB_Concepts.html) · [Microchip USB frames](https://developerhelp.microchip.com/xwiki/bin/view/applications/usb/how-it-works/frame/) · [NXP HS USB 125 µs thread](https://community.nxp.com/t5/i-MX-RT/High-speed-USB-audio-interrupts-should-occur-every-125uS-right/m-p/1247594) · [TechPowerUp RAWM Leviathan V4](https://www.techpowerup.com/review/rawm-leviathan-v4/4.html) · [Guru3D WALLHACK M-001](https://www.guru3d.com/story/wallhack-m001-gaming-mouse-uses-magnesium-shell-and-replaceable-batteries/) · [Rapoo nRF54L15 collection](https://shop.rapoo.com/collections/nordic-54l15-gaming-mouse) · [eweadn 54L15 vs 52840](https://www.eweadn.com/blogs/news/nordic-54l15-vs-52840-gaming-mouse-chip-comparison)

**Windows measurement and HID access:** [Blur Busters tester debate p58819](https://forums.blurbusters.com/viewtopic.php?p=58819) · [p58818](https://forums.blurbusters.com/viewtopic.php?p=58818) · [p58793](https://forums.blurbusters.com/viewtopic.php?p=58793) · [p94890](https://forums.blurbusters.com/viewtopic.php?p=94890) · [MouseTester RawMouse.cs](https://github.com/microe1/MouseTester/blob/master/MouseTester/MouseTester/RawMouse.cs) · [valleyofdoom MouseTester](https://github.com/valleyofdoom/MouseTester) · [Overclock.net MouseTester](https://www.overclock.net/threads/mousetester-software.1535687/page-7) · [AttackShark 8K verification](https://attackshark.com/blogs/knowledges/verify-8k-mouse-polling-test-tools-guide) · [dev.to browser polling tests](https://dev.to/umairaalam/what-browser-mouse-polling-rate-tests-actually-measure-4nei) · [Using Raw Input](https://learn.microsoft.com/en-au/windows/win32/inputdev/using-raw-input) · [GetRawInputBuffer](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getrawinputbuffer) · [libsdl GetRawInputBuffer](https://discourse.libsdl.org/t/sdl-use-getrawinputbuffer-instead-processing-raw-input-one-at-a-time/48106) · [The Old New Thing](https://devblogs.microsoft.com/oldnewthing/20130927-00/?p=3103) · [USB event trace capture](https://learn.microsoft.com/en-ie/windows-hardware/drivers/usbcon/how-to-capture-a-usb-event-trace) · [USB ETW overview](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/usb-event-tracing-for-windows) · [Microsoft USB blog traces](https://techcommunity.microsoft.com/blog/microsoftusbblog/capturing-usb-debug-traces/270840) · [Xperf viewing](https://learn.microsoft.com/en-ie/windows-hardware/drivers/usbcon/viewing-a-usb-event-trace-in-xperf) · [Xperf and Netmon](https://learn.microsoft.com/en-au/WINDOWS-HARDWARE/DRIVERS/usbcon/analyzing-usb-performance-issues-by-using-xperf-and-netmon) · [TechPowerUp Darmoshark M5](https://techpowerup.com/review/darmoshark-m5/6.html) · [TechPowerUp EVGA X17](https://techpowerup.com/review/evga-x17/6.html) · [TechPowerUp Win11 KB news](https://www.techpowerup.com/311178/windows-11-update-fixes-stuttering-problems-for-high-polling-rate-gaming-mice) · [TechPowerUp forum quote](https://techpowerup.com/forums/posts/5059243) · [PC Gamer Win11 update](https://www.pcgamer.com/julys-windows-11-update-could-be-the-solution-to-your-game-stuttering-woes) · [HotHardware Win11 update](https://hothardware.com/news/win11-update-fixes_game-stutters) · [Godot high polling rate](https://godotengine.org/article/fixing-high-polling-rate-mice-on-windows/) · [Intel USB 3.0 RFI white paper](https://www.intel.com/content/www/us/en/content-details/841692/usb-3-0-radio-frequency-interference-impact-on-2-4-ghz-wireless-devices-white-paper.html) · [MSI FAQ](https://us.msi.com/faq/-2813) · [Targus RFI](https://us.targus.com/blogs/discover-targus/2-4ghz-ism-band-rf-interferance-from-usb-3-0) · [PC-Tuning research](https://github.com/valleyofdoom/PC-Tuning/blob/main/docs/research.md) · [AttackShark Win11 8K guide](https://attackshark.com/blogs/knowledges/windows-11-8k-polling-stability-guide) · [AttackShark host controller isolation](https://attackshark.com/blogs/knowledges/host-controller-isolation-fix-jitter-8k-gaming-mice) · [TheGeekPage 8000 Hz fixes](https://thegeekpage.com/mouse-stuttering-at-8000hz-7-fixes-for-windows-11/) · [ArchWiki polling rate](https://wiki.archlinux.org/title/Mouse_Polling_Rate) · [HID architecture](https://learn.microsoft.com/windows-hardware/drivers/hid/hid-architecture) · [TLCs opened for system use](https://docs.microsoft.com/windows-hardware/drivers/hid/top-level-collections-opened-by-windows-for-system-use) · [HID clients](https://learn.microsoft.com/en-sg/WINDOWS-HARDWARE/DRIVERS/hid/hid-clients) · [HidD_SetFeature](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidsdi/nf-hidsdi-hidd_setfeature) · [IOCTL_HID_SET_FEATURE](https://learn.microsoft.com/en-gb/windows-hardware/drivers/ddi/hidclass/ni-hidclass-ioctl_hid_set_feature) · [Top-level collections](https://learn.microsoft.com/windows-hardware/drivers/hid/top-level-collections) · [HID collections](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/hid-collections) · [WebHID spec](https://wicg.github.io/webhid) · [WICG webhid #12](https://github.com/WICG/webhid/issues/12) · [WICG webhid #95](https://github.com/WICG/webhid/issues/95) · [Chrome HID](https://developer.chrome.com/docs/capabilities/hid) · [Edge WebHID policy](https://learn.microsoft.com/en-my/deployEdge/microsoft-edge-policies/webhidallowdeviceswithhidusagesforurls)

**Click and end-to-end latency tools:** [TechPowerUp Cherry XTRFY M64 Pro](https://techpowerup.com/review/cherry-xtrfy-m64-pro/8.html) · [TechPowerUp TenZ SE p.8](https://www.techpowerup.com/review/pulsar-tenz-signature-edition/8.html) · [TechPowerUp Glorious Series 2 Pro](https://techpowerup.com/review/glorious-series-2-pro-wireless/5.html) · [TechPowerUp Corsair M65 RGB Ultra](https://techpowerup.com/review/corsair-m65-rgb-ultra/5.html) · [TechPowerUp MSI Clutch GM51](https://techpowerup.com/review/msi-clutch-gm51-lightweight/8.html) · [RTINGS changelog 1.5.1](https://www.rtings.com/mouse/tests/changelogs/1-5-1) · [Open-Source LDAT](https://osrtos.com/projects/open-source-ldat-latency-analyser/) · [thume.ca latency tester](https://thume.ca/2020/05/20/making-a-latency-tester/) · [thume gist](https://gist.github.com/trishume/bbdae75792d2888708a01d5625fa9229) · [pico-usb-input-tester](https://github.com/InfraredAces/pico-usb-input-tester) · [OSRTT docs](https://andymanic.github.io/OSRTTDocs) · [OSRTT latency docs](https://andymanic.github.io/OSRTTDocs/docs/osrtt-guide/latency) · [Blur Busters OSRTT price](https://forums.blurbusters.com/viewtopic.php?p=95672) · [Igor's Lab input latency](https://www.igorslab.de/en/latency-input-devices/1/) · [Arduino Latency Meter (hackaday.io)](https://hackaday.io/project/192883-arduino-latency-meter/details) · [Arduino Latency Meter (GitHub)](https://github.com/EugeneFainstain/ArduinoLatencyMeter) · [Hackster Arduino Latency Meter](https://www.hackster.io/news/arduino-latency-meter-for-gaming-b1d4520f9ea7) · [Regensburg latency project](https://hci.uni-regensburg.de/projects/end-to-end-latency) · [Regensburg paper](https://epub.uni-regensburg.de/45570/1/yet-another-latency-measuring-device.pdf) · [OpenLDAT paper](https://air.unimi.it/retrieve/e489ef62-c97e-4305-8947-f91b727779b8/J%20Soc%20Info%20Display%20-%202022%20-%20Dossena%20-%20OpenLDAT%20A%20system%20for%20the%20measurement%20of%20display%20latency%20metrics.pdf) · [Tom's Hardware AMD Frame Latency Meter](https://www.tomshardware.com/video-games/pc-gaming/amd-introduces-free-and-open-source-frame-latency-meter-utility-works-with-all-gpus-no-high-speed-camera-or-sensor-required)
