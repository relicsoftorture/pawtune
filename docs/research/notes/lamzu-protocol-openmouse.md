# LAMZU INCA configuration protocol (USB HID), OpenMouse and same-OEM open-source projects (research as of 2026-12-16)

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

> Nothing was downloaded to disk. Sources were read by streaming over HTTPS. SHA-256 values below are of the streamed bytes.
> lamzu.com and techpowerup.com are blocked by this session's network policy. The GitHub REST/code-search API returned 403 for this session.

Evidence labels: **CONFIRMED** = seen in code or a primary source. **REPORTED** = stated by a secondary source or a search snippet I could not open. **INFERRED** = my reasoning.

Pinned commits:
- Protocol library `OpenMouse-Project/mouse-protocol` @ `69cc6b9d3476b5c5914bbe3df3c4b4162640a303`
- App `OpenMouse-Project/openmouse` @ `6891b93bf355a0c28b7953324bc79134ed94cd83`
- `0zLloen/mouse-firmware-re` @ `814bb58c3e0c0fd19ede39fafbcdaa9e3743a476`

Abbreviation used below: `MP` = `https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303`

SHA-256 of the files read (streamed):
| File | SHA-256 |
|---|---|
| src/lamzu/index.ts | 05c88f137032e35ae2aeb90fd3956edb7bd1f901a3e5be32b99d6628b8a44774 |
| src/compx/codec.ts | 1fe275aefb39096d75dc765db276dd695846174f534e97f4260300219c32f10d |
| src/drivers/lamzu/hid.ts | 04e13f4f0b2f6a3b0e723c3913baf84bc69968811ab9dd3740af4098767ee4f5 |
| src/lamzu/lunafury.ts | 1cd2debe991bfe9b86e85dec56f9aa7b84ee949a730a1d2288db8e0e41f63ba8 |
| docs/lamzu-inca-testing.md | c2e4279ffef9795a22a2d6929f0109b25e35ceccb45a92cae39f2eef5a965d7a |
| docs/vancer-akitsu.md | f9f2a8f32251b48e78e078dee2676702d121ce97d1ad8ef9f96434a858f9dee9 |
| docs/glorious-series-one-pro.md (HEAD) | 351827203f233a8e9004e006eba1413577b134aaaa6b1d79824221e2dcb53528 |
| mouse-firmware-re platforms/compx-nrf52/bootloader-protocol.md (HEAD) | c715b9ec8b7cad97e53cae2bd951a9b125e778442f9049b5050997f471de96e1 |

---

## 1. What is "OpenMouse", and does it support LAMZU (VID 0x37B0)?

### Takeaway
OpenMouse is an AGPL-licensed, browser-based (WebHID) configurator for gaming mice, announced in August 2026. Its packet codecs live in a separate, transport-independent TypeScript library, `@openmouse/protocol`. That library **already includes a LAMZU driver that recognises the INCA**: VID 0x37B0, PID 0x0009 for the cable and 0x0010 for the 8K receiver. Reads from a real INCA on Windows 11 are documented. Writes to the INCA have **not** been verified.

