# Firmware modification feasibility: LAMZU INCA and Chinese-OEM wireless 8K mice (as of Dec 2026)

> Provenance: research note compiled 2026-12-16 for the PawTune feasibility study (cloud research session). Some hosts (lamzu.com, techpowerup.com, fccid.io, xbabtech.com, rtings.com, pixart.com and others) were blocked during research; facts from them come from search extracts and are marked REPORTED. Nothing was downloaded or flashed.

> Labels: **CONFIRMED** = primary documentation, or hardware capture plus a second independent source. **REPORTED** = one secondary or community source, including community hardware captures. **INFERRED** = my reasoning from the cited facts.

## Q1. Prior art: custom or patched firmware for Chinese-OEM / premium wireless mice

### Takeaway
The most relevant prior art is the OpenMouse project's November 2026 documentation of the **resident CompX bootloader on an nRF52840 mouse** (Glorious Series One Pro). It shows a patched application flashed over USB with no probe and no signature check, then the official image restored. The INCA uses the same CompX configuration framing and lists DFU bootloader PIDs. Other open-firmware routes (ZMK "UFA", Keychron ZGM, QMK/Ploopy) either need an SWD probe or target other hardware.

### Cited Findings
- **CompX resident bootloader, patched over USB (REPORTED, community hardware test, 1 unit):** On the Glorious Series One Pro the bootloader is described as "Compx nRF52840". Entry is a "set device mode 0xb0" packet: firmware writes `0xA55AA55A` to SRAM and calls `NVIC_SystemReset()`, and the PID changes from `258a:2018` to `258a:2103` ("Glorious bootloader"). Commands are `Program` (0x02, up to 32 bytes, XOR 0x55 on the wire, accepted for `0x6000 <= addr < 0x4D800`, staged at `addr + 0x47800`) and `Exit` (0x04, copies the staged span to 0x6000, marks it valid, resets, and "Performs no image validation"). The page documents no signature check and no encryption. Hardware test: "All five were exercised on the wired mouse, ending in a verified flash of a patched build of the v1.0.0.0 application; the official image was then restored the same way, read back and booted." Dated 2026-11-19, one retail unit, wired only. The receiver bootloader was "not seen on USB". — [OpenMouse mouse-protocol: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **The INCA uses the CompX framing (REPORTED, community capture):** "The Inca uses the existing CompX framing unchanged." Header is status/reserved/target/length/page/command, with status `0xa1` meaning OK. Mouse target is `0x02` and dongle target is `0x00`. The config channel is MI_02 (usage page 0xffff, feature report ID 0, a 65-byte buffer = report ID + 64-byte CompX packet). VID `0x37b0` is "not the shared CompX ODM ID `0x373e`" used by other Lamzu/CRDRAKO/Attack Shark products. — [OpenMouse: lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **INCA bootloader identities exist (REPORTED, vendor table only):** "Mouse DFU bootloader PID `0x000a` and receiver DFU bootloader PID `0x0002`", taken from the vendor configurator's table and not observed on hardware. They are described as the identities the devices take "while firmware is being flashed". — [OpenMouse: lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **OpenMouse has a shared LAMZU/CompX driver (REPORTED):** The `lamzu` family covers "Lamzu / CRDRAKO / Attack Shark / LunaFury", and "LunaFury uses the shared Lamzu/CompX driver". The repo is AGPL-3.0, uses WebHID, and has a Bridge app for native HID. — [OpenMouse mouse-protocol README](https://github.com/OpenMouse-Project/mouse-protocol); [OpenMouse README](https://github.com/OpenMouse-Project/openmouse)
- **ZMK on commercial nRF52840 mice, "Project UFA" (REPORTED):** "Theoretically any mouse based on nRF52833/nRF52840 + PAW3395/PMW3610 can work." Confirmed models are VGN F1 MOBA, VXE R1 Pro and Zaopin z2. "Flashing requires a hardware programmer (for example, J-Link or ST-Link with SWD support)" through VDD/GND/DIO/CLK pads, and the process includes "Erase the chip". It warns that the PAW3395 is rated to 2.1 V while many programmers supply 3.3 V, which "could damage the sensor". It says "Nuvoton M483 is currently not supported by ZMK" and that "CompX-based dongles are incompatible". It recommends a Nordic nRF52840 Dongle (PCA10059) as the receiver, which is not 8K. — [aroum/ufa](https://github.com/aroum/ufa)
- **Keychron ZGM (REPORTED):** "Open source gaming mouse firmware built on Zephyr RTOS", GPL-3.0. The README says "This repository is currently in its early setup phase". It names no MCU or polling rate and has no flashing guidance yet. — [Keychron/zgm](https://github.com/Keychron/zgm). Press coverage says it is scheduled first for the Keychron G6 HE, with an official launch aimed at Q1 2027. — [Notebookcheck](https://www.notebookcheck.net/Keychron-reveals-open-source-mouse-firmware-for-new-magnetic-switch-gaming-mouse.1354378.0.html); [TechSpot](https://www.techspot.com/news/113289-keychron-building-open-source-gaming-mouse-firmware-maximize.html)
- **Nordic nRF Desktop reference (CONFIRMED, vendor doc):** This is Nordic's open reference gaming mouse on nRF52840. Its LLPM BLE mode reaches 1 ms (1000 Hz) at best, which is not a template for 8K. — [Nordic nRF Desktop](https://www.nordicsemi.com/Products/Reference-designs/nRF-Desktop)
- **Older prior art (REPORTED, search snippets only, pages blocked):** Hackaday's 2017 "Injecting code into mouse firmware should be your next hack". The 8051enthusiast "Reverse Engineering Firmware (in Mice)" write-up on SinoWealth 8051 mice. Ploopy (QMK, open hardware). A Gwolves open-source nRF52840 mouse is mentioned on Nordic DevZone. — [Hackaday 2017](https://hackaday.com/2017/07/29/injecting-code-into-mouse-firmware-should-be-your-next-hack); [8051enthusiast](https://8051enthusiast.github.io/2020/04/14/001-USB_Firmware.html); [TechPowerUp Ploopy review](https://techpowerup.com/review/ploopy-mouse/6.html); [DevZone Gwolves thread](https://devzone.nordicsemi.com/f/nordic-q-a/85252/how-to-compile-firmware-and-upload-firmware-to-the-opensource-gwolves-mouse)
- **Community debounce research (REPORTED):** A community document describes firmware debounce concepts and test methods using QMK terminology, and notes it is "not guaranteed 100% accurate". — [Chroma debounce doc (Google Docs)](https://docs.google.com/document/d/1BVQPBEpF3gRLZFOt3E5n6J2cbsEbwO4ZJ6fv2TC6qT0/export?format=pdf)

### Inferences
- **INFERRED:** If the INCA's mouse bootloader (PID 0x000a) is the same CompX resident bootloader documented on the Glorious unit, a probe-free path to patch the INCA *mouse application* likely exists. This rests on shared CompX framing, the same MCU family (nRF52840), and a vendor-table DFU PID. The match is **unverified**: bootloader versions, entry packets, address ranges, the XOR key and the flag-page layout can all differ between ODM customers.
- **INFERRED:** No public custom or patched firmware specific to LAMZU (or ATK, VXE, MCHOSE, Pulsar, Ninjutso, Finalmouse, Endgame Gear, Zowie) turned up. The INCA would be a first.
- **INFERRED:** The ZMK/UFA route is unsuitable for this user. It needs an SWD probe, erases the stock firmware irreversibly (APPROTECT prevents saving it), and loses wireless 8K because the CompX 8K dongle is incompatible.

### Gaps
- No evidence on whether the INCA's bootloader accepts unsigned images, and none on its address map or entry command.
- Endgame Gear XM1 community firmware mods, Finalmouse firmware mods and "polling unlock" firmware: no reliable sources found.
- The Hackaday, 8051enthusiast and Ploopy pages could not be fetched (host blocked), so their details are not verified here.

## Q2. Typical MCUs in 8K wireless mice and receivers, and their bootloader/DFU security

### Takeaway
The INCA mouse is reported to use a Nordic nRF52840, a USB **full-speed** device that cannot exceed 1000 Hz over USB. Wireless 8K therefore depends on a receiver with a separate **USB high-speed** MCU (for example WCH CH32V305, Nuvoton M483 or Artery AT32F405) plus a radio chip. On the CompX platform, security comes from APPROTECT (blocks SWD readback) rather than signed DFU. The documented CompX bootloader does no image validation.

### Cited Findings
- **INCA MCU = nRF52840 (REPORTED):** A TechPowerUp teardown (search snippet; the page itself was blocked) reports the MCU as a Nordic nRF52840 with Bluetooth unused, on a thin main PCB. — [TechPowerUp LAMZU Inca review p.4](https://www.techpowerup.com/review/lamzu-inca/4.html)
- **nRF52840 specs (CONFIRMED):** Arm Cortex-M4F at 64 MHz with a full-speed (12 Mbps) USB 2.0 controller. — [Nordic nRF52840](https://www.nordicsemi.com/Products/nRF52840)
- **USB timing limits (CONFIRMED, multiple docs):** Full-speed interrupt endpoints poll at 1 ms to 255 ms. High-speed endpoints can poll every 125 µs (one microframe). 8 kHz is only possible on a high-speed link with bInterval = 1. — [Arm MDK USB concepts](https://arm-software.github.io/MDK-Middleware/main/USB/USB_Concepts.html); [Microchip USB frames](https://developerhelp.microchip.com/xwiki/bin/view/applications/usb/how-it-works/frame/); [NXP community thread](https://community.nxp.com/t5/i-MX-RT/High-speed-USB-audio-interrupts-should-occur-every-125uS-right/m-p/1247594)
- **INCA wired polling is 1000 Hz (REPORTED, hardware capture):** Polling reads "`0x40` = 4000 Hz wireless; `0x01` = 1000 Hz wired". Firmware reads "dongle 0.18, mouse 0.18". — [OpenMouse: lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **Example CompX-ecosystem 8K dongle MCU (REPORTED):** In OpenMouse's Hitscan identity notes the model record lists `MM = NRF52840` and `D4M = CH32V305`. The field meanings are not explained. — [OpenMouse: hitscan/HID-IDENTITY.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/hitscan/HID-IDENTITY.md)
- **Other 8K dongle architectures (REPORTED):** Endgame Gear XM2w, OP1W 4K V2 and Darmoshark 4K/8K dongles use "nRF52820 plus a Nuvoton M483". — [aroum/ufa](https://github.com/aroum/ufa). The RAWM Leviathan V4 uses "a Nordic nRF54L15 for wireless communication ... alongside an Artery AT32F405 for USB high-speed PHY" (search snippet). — [TechPowerUp RAWM Leviathan V4 p.4](https://www.techpowerup.com/review/rawm-leviathan-v4/4.html)
- **nRF54L15 + PAW3950 in 2025–2026 8K mice (REPORTED, vendor or preview sources):** Examples include Akko Dash Ultra, WALLHACK M-001 and Rapoo VT2 Max Gen-2. — [Guru3D WALLHACK](https://www.guru3d.com/story/wallhack-m001-gaming-mouse-uses-magnesium-shell-and-replaceable-batteries/); [Rapoo collection](https://shop.rapoo.com/collections/nordic-54l15-gaming-mouse); [eweadn blog](https://www.eweadn.com/blogs/news/nordic-54l15-vs-52840-gaming-mouse-chip-comparison)
- **nRF52840 APPROTECT (CONFIRMED, Nordic docs):** Build codes Dxx and earlier use hardware-only access port protection. Fxx and later use hardware plus software. On rev 3 (Fx0), "The debug interface will be locked by default after reset even if allowed in the UICR, and will not be open until NRF_APPROTECT->DISABLE". Nordic says protection can be cleared by ERASEALL, which erases flash. — [Nordic IN-141](https://infocenter.nordicsemi.com/pdf/in_141_v1.1.pdf?cp=5_0_2_9); [nRF52840 PS](https://docs.nordicsemi.com/r/bundle/ps_nrf52840/page/dif.html); [DevZone APPROTECT thread](https://devzone.nordicsemi.com/f/nordic-q-a/124416/authenticated-debug-access-approtect)
- **APPROTECT is enabled on a CompX nRF52840 mouse (REPORTED):** "`UICR.APPROTECT` is enabled (`0xFFFFFF00`), so SWD cannot back up the chip without mass-erasing the bootloader." — [OpenMouse: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **APPROTECT bypass needs glitching hardware (CONFIRMED):** CVE-2020-27211 / LimitedResults (2020) bypassed APPROTECT on nRF52840 with a boot-time voltage glitch. It needed capacitors removed, a home-made glitcher and an oscilloscope (or an ESP32 tool that blind-searches the delay), and must be repeated after every reboot. A write-up says Rev 3 silicon mitigates it; I could not verify that against Nordic's advisory. — [Black Hat EU 2020 slides](https://i.blackhat.com/eu-20/Wednesday/eu-20-LimitedResults-Debug-Resurrection-On-nRF52-Series.pdf); [NVD CVE-2020-27211](https://nvd.nist.gov/vuln/detail/CVE-2020-27211); [Hackster: ESP32 nRF52 tool](https://www.hackster.io/news/aaron-christophel-s-open-source-tool-unprotects-reads-and-flashes-any-nrf52-from-an-esp32-94d457b5a885); [dev.to write-up](https://dev.to/cverports/cve-2020-27211-voltage-glitching-the-nordic-nrf52-how-a-zap-resurrected-the-debugger-4603)
- **Nordic Secure DFU, if a vendor used it (CONFIRMED, Nordic SDK docs):** The init packet is signed (ECDSA_P256_SHA256 or ED25519) and the bootloader holds the public key. Buttonless DFU enters the bootloader by writing a reserved value to GPREGRET and resetting. — [nRF5 SDK DFU validation](https://docs.nordicsemi.com/bundle/sdk_nrf5_v16.0.0/page/lib_bootloader_dfu_validation.html); [Buttonless Secure DFU Service](https://docs.nordicsemi.com/r/bundle/nrf5_sdk_v17.1.1/page/service_dfu.html)
- **The CompX bootloader is not Nordic Secure DFU (REPORTED):** It enters via an SRAM magic `0xA55AA55A` plus soft reset, uses an XOR 0x55 wire transform, and "Performs no image validation". — [OpenMouse: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)

### Inferences
- **INFERRED, high confidence:** The INCA's wireless 8K path is mouse nRF52840 (proprietary 2.4 GHz) → receiver radio MCU → receiver USB-HS MCU → PC. The receiver probably contains **two** firmware-bearing MCUs. Receiver patching is therefore riskier and less documented than mouse patching.
- **INFERRED:** Sensor-to-MCU timing, debounce, motion sync, LOD/ripple register writes and the RF transmit schedule all live in the **mouse** nRF52840 firmware. Report pacing to USB at 8K lives in the **receiver** HS MCU. Most latency and tracking features of interest are mouse-side.
- **INFERRED:** Without a probe, APPROTECT means a byte-exact stock dump of the INCA is not expected to be possible. Glitching is out of scope for this user (soldering, capacitor removal and glitch hardware).

### Gaps
- The **INCA receiver chips are unverified**. No teardown was found. The CH32V305 / M483 / AT32F405 candidates come from other products.
- The INCA's nRF52840 build code (Dxx vs Fxx), and so its APPROTECT generation, is unknown.
- CompX's own silicon (e.g. "CX52850") was not found in any source. "CompX" here appears to mean an ODM firmware/protocol platform running on nRF52840.

## Q3. Can firmware be read back (backed up) over USB through the official protocol?

### Takeaway
A true full-flash backup of the INCA over USB is **not established**. The documented CompX bootloader's read command returns only the 0x55-XORed **staging copy** in a bounded range, and APPROTECT blocks SWD. Realistically, "firmware backup" means archiving the official LAMZU update packages with hashes, recording every readable setting, and (if the CompX read-back works on the INCA) capturing the staging region.

### Cited Findings
- **Read-back is limited (REPORTED):** `VerifyByAddress` (0x83) returns up to 32 bytes, XORed with 0x55, read from `addr + 0x47800`, for `0x00006000`–`0x0004D7FF`. Other addresses return `0xA2`. "Reads come from the second copy, not the live application." The bootloader region (0x0000–0x5FFF) was read "by a method the page does not describe". — [OpenMouse: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **Settings share flash with the staging area (REPORTED):** "The second copy (`0x4D800`–`0x94FFF`) overlaps the settings pages at `0x7E000`, `0x8B000`, and `0x8C000`." — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **The INCA config protocol exposes settings reads (REPORTED, hardware capture):** Firmware version, battery, polling, debounce (0 ms), motion sync / angle snap / ripple / hyper / separate axes / competitive (all 00), LOD (`0x01` = 1 mm), sleep (60 s), and DPI stages 400/2000/1600/3200/6400. "Writes are entirely uncaptured." — [OpenMouse: lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **ZMK guidance on backups (REPORTED):** It says "try to save the original firmware using nRF Connect" before erasing. That requires SWD access with APPROTECT disabled. — [aroum/ufa](https://github.com/aroum/ufa)

### Inferences
- **INFERRED:** A realistic backup has four layers. (1) Archive the vendor updater packages and extracted images with SHA-256 hashes. (2) Snapshot every readable setting through the CompX protocol (needed for "stock configuration restoration"). (3) If the INCA bootloader matches, read back the staging region, accepting that it may hold the last flashed image rather than the running one. (4) Record version strings for both mouse and receiver.
- **INFERRED:** Flashing through the staging area may overwrite settings pages, so settings must be snapshotted before any flash and re-applied afterwards.

### Gaps
- Whether the INCA's mouse bootloader exposes `VerifyByAddress`, and over which range, is unverified.
- Whether LAMZU's updater images are XOR-obfuscated, encrypted, signed or plain Cortex-M vector tables is **unknown**. The packages could not be downloaded (lamzu.com blocked, plan mode). SHA-256 hashes, entropy and vector-table checks are still outstanding.

## Q4. Recovery: hardware-entry bootloader, LAMZU tools, brick reports

### Takeaway
The documented CompX bootloader has a two-copy staging design (an interrupted flash is safe) and a hardware button chord at power-up that forces the bootloader. It does not validate images, so a complete-but-bad image boots, and recovery then depends on the chord. No INCA-specific recovery chord, recovery tool or brick report was found.

### Cited Findings
- **Two-copy safety (REPORTED):** "an interrupted flash leaves the running application untouched and an interrupted `Exit` finishes automatically at the next power-up." — [OpenMouse: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **Hardware recovery chord on that unit (REPORTED, verified 2026-11-19):** "Back + Forward + DPI held while plugging USB in with the switch off." — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **No validation (REPORTED):** `Exit` "Performs no image validation", so a bad image can be marked valid. — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **Bootloader write protection (REPORTED):** `Program` is only accepted for `0x6000 <= addr < 0x4D800`, so the bootloader region below 0x6000 is not writable through this path. — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **Image size limit (REPORTED, internally inconsistent):** "flashed images must end at or below `0x00036800` (`194 KiB`)". 0x36800 is actually 218 KiB, so the figure needs checking. — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **Dangerous receiver commands (REPORTED):** On that platform, receiver-local mode `0xb0` and command `0x0a` ("rewrites RF ID, unpairs the mouse") are flagged "Dangerous". — [same source](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)
- **LAMZU's official update flow, other models (REPORTED, search snippets; pages blocked):**
  - For Maya X there is a separate mouse upgrade tool and 8K receiver upgrade tool, and the dongle update completes when "pass" appears. Keep only one LAMZU mouse and one 8K dongle connected. — [LAMZU FAQ Maya X update](https://lamzu.com/blogs/faq/how-do-i-use-the-maya-x-firmware-update-tools)
  - The Maya tools page lists 1K/4K receiver firmware and driver 1.4.0.4, and says pairing needs a second (non-LAMZU) mouse. — [LAMZU Maya tools](https://lamzu.com/pages/maya-tools)
  - A Fnatic/LAMZU-software help page says not to unplug the mouse during an update. — [Fnatic help](https://help.fnatic.com/support/solutions/articles/77000554469-how-to-update-mouse-and-receiver)
- **Analogous brick and recovery reports from other brands (REPORTED):** Razer Viper 8K users recovered by holding left + right + scroll while plugging in to enter the bootloader, then re-flashing. Other Razer users had no fix and needed an RMA. Logitech recommends re-running its Firmware Update Tool. — [Razer Insider Viper 8K](https://insider.razer.com/questions/2320); [Razer Insider DeathAdder V3 Pro](https://insider.razer.com/razer-support-45/my-deathadder-v3-pro-bricked-after-a-falling-firmware-update-89003); [Logitech hub](https://hub.sync.logitech.com/mx-master-3s/post/mouse-or-keyboard-stopped-working-during-firmware-update-and-blinks-red-Oc0sCIk4Lg7BwnK)

### Inferences
- **INFERRED brick-risk model for the INCA mouse, if the CompX bootloader matches:**
  - An interrupted transfer is low risk (two-copy design).
  - A bad image is medium risk. It is recoverable only if the hardware chord works before the application runs.
  - Bootloader corruption via USB is low risk (range-guarded), but **unrecoverable without a probe** if it happens.
  - The receiver is a higher, unquantified risk: two MCUs, a bootloader never seen on USB, and RF-ID-rewriting commands.
- **INFERRED:** Any patching tool must refuse to write until (a) the INCA's hardware recovery chord is found and verified with the **stock** image, and (b) re-flashing the official image is shown to work end to end.

### Gaps
- No INCA-specific recovery chord, LAMZU recovery tool, or LAMZU/INCA brick report was found. Reddit and MouseReview were not reachable through search results.
- The INCA's update packages and their bootloader-entry behaviour were not inspected.

## Q5. Legal, warranty, and anti-cheat considerations

### Takeaway
EU law (Directive 2009/24/EC Art. 6) permits decompilation that is indispensable for interoperability, under strict conditions. The US §1201(f) text could not be fetched. Opening the device or flashing modified firmware will plausibly void the warranty, but no LAMZU warranty text was retrieved. No official anti-cheat source addresses custom mouse firmware. Current systems such as FACEIT focus on behaviour and blocked drivers, and vendor-blog claims about firmware-triggered bans are speculation.

### Cited Findings
- **EU Art. 6 (CONFIRMED, statute text):** A lawful user may reproduce and translate code without authorisation where "indispensable to obtain the information necessary to achieve the interoperability of an independently created computer program", limited to the necessary parts and to information not "readily available". The information may not be used for other goals, for a "substantially similar" program, or in ways that "unreasonably prejudice the right holder's legitimate interests". — [Directive 2009/24/EC Art. 6](https://www.legislation.gov.uk/eudr/2009/24/article/6)
- **Possible EU update (REPORTED):** A 2025 Commission non-paper discusses updating Directive 2009/24, including Art. 6. It is a discussion document, not law. — [Interoperable Europe non-paper](https://interoperable-europe.ec.europa.eu/sites/default/files/discussion/attachment/2025-05/Non-paper%20PES%202025-05-09%20on%20updating%20Directive%202009-24-EC%20v01.pdf)
- **FACEIT (CONFIRMED, official):** Human Input Detection judges in-game behaviour, not software, and is weighed with other anti-cheat signals before a ban. FACEIT also blocks drivers with known vulnerabilities. — [FACEIT HID FAQ](https://support.faceit.com/hc/en-us/articles/28929483475612-Human-Input-Detection-FAQ); [FACEIT blocked drivers](https://support.faceit.com/hc/en-us/articles/360014237259--Forbidden-driver-error-message-and-blocked-drivers)
- **Riot Vanguard (REPORTED):** Riot blocked most DMA cheat firmwares (SATA/NVMe), which is not mouse firmware. — [PC Gamer](https://pcgamer.com/hardware/vr-hardware/riot-taunts-would-be-hackers-using-physical-hardware-to-cheat-congrats-to-the-owners-of-a-brand-new-usd6k-paperweight). An unconfirmed claim says Arduinos have been detected since about 2021–22. — [Esports Heaven](https://www.esportsheaven.com/?p=9679)
- **Vendor-blog speculation (REPORTED, low reliability):** One vendor blog says the risk comes from "custom, unverified firmware or third-party 're-mapping' tools that alter the USB device descriptors". — [Attack Shark blog](https://attackshark.com/blogs/knowledges/budget-firmware-false-positives-anti-cheat-bans)

### Inferences
- **INFERRED:** Keep USB descriptors, VID/PID and HID report formats byte-identical to stock. Add no input injection, macros-as-aim or filter drivers. This minimises anti-cheat exposure. A host-side kernel filter driver is a bigger anti-cheat and signing risk than on-device firmware changes.
- **INFERRED:** Patching and redistributing LAMZU's binary is a copyright question separate from interoperability decompilation. Distributing *binary diffs* applied locally to the user's own copy is the lower-risk pattern.

### Gaps
- US DMCA §1201(f): the statute page was blocked, so it is not quoted here.
- LAMZU warranty terms were not retrieved.
- No Vanguard, EAC or BattlEye primary statement on modified mouse firmware was found.

## Q6. Which firmware-level features are commonly modifiable, configurable versus patch-only

### Takeaway
Many target features are already exposed as CompX configuration commands on the INCA (polling, debounce, motion sync, ripple, angle snap, LOD, sleep, competitive/hyper mode). These should be used **before** any patching. Debounce/release algorithms, sensor register init beyond exposed options, RF timing and idle-wake behaviour would need firmware patches. No public documentation of those internals exists for the INCA.

### Cited Findings
- **CompX/LAMZU command set (REPORTED, OpenMouse driver source):**
  - Pages: device 0x00, profile 0x01, dongle 0x02. Targets: dongle 0x00, pairing 0x01, mouse 0x02.
  - Reads: polling (profile 0x80), debounce (device 0x88), LOD (profile 0x88), motion sync (0x89), ripple (0x8a), hyper (0x8b), angle snap (0x84), separate axes (0x8d), competitive (0x93), sleep (device 0x87), firmware (0x81), battery (0x83).
  - Writes: polling 0x00, debounce 0x08 (device page), LOD 0x08 (profile page), motion sync 0x09, ripple 0x0a, hyper 0x0b, angle snap 0x04, competitive 0x13, sleep 0x07.
  - LOD encoding: Low 0x87, Medium 0x01, High 0x02.
  - Source: [OpenMouse src/drivers/lamzu/hid.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/drivers/lamzu/hid.ts)
- **INCA writes are unverified (REPORTED):** "every setter this driver inherits is still unproven on an Inca." — [OpenMouse: lamzu-inca-testing.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/lamzu-inca-testing.md)
- **Packet framing (REPORTED):** 64-byte packets, report ID 0, 6-byte header. Statuses: 0x00 request, 0xa0 pending, 0xa1 ok, 0xa2 unsupported, 0xa3 busy. LOD values with bit 0x80 set are tenths of a mm. — [OpenMouse src/compx/codec.ts](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/src/compx/codec.ts)
- **CompX sensor config module (REPORTED, filename only):** A file `src/compx/paw3395-config.ts` exists in OpenMouse. Its contents were not read. — [OpenMouse mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol)
- **Patching demonstrated on CompX nRF52840 (REPORTED):** A "patched build" of the application was flashed and booted, but the page does not say *what* was patched. — [OpenMouse: glorious-series-one-pro.md](https://github.com/OpenMouse-Project/mouse-protocol/blob/main/docs/glorious-series-one-pro.md)

### Inferences
- **INFERRED, configurable now via CompX protocol:** Polling rate (including 8K), press debounce (ms), motion sync on/off, ripple on/off, angle snap, LOD Low/Med/High, sleep timeout, DPI stages, competitive/hyper modes. Each needs INCA write-capture verification and before/after measurement.
- **INFERRED, firmware patch only:** Release-debounce asymmetry and eager/defer algorithm choice; motion-sync phase offset; PAW3950 register init beyond the exposed LOD/ripple options (frame-rate mode, rest-mode timings); RF retransmit and channel-hopping policy; idle/rest wake latency timers; receiver-side report pacing.
  - All require disassembling an nRF52840 Cortex-M4 application with no symbols.
  - Without SWD, iteration is slow: each test is a full flash cycle with brick risk.
- **INFERRED:** The PAW3950 datasheet is NDA-only (not researched here). Register-level patching would rely on values observed in the stock image or from other OEM codebases.

### Gaps
- No public map of the INCA application firmware (no symbols, no disassembly write-ups).
- The PAW3950 register documentation is not public. This assumption was not verified in this session.
- The meaning of "hyper mode" and "competitive mode" on the INCA is unverified.

## Summary for the report writer (in-scope recommendations)
- **Realistic without a probe:**
  - (1) Full use of the existing CompX config protocol: high value, low risk.
  - (2) Static analysis of official LAMZU update images on the PC.
  - (3) Possibly a mouse-side patch through the CompX resident bootloader, **gated** on verifying on the INCA: the bootloader entry, read-back, a stock re-flash and a hardware recovery chord.
- **Not realistic without hardware:**
  - Byte-exact stock dump (APPROTECT).
  - Bootloader replacement or ZMK (needs SWD).
  - APPROTECT bypass (glitching).
  - Receiver firmware modification is technically similar but higher risk and should be last.
- **Outstanding static-inspection task (not done):**
  - Download the INCA mouse and 8K receiver updater packages into a new, empty working folder.
  - Record SHA-256 hashes.
  - Look for embedded images: an XOR-0x55 layer, entropy, and a Cortex-M vector table (SP 0x2000xxxx, odd reset vector in 0x6000+ range).
  - Requires lamzu.com to be allowed in the session's network settings and plan mode to be off.
