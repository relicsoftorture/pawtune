# FwInspect: look at a firmware file without touching the mouse

FwInspect reads **one file you name**, prints a text report and exits. It never runs the file, never changes it, never talks to a mouse, receiver or the network, and writes nothing (redirect its output yourself if you want a file). It exists so the firmware question can be answered with facts from LAMZU's official package, without sending that package anywhere.

## Do this

1. Get LAMZU's official INCA firmware package: either from LAMZU's own website, or (confirmed working, no login) the three `.hex` files LAMZU's own web-based "LAMZU WEB HUB" loads from `https://www.lamzu.net/Config/fwfiles/INCA/` (`docs/research/notes/inca-firmware-analysis.md` has the exact file names and hashes already analysed this way, current as of 2026-12-18). Extract an archive first (a `.rar` needs 7-Zip or WinRAR; FwInspect recognises archives but does not open them). Do **not** run LAMZU's updater for this.
2. In PowerShell, in the folder holding `FwInspect.exe` (it comes in the **PawTune-App** and **PawTune-FwInspect** artifacts), run it on each file you got:

```powershell
.\FwInspect.exe "C:\path\to\the\file" | Out-File -Encoding utf8 report-1.txt
```

3. Open the report and look it over. It holds the file name (not the folder), the SHA-256, the size and a few short strings, nothing else. Send me the text, **not the file**.

Add `--blocks` to also list the entropy of every 4 KiB block.

## Comparing two firmware files

`FwInspect.exe --compare "fileA" "fileB"` prints whether two files are byte-identical, and if not, how they differ **structurally**: size, format, vector-table count and overall entropy. It never diffs the bytes against each other and never names an offset to change — that would be a step toward locating a patch target, which this tool does not do. Useful for comparing two LAMZU firmware versions, or the two MCU images inside the 8K receiver's package, without exposing anything more specific than those few numbers.

## What the report says

| Line | Meaning |
|---|---|
| Format | Intel HEX, raw binary, an archive (extract it first), a Windows program (an updater: it is only read, never run), or text |
| SHA-256 | the exact identity of the file; any patch would target one hash and nothing else |
| Entropy and the map | high everywhere (`#`) means encrypted or compressed, which blocks any patch; low and varied means plain code and data |
| Cortex-M vector tables | an ARM Cortex-M image starts with one; the offset inside the file shows where a raw image sits, including inside an updater program |
| USB ids | the INCA's vendor id 0x37B0 followed by one of its product ids, if the image carries its USB descriptor |
| Strings | version-like strings and a few keyword matches, at most 20 of each, each at most 60 characters |
| Reading | what those numbers mean for patching, labelled INFERRED |

## What it cannot say

- Whether a patch would work, or be safe. A readable image is the first of four gates (`docs/plan/`): the exact-hash target, the bootloader protocol learned from LAMZU's own updater, a successful stock re-flash on your unit, and your acceptance of the brick risk. None of the other three is met, so nothing is flashed whatever the report says.
- Anything about the receiver unless you run it on the receiver's file as well.
- (INFERRED) LAMZU may ship only an updater program with the image inside it. Run FwInspect on that program too: it is only read, and a vector table at an offset inside it would show where the image is.