### Cited Findings
- CONFIRMED: OpenMouse is "a browser-based control panel for supported gaming mice", licensed **GNU AGPL-3.0**. Devices are reached through WebHID. "Packet codecs and WebHID drivers live in the separate `@openmouse/protocol` library." New vendors are added in that protocol repo and registered in a shared driver layer. An optional native "OpenMouse Bridge" provides a loopback native-HID transport for non-Chromium browsers and "only carries HID reports". — [openmouse README](https://github.com/OpenMouse-Project/openmouse)
- CONFIRMED: `@openmouse/protocol` is licensed `AGPL-3.0-or-later`. Its README says it "owns packet layouts, command constants, checksums, encoders, decoders… device catalogs, and the WebHID drivers". "Pure codec entry points do not depend on WebHID, so browser, Node.js, and TypeScript projects can use them independently." — [mouse-protocol README](https://github.com/OpenMouse-Project/mouse-protocol) and [package.json](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/package.json)
- CONFIRMED: The protocol entry-point table lists "Lamzu / CRDRAKO / Attack Shark / LunaFury → `@openmouse/protocol/lamzu`". The same table also lists ATK, Finalmouse, WLMouse, Pulsar, MCHOSE, Ninjutso, VGN, VAXEE, G-Wolves, Razer, Logitech and about 40 other brands. The README warns: "An exported protocol means OpenMouse implements that wire format. It does not claim every mouse from that brand works." — [mouse-protocol README](https://github.com/OpenMouse-Project/mouse-protocol)
- CONFIRMED: `LAMZU_INCA_VENDOR_ID = 0x37b0`. The code comment reads: "Lamzu's own vendor id, introduced with the Inca 8K. Every earlier Lamzu model enumerates under the shared CompX ODM id 0x373e… The Inca answers the identical CompX framing, so only the lookup needed splitting, not the protocol." The catalog lists `0x0009 Inca 8K wired (1K rates)`, `0x000f Inca 8K 1K receiver`, `0x0010 Inca 8K 8K receiver (500–8000)`. — [MP/src/lamzu/index.ts L136-L196](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L136-L196)
- CONFIRMED: The driver is a class, `LamzuHidClient` (`src/drivers/lamzu/hid.ts`). It was tested on macOS through **node-hid** with the real `LamzuHidClient`, so it is not tied to the browser. — [MP/docs/vancer-akitsu.md L96-L107](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED: The INCA capture doc reads: "Hardware report from a Lamzu Inca 8K on its 8K wireless receiver, Windows 11… All commands below are reads; no setting on the device was changed". Under "Still to confirm" it says: "Writes are entirely uncaptured… every setter this driver inherits is still unproven on an Inca." — [MP/docs/lamzu-inca-testing.md L1-L5, L166-L171](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)
- REPORTED: OpenMouse was announced publicly in August 2026. Later coverage previewed keyboard support. — [TechPowerUp news 2026-08-04](https://www.techpowerup.com/351361/openmouse-open-source-mouse-control-panel-announced-with-logitech-hits-support-incoming), [KitGuru](https://www.kitguru.net/peripherals/mouse/joao-silva/openmouse-aims-to-replace-proprietary-gaming-mouse-software/)

### Inferences
- INFERRED: For a native Windows app, the OpenMouse LAMZU codec and driver logic is the best available reference implementation. It is AGPL-3.0-or-later, though. Copying or linking its code makes the Windows app AGPL, and that includes the network-use clause. The alternatives are to accept AGPL or to reimplement from the documented wire facts (clean-room). Wire-format facts are not copyrightable, but this is not legal advice.
- INFERRED: The firmware in the OpenMouse INCA capture was `00 00 00 12` = 0.0.0.18, on both mouse and dongle. The user reports 0.0.0.19, presumably `00 00 00 13`, so the user is one build newer. The framing is very likely unchanged, but a newer build could add commands or change edge cases.

### Gaps
- I could not list the OpenMouse repo tree or search GitHub code (API 403 in this session). Raw files were read by known paths only. There may be additional INCA tests or captures I did not see. `captures/lamzu-inca/*` returned 404.

---

## 2. INCA configuration channel: interfaces, report IDs, packet format, commands, checksum, settings

### Takeaway
The INCA uses the **CompX "page/command" protocol**. Commands are 64-byte HID **Feature** reports with report ID 0, sent on **interface MI_02 (usage page 0xFFFF, usage 0x0000)**. On Windows that is a 65-byte `HidD_SetFeature`/`HidD_GetFeature` buffer. Each packet has a 6-byte header `[status, 0, target, length, page, command]` followed by arguments. There is **no checksum**. A read uses `command | 0x80` and the matching write uses the same number with bit 7 clear. Almost every setting a performance tool needs can be read over this channel: polling rate, DPI stages, LOD, motion sync, ripple, angle snap, debounce, sleep, "hyper mode", "competitive/20K-FPS mode", battery and firmware.

### Cited Findings
**Interfaces (CONFIRMED, measured on an INCA, Windows 11)** — [MP/docs/lamzu-inca-testing.md L30-L57](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)
| Interface | Collection | Usage page | Usage | Role |
|---|---|---|---|---|
| MI_00 | — | 0x0001 | 0x0002 | Mouse |
| MI_01 | Col01 | 0x000C | 0x0001 | Consumer control |
| MI_01 | Col02 | 0x0001 | 0x0080 | System control |
| MI_01 | Col03 | 0x0001 | 0x0006 | Keyboard |
| MI_01 | Col04 | 0xFFA0 | 0x0001 | Vendor (rejects SetFeature). The notification channel, see below |
| MI_01 | Col05 | 0xFFFF | 0x0001 | Vendor (rejects SetFeature) |
| **MI_02** | — | **0xFFFF** | **0x0000** | **Config channel, feature report ID 0** |

- CONFIRMED: "It accepts exactly one feature report buffer size, 65 bytes: report id 0 plus the 64-byte CompX packet." The MI_01 vendor collections accept no feature report of any length tried. The cable (0x0009) has "the identical seven collections". The device enumerated as "`LAMZU INCA 8K Receiver`, manufacturer `LAMZU`, release `0x0100`". Lamzu's own configurator filter is `DeviceInitFilterVID` = `373E;37B0`. — same doc L7-L14, L40-L43, L112-L118
- CONFIRMED (framing): `COMPX_REPORT_ID = 0; COMPX_PACKET_LENGTH = 64; COMPX_HEADER_LENGTH = 6; COMPX_STATUS = { request: 0x00, pending: 0xa0, ok: 0xa1, unsupported: 0xa2, busy: 0xa3 }`. The encoder writes `packet[0]=0x00, packet[2]=target, packet[3]=length, packet[4]=page, packet[5]=command`, then args from byte 6. Byte 1 is left 0. **No checksum is computed.** — [MP/src/compx/codec.ts L1-L22](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/compx/codec.ts#L1-L22)
- CONFIRMED (Glorious CompX RE, different naming): status `0xa1` OK, `0xa0` pending, `0xa4` link down/asleep. On the receiver, `0xa3` = "no handler" for an unknown page. — [MP/docs/glorious-series-one-pro.md §2.2, §2.4](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md). OpenMouse labels `0xa3` "busy" and retries on it. The two sources disagree on the meaning of `0xa3`.
- CONFIRMED (transaction): `sendFeatureReport(0, packet)` is followed by up to 12 `receiveFeatureReport(0)` polls. A reply is accepted when `reply[0]==0xa1 && reply[4]==page && reply[5]==command`. The payload starts at byte 6, with length `reply[3]`. The first 3 polls are 30 ms apart and later ones 300 ms ("wake"). `0xa2` raises "not supported". Any status other than a0/a1/a3 raises an error. All requests are serialised through a promise queue. — [MP/src/drivers/lamzu/hid.ts L81-L83, L1087-L1116](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L1087-L1116)
- CONFIRMED: Targets are `dongle 0x00`, `pairing 0x01`, `mouse 0x02`. Pages are `device 0x00`, `profile 0x01`, `dongle 0x02`. — hid.ts L95-L105
- CONFIRMED: A write sends `args = [profile, ...values]`, `length = args.length`, target mouse. — hid.ts L1074-L1077
- CONFIRMED: Profile-scoped commands must use the active profile. The source comment reads: "writing to profile 1 is silently ignored when a different onboard profile is active". The active profile is read with page 0 cmd 0x85. — hid.ts L350-L355

**Command table (CONFIRMED from code. "INCA read" = raw INCA reply payload from the capture doc L71-L88)**
| Setting | Page | Read cmd (req len, args) | Write cmd (args) | Encoding | INCA read (fw 0.0.0.18) |
|---|---|---|---|---|---|
| Firmware | 0x00 | 0x81 (len 0x10) | — | bytes 0-3 = version (4-part), then PID (mouse) or VID+PID (dongle) | mouse `00 00 00 12 00 09`. Dongle (target 0) `00 00 00 12 00 37 b0 00 10 …` |
| Battery | 0x00 | 0x83 (len 2) | — | `[charging, percent]` | `00 64` wireless (100%). Wired `01 64` = charging |
| Active profile | 0x00 | 0x85 (len 1) | (LunaFury-only path) | 1-based | `01` |
| Sleep timeout | 0x00 | 0x87 (len 3, [profile]) | 0x07 ([profile, secHi, secLo]) | big-endian seconds. ≥0xFF00 treated as disabled. Vendor grades 10s/30s/1m/5m/10m/30m | `01 00 3c` = 60 s |
| Debounce | 0x00 | 0x88 (len 2, [profile]) | 0x08 ([profile, ms]) | ms, 0–15 (OpenMouse limit) | `01 00` = 0 ms |
| Polling rate | 0x01 | 0x80 (len 2) | 0x00 ([profile, code]) | `08`=125, `04`=250, `02`=500, `01`=1000 (1K family). `10`=1000, `20`=2000, `40`=4000, `80`=8000 (8K family) | `01 40` = 4000 Hz on receiver. Cable `01 01` = 1000 Hz |
| DPI stages | 0x01 | 0x81 (len 0x0a, [profile, maxStages]) | 0x01 ([profile, count, (xHi,xLo,yHi,yLo)×count]) | big-endian DPI, **unscaled**, step 50, max 30000, up to 5 stages on INCA | `01 05 01 90 01 90 07 d0 …` = 400, 2000, 1600, 3200, 6400 |
| Active DPI stage | 0x01 | 0x82 (len 2) | (LunaFury path only) | 1-based | `01 02` = stage 2 |
| Angle snapping | 0x01 | 0x84 | 0x04 ([profile, 0/1]) | bool | `01 00` |
| Lift-off distance | 0x01 | 0x88 | 0x08 ([profile, code]) | `87`=0.7 mm (bit7 → tenths), `01`=1 mm, `02`=2 mm | `01 01` = 1 mm |
| Motion Sync | 0x01 | 0x89 | 0x09 | bool | `01 00` |
| Ripple control | 0x01 | 0x8a | 0x0a | bool | `01 00` |
| Hyper ("High-Speed") mode | 0x01 | 0x8b | 0x0b | bool | `01 00` |
| Separate X/Y DPI enable | 0x01 | 0x8d | — | bool | `01 00` |
| Competitive mode = "20K FPS" / "TrackingMode" | 0x01 | 0x93 | 0x13 | bool | `01 00` |
| Paired-mouse query (shared receivers) | 0x00, target 0x01 | 0x8b (len 6, args [0x02]) | — | reply bytes 2-5 = paired VID, PID | n/a |
| Receiver LED | 0x02, target 0x00 | 0x84 | 0x04 | bool (Attack Shark only) | n/a |

Sources: [hid.ts L127-L177 (READ/PROFILE_READ/WRITE tables)](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L127-L177); [index.ts L250-L253 polling codes](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L250-L253); [codec.ts L24-L57 decoders](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/compx/codec.ts); [lamzu-inca-testing.md L71-L134](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)
- CONFIRMED: The Arbiter/Vancer web hub calls command 0x93 "TrackingMode" and its UI shows it as "20K FPS". The same command is LunaFury's "20 kHz Tracking Mode". — [MP/docs/vancer-akitsu.md L91-L94](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED: LAMZU's Aurora device table has these INCA fields: `PIDWired 0009`, `PIDWireless4K8K 0010`, `DPIMax 30000`, `PollingRateWired 125;250;500;1000`, `_8KDonglePollingRate 500;1000;2000;4000;8000`, `LOD 0.7;1;2`, `SleepTimeGrade 10s;30s;1min;5min;10min;30min`, `DPIMaxStageNum 5`. Flags `IsNewProtocol: 1`, `IsCompx: 0` are quoted for the Paro Aurora "under the same … protocol flags as the Inca". — [lamzu-inca-testing.md L136-L152](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md); [index.ts L167-L171](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L167-L171)
- CONFIRMED: Extended CompX commands exist on sister firmware (LunaFury, `XviUpdater` helper), with read/write pairs:
  - sensor **angle tuning**: page 0x01, 0x94/0x14, −30..+30°
  - "**Lightning trigger**" mode: page 0x00, 0x98/0x18, 0..2
  - **per-button debounce/latency**: page 0x00, 0x92/0x12, 19-byte layout `[profile,0,btn,0,ms,0,0,0,ms,0,0,0,20,0,0,0,20,0,0]`. L/R 0–15 ms, middle 1–30 ms. "The vendor writes the same latency into both timing fields", which INFERRED likely means press and release windows.
  - **wheel guard**: page 0x00, 0x99/0x19, 20–200 ms in 20 ms steps
  - LunaFury also has "button polling" separate from USB polling.
  - Sources: [MP/src/lamzu/lunafury.ts L1-L72](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/lunafury.ts); [MP/docs/lunafury-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lunafury-testing.md)
- CONFIRMED: There is an asynchronous **notification channel**. OpenMouse opens a sibling collection that declares input report ID 4 and listens for kinds 0x03/0x06/0x08. On CompX Glorious, report 0x04 on usage page 0xFFA0 emits `04 01 <stage+1> <dpiX be16> <dpiY be16>` on DPI button presses and `04 06 00/01` on link loss/up. — [hid.ts L91-L93, L250-L274](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L250-L274); [glorious-series-one-pro.md §2.5](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md)

### Inferences
- INFERRED: The INCA's MI_01 Col04 (0xFFA0) is that notification collection. A native Windows app can open MI_01&Col04 for input reports (link up/down, DPI changes) and MI_02 for commands.
- INFERRED: On Windows, open the device path containing `&MI_02` with `CreateFile`, then call `HidD_SetFeature`/`HidD_GetFeature` on a 65-byte buffer whose `buf[0]=0x00` is the report ID. This matches what was measured. hidapi `hid_send_feature_report`/`hid_get_feature_report` would also work.
- INFERRED: Write opcode = read opcode with bit 7 cleared. This holds for every pair in the table and is a strong pattern, but not guaranteed for unknown commands.
- INFERRED (**safety**): page 0x00 command 0x00 with arg 0xB0 is "set device mode → bootloader" on CompX nRF52840 firmware (§5). On a Glorious receiver, page 0 cmd 0x0a rewrites the RF ID, which unpairs the mouse. A third-party tool must allow-list commands and never "probe" low write opcodes on page 0. Probing should use **read** opcodes (≥0x80) only. An unsupported read answers `0xa2`.
- INFERRED: Whether "hyper mode" (0x8b), "competitive/20K FPS" (0x93) and the LunaFury extras (angle tune, per-button debounce, wheel guard, lightning) do anything on INCA firmware 0.0.0.19 is unknown. 0x8b and 0x93 *answered* a read on the INCA (`01 00`), so the firmware at least has handlers for them.
- INFERRED: No public source shows a raw PAW3950 register passthrough command. Settings such as frame rate, smoothing and LOD are only reachable through the firmware's own abstractions (0x93, 0x88, 0x8a, 0x89).

### Gaps
- No publicly captured INCA **write** frames. The write encoding is proven on sister CompX/LAMZU-protocol devices (§6), not on the INCA.
- Whether the INCA honours separate X/Y DPI writes, 0.7 mm LOD (it is in the vendor table), and the extended LunaFury command set is unknown.
- The exact meaning of byte 1 of the header (always 0) and the 0xa3 status is ambiguous between sources.
- I could not read LAMZU's own JS/EXE to enumerate any INCA-specific commands that might exist beyond these (see §4).

---

## 3. Shared OEM platform, and other open-source projects with LAMZU/CompX support

### Takeaway
LAMZU's protocol is the **CompX (Compx Technology) / "XVI" 64-byte feature-report protocol**. The same framing is used by WLMouse, CRDRAKO, Attack Shark (R5 Ultra/R6/R8), LunaFury, Vancer/Arbiter Akitsu, RAWM Leviathan V4 GT and Glorious Series One Pro (VID 0x258a). It is **not** the ATK/VXE/VGN/G-Wolves/Pulsar family, which uses 16-byte reports with ID 0x08 and a `0x55` sum checksum, nor MCHOSE (report IDs 0x11/0x12 on 0xFF01). The only substantial open-source implementations I found are OpenMouse's protocol library and `0zLloen/mouse-firmware-re` (CompX nRF52840 bootloader and firmware RE).

### Cited Findings
- CONFIRMED: The `src/compx/codec.ts` header reads "Shared page-command framing used by WLMouse and Lamzu receivers". `src/wlmouse/index.ts` line 1 is `export * from "../compx/codec.js"`. — [codec.ts L1](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/compx/codec.ts#L1)
- CONFIRMED: The LAMZU driver also serves CRDRAKO KO-ONE, LunaFury LUNA33/TYPE33, Attack Shark R5 Ultra/R6/R8, Vancer Akitsu, and RAWM Leviathan V4 GT, mostly under the CompX ODM VID 0x373e. Attack Shark's own "Core 2.0.7.9 (Config/xvi_models.xlsx)" lists models "on the same CompX platform". — [index.ts L31-L135](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L31-L135)
- CONFIRMED: "The Web HUB's mouse helper is the same XVI/CompX helper LunaFury ships. It sends report ID 0 with a 64-byte payload, `[status, 0, target, length, page, command, ...args]`, and waits for status `0xa1`." — [vancer-akitsu.md L46-L53](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED: Different families use different framing:
  - ATK: "value/checksum pair sums to 0x55"
  - VGN: `VGN_REPORT_ID = 0x08`, checksum `0x55 - sum`
  - G-Wolves: report 0x08, 16-byte, `0x55` sum
  - Pulsar: `PULSAR_CONFIG_REPORT_ID = 0x08`, 16-byte packet, `0x55` checksum
  - MCHOSE: usage page 0xFF01, report IDs 0x11/0x12
  - Ninjutso: report IDs 3/5/6
  - Sources: `src/{atk,vgn,gwolves,pulsar,mchose,ninjutso}/index.ts` in [mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol/tree/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src)
- CONFIRMED: `0zLloen/mouse-firmware-re` documents the "Compx / Sinowealth Nordic nRF52840 OEM platform (VID 0x258a)". It covers the resident USB HID ISP bootloader, the 2.4 GHz radio protocol and a passive sniffer, plus tools: `compx_usb_flasher.py` (probe, full read-back verifier, .hex programmer; Linux hidraw, with Windows via hidapi untested) and `compx_hex_tool.py`. Only the Glorious Series One Pro is documented so far. A companion project, `open-directional-dpi`, binary-patches the stock image. Licensing of vendor binaries: "No Proprietary Firmware Binaries Committed". — [mouse-firmware-re README](https://github.com/0zLloen/mouse-firmware-re)
- REPORTED: libratbag/Piper supported brands are listed as Logitech, ASUS, Glorious, ROCCAT and SteelSeries, with no LAMZU. — [itsfoss Piper article (search snippet)](https://itsfoss.com/piper-configure-gaming-mouse-linux)
- REPORTED: An E-YOOSO X-33 reverse-engineering write-up mentions a wireless mode enumerating as "Compx 2.4G Wireless Receiver", with a Linux hidraw control tool. — [mrpurple666.github.io](https://mrpurple666.github.io/projects/eyoosore/) (snippet only; not verified to be the same protocol)

### Inferences
- INFERRED: Code written for the INCA's CompX protocol will largely carry over to WLMouse and other CompX mice. That matters for the "PureSync/WLMouse inspiration" part of the brief: WLMouse's configuration surface sits on the same command set, so any WLMouse-only feature is either a firmware feature or a command the INCA firmware may not implement.
- INFERRED: Battery tray apps, OpenRGB and HeadsetControl almost certainly do not support VID 0x37B0. I could not verify this by code search (see Gaps).

### Gaps
- GitHub code search for "0x37b0"/"37b0"/"lamzu" could not be run: the GitHub API returned 403 in this session, and web search returned nothing relevant. Small personal repos (battery readers, Rust/Python tools) may exist undetected.
- OpenRGB, HeadsetControl and Home Assistant integrations were not checked directly.

---

## 4. LAMZU's official configurator (Aurora): WebHID? Protocol in the JS bundle?

### Takeaway
LAMZU's current configurator, "Aurora", is a **WebHID web app**. It was reportedly once also packaged as a desktop app, and OpenMouse quotes fields from an "Aurora desktop app" device table. I **could not download or inspect the bundle**: lamzu.com is blocked by this session's network policy. OpenMouse's authors did inspect the Aurora device table, and the CompX helper used by sister web hubs (Arbiter, LunaFury), and found the same framing.

### Cited Findings
- REPORTED: "LAMZU has moved towards a web driver called Aurora… connects through WebHID and therefore will… only work on Chromium-based browsers… The driver has also been offered as a packaged software… no longer the case… setting changes are saved live to the on-board memory, and the web driver is able to connect to both dongle and mouse." — [TechPowerUp LAMZU Maya X review p.7](https://techpowerup.com/review/lamzu-maya-x/7.html) (search summary; the page itself was blocked)
- REPORTED: The INCA is configured with "LAMZU's web-based Aurora software". — [RTINGS LAMZU Inca review](https://www.rtings.com/mouse/reviews/lamzu/inca) (search snippet)
- CONFIRMED (second-hand inspection of the vendor table): "The Aurora desktop app carries a device table with an `INCA` record… read only to confirm values". The fields are listed in §2. Lamzu's configurator `DeviceInitFilterVID` = `373E;37B0`. — [lamzu-inca-testing.md L11-L14, L136-L156](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)
- CONFIRMED: Sister vendor web hubs on the same platform expose their structure. Arbiter Web HUB v1.0.2.3 has `/Config/env-models.json` (device table), `/static/js/index-4718c809.js` ("HID helper class with the concrete feature-report packets") and `/static/js/index-d706f167.js` (settings page). — [vancer-akitsu.md L7-L16](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED: In the LunaFury web configurator (mouse.lunafury.games), "Report ID 0 is absent from received WebHID buffers (vendor hidIndex = 1)". This is a WebHID quirk: received buffers omit the report-ID byte. — [lunafury.ts L1-L4](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/lunafury.ts)

### Inferences
- INFERRED: Aurora likely uses a similar `Config/*.json` device table plus a CompX/XVI HID helper JS bundle. If lamzu.com is allowed, statically reading that bundle is the fastest way to confirm INCA-specific commands and the firmware-update packets. Example targets: an `XviUpdater`-like class, "DeviceBLPID", the 0xB0 page.

### Gaps
- The LAMZU Aurora web URL, bundle file names and SHA-256 hashes were not obtained (lamzu.com blocked). **Follow-up:** allow `lamzu.com` and the Aurora web host, then statically read the bundle for the firmware-update flow and the full INCA command list.

---

## 5. Firmware-update delivery over USB (bootloader/DFU)

### Takeaway
The INCA mouse and its 8K receiver have **separate DFU bootloader USB identities**: mouse 37B0:000A, 8K receiver 37B0:0002, per LAMZU's own Aurora table. The only publicly documented bootloader protocol on this OEM platform is the **CompX nRF52840 resident HID bootloader**:
- Enter it with application command page 0 / cmd 0x00 / arg 0xB0.
- Bootloader commands use "page" 0xB0: `GetBLFW 0x80`, `Erase 0x01`, `Program 0x02` (≤32 B, data XOR 0x55, big-endian address), `VerifyByAddress 0x83` (read-back), `Exit 0x04`.
- It uses a two-copy, fail-safe update scheme.
- It is documented for Glorious VID 0x258a only.

Whether the INCA's bootloader (VID 0x37B0, flagged `IsCompx: 0`) uses the same protocol is **unverified**.

### Cited Findings
- CONFIRMED (vendor-table based): "`0x000a`… Mouse DFU bootloader — **not a mouse**; `0x0002`… Receiver DFU bootloader… They do not speak this protocol and are excluded from the catalog on purpose." Aurora field names are `DeviceBLPID` and `Receiver4K8KBLPID`. The Paro Aurora's own BL ids are 0x0008/0x0004, and its "8K dongle shares 0x0002 with the Inca". — [lamzu-inca-testing.md L16-L28](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md); [index.ts L178-L183](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L178-L183)
- CONFIRMED: LunaFury's web configurator has "B032/B033/B054/B084 identities [that] are firmware-update bootloaders". Its packets come from an `XviUpdater` implementation, which suggests the web configurators on this platform carry their own updater. — [index.ts L36-L40](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/lamzu/index.ts#L36-L40); [lunafury-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lunafury-testing.md)
- CONFIRMED (Glorious CompX nRF52840, verified on hardware 2026-11):
  - **Entry**: `body[2]=deviceID(0), body[3]=0x01, body[4]=0x00, body[5]=0x00, body[6]=0xB0`. The firmware writes `0xA55AA55A` to `0x2003FFFC` and resets, and the device re-enumerates as `258a:2103`. On the receiver, the same packet with target 0 puts the **receiver itself** into its bootloader. Mode `0xa0` = RF test mode.
  - **Recovery chord**: holding Back+Forward+DPI while plugging in keeps the bootloader resident.
  - **Bootloader commands**:
    - `GetBLFW` (len 6, B0/80) → `b0 01 00 00`
    - `Erase` (B0/01) changes no flash
    - `Program` (len+5, B0/02, `[len≤32, addrBE32, data^0x55]`) writes to `addr+0x47800` (second copy) for `0x6000 ≤ addr < 0x4D800`
    - `VerifyByAddress` (0x20, B0/83) reads back from the second copy, XOR 0x55
    - `Exit` (B0/04, arg 01) copies the second copy over the app and resets, with **no image validation**
  - **Status bytes**: A1 OK, A2 fail/out of range, A3 unknown, A4 out of range.
  - **Constraints**: the second copy overlaps the settings pages, so images must end ≤ 0x36800. `UICR.APPROTECT` is enabled, so SWD backup needs a mass erase. The bootloader itself cannot be read over USB.
  - Sources: [MP/docs/glorious-series-one-pro.md §2.3, §2.4, §3](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md); [mouse-firmware-re bootloader-protocol.md §1-§2](https://github.com/0zLloen/mouse-firmware-re/blob/814bb58c3e0c0fd19ede39fafbcdaa9e3743a476/platforms/compx-nrf52/bootloader-protocol.md)
- CONFIRMED: A patched stock image (open-directional-dpi) "was flashed with `compx_usb_flasher.py` and verified on a retail unit, over the cable and through the 2.4 GHz receiver". The flasher "programs the vector-table block at 0x6000 last, and sends Exit only after every byte reads back correctly". — [mouse-firmware-re README](https://github.com/0zLloen/mouse-firmware-re)
- REPORTED: The INCA MCU is a **Nordic nRF52840**, with Bluetooth unused; the main switches are Omron D2FP-FN2 optical. — [TechPowerUp LAMZU Inca review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html) (search snippet; the page was blocked)

### Inferences
- INFERRED: Because the INCA is (reportedly) an nRF52840 running CompX-framed firmware with a separate DFU PID, it is *plausible* that its bootloader is a variant of the CompX resident HID bootloader. The `IsCompx: 0` / `IsNewProtocol: 1` flags and LAMZU's own VID suggest a newer or different firmware lineage, though. The Glorious entry packet, opcode set, address window and XOR key must **not** be assumed for 37B0:000A.
- INFERRED (**critical safety**): The "Glorious" bootloader's `VerifyByAddress` gives a read-back of the application *second copy*, which is the only known way to obtain a firmware backup over USB on this platform. If the INCA's bootloader matches, a backup is possible without a debugger. Unless that is confirmed, **no firmware-modification path has a verified backup/recovery procedure**. Entering the bootloader by accident (page 0 cmd 0x00 0xB0) during configuration probing is a real hazard. Recovery then depends on the official updater being able to reflash from that state.
- INFERRED: The receiver is separately updatable (BL PID 0x0002), so 8K-receiver timing changes would need receiver firmware patches too. These are not configuration.

### Gaps
- No public dump or analysis of INCA firmware 0.0.0.18/0.0.0.19, of LAMZU's updater packets, or of the 37B0:000A/0002 bootloader descriptors and commands.
- Whether the INCA bootloader exposes a read-back command (backup capability) is unknown.
- Whether LAMZU distributes firmware as files (.hex/.bin) or only inside the Aurora web app is unknown, because lamzu.com was blocked.

---

## 6. Settings through the 8K receiver (forwarding channel), latency and reliability

### Takeaway
Yes. The receiver exposes the same MI_02 feature channel and **relays packets with target 0x02 to the mouse over the radio**. Target 0x00 addresses the receiver itself. Reads through the INCA's 8K receiver are confirmed. Writes through an 8K receiver with read-back are confirmed on a sister CompX PAW3950 8K mouse. Relay latency is tens of milliseconds per exchange, with occasional link-drop retries. That is fine for configuration but not usable as a real-time data path.

### Cited Findings
- CONFIRMED (INCA): "Mouse target `0x02` and dongle target `0x00` both answer". The dongle firmware read returns its own version plus `37 b0 00 10`. On the receiver the mouse reported polling `0x40` (4000 Hz). Receiver and cable "genuinely run different families": `RATES_1K` wired, `RATES_8K` wireless. — [lamzu-inca-testing.md L59-L65, L73-L74, L130-L134](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/lamzu-inca-testing.md)
- CONFIRMED (Vancer Akitsu Medium 3950, CompX, 8K receiver, mouse fw 0.0.7.2 / receiver fw 0.0.7.0): "Through the receiver, I confirmed each of 500, 2000, 4000 and 8000 Hz by read-back… changed sleep (300 → 600 s), debounce (12 → 8 ms), angle snap, Motion Sync, Ripple Control and 20K FPS, confirmed each by read-back and restored it." "Motion Sync stayed on after the 8000 Hz write. The Web HUB turns Motion Sync off in its UI at 8000 Hz, but the firmware did not." "Settings I changed were still in place after a power cycle." On that dongle, target 0x00 "answered only the firmware read… and ignored every other command." — [vancer-akitsu.md L70-L124](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED (Glorious CompX receiver relay mechanics, hardware-verified):
  - The relay sends `body[3]+6` bytes over the radio in **8-byte chunks** and copies back the requested length. The rest of the buffer is stale.
  - `0xa0` = pending, `0xa4` = link down.
  - `0xa4` can be transient: a reply arrived at about 770 ms during a flash-page erase.
  - Link drops of 32–40 ms every ~0.5–1.8 s were seen on one host while idle (attributed to host USB SOF drift) and 0 on another host.
  - A request during a drop returns `0xa4` in 4 ms. A request cut by a drop returns `0xa4` after 128–248 ms, and a retry ~60 ms later succeeds.
  - **Downlink sequence-62 wrap bug**: duplicated chunks can replace the real reply, so verify the echoed page/cmd and retry.
  - Source: [glorious-series-one-pro.md §2.4](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md)
- CONFIRMED: The OpenMouse driver's retry schedule (30 ms × 3, then 300 ms, up to 12 polls) is tuned to wake a sleeping wireless mouse. — [hid.ts L81-L84, L1101-L1115](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L1101-L1115)
- CONFIRMED: A wired reply on Glorious arrived "after ~25 ms". — [glorious-series-one-pro.md §2.1](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md)

### Inferences
- INFERRED: Configuration traffic shares the radio link with motion reports. Polling the config channel continuously during gameplay could plausibly perturb 8K report timing. A performance tool should configure, verify, then go silent, and benchmark with no config traffic. This needs measurement on the INCA.
- INFERRED: The "same 1000 Hz, two codes" detail (0x01 vs 0x10) means the app must write the rate code for the active family: the 1K family on cable, the 8K family on the receiver.

### Gaps
- No measured round-trip latency or drop statistics for the INCA's 8K receiver relay.
- Whether the INCA receiver answers anything besides firmware at target 0x00 (link state 0x89, RF ID 0x8a, etc., as on Glorious) is not documented.

---

## 7. Read-back and verification capability

### Takeaway
Every configurable value in the main command table has a read opcode. OpenMouse's driver **always re-reads after writing and throws if the value differs**, so per-write verification is practical over both cable and receiver. Settings persist across power cycles (they are stored onboard). Firmware version and battery are read-only.

### Cited Findings
- CONFIRMED: Each setter writes then re-reads and compares. Examples: `setPollingRate` ("The mouse kept X Hz instead of Y"), `setFlag` for angle snap/motion sync/competitive/hyper/ripple, `setDebounceTime`, `setSleepTimeout`, `setLiftOffDistance`. `setDpi` reads the full stage table, modifies the active stage, writes the whole table, and re-reads it. — [hid.ts L787-L940](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L787-L940)
- CONFIRMED: "A fresh `readStatus()` afterwards matched the original settings" after write/restore cycles. Settings survived a power cycle. — [vancer-akitsu.md L113-L124](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/docs/vancer-akitsu.md)
- CONFIRMED: Not every CompX-family device can read everything back. On Glorious classic firmware, brightness "get" (`group 2, cmd 0x82`) actually *writes*. On ASUS/SteelSeries some settings are write-only. This shows read-back must be validated per command and per device. — [glorious-series-one-pro.md §2.5](https://github.com/OpenMouse-Project/mouse-protocol/blob/HEAD/docs/glorious-series-one-pro.md); [mouse-protocol README](https://github.com/OpenMouse-Project/mouse-protocol)
- CONFIRMED: LunaFury's DPI write path keeps a "DPI backup"/storage record and refuses to change stage count "without complete stored DPI data". This is an example of the defensive snapshot-then-write pattern. — [hid.ts L600-L632, L662-L687](https://github.com/OpenMouse-Project/mouse-protocol/blob/69cc6b9d3476b5c5914bbe3df3c4b4162640a303/src/drivers/lamzu/hid.ts#L600-L687)

### Inferences
- INFERRED: The INCA's verified read set (§2 table) is enough to implement "snapshot all settings → write → read back → diff → restore stock" without firmware changes. "Stock configuration restoration" can be implemented as a saved snapshot plus the vendor-table defaults: 5 stages, 1 mm LOD, 60 s sleep, 0 ms debounce, as observed.
- INFERRED: Read-back proves that a value was *stored*. It does not prove that the firmware *acts* on it (for example, whether "hyper mode" changes sensor frame rate). That needs external measurement: polling-interval histograms, click-latency rigs, and similar.

### Gaps
- No INCA-specific read-back after a write has been published yet. The first milestone should do this: change and restore one safe setting, such as LOD or angle snap, over cable and receiver.
- Whether a "factory reset" command exists on the INCA is unknown. ASUS has one in OpenMouse, but no CompX reset opcode was found.
