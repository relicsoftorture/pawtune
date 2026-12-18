# Testing PawTune on your INCA: the ordered script

Do the steps in order. Stop at the first failure and send the evidence listed at the end; don't try to work around it. Nothing here needs hardware tools. I'd allow roughly 40 minutes (my estimate).

The first run covered the cable connection, the unlock, angle snapping, polling rate and Motion Sync. If you keep your data folder, `verified.json` carries those badges over, so concentrate on what has not been run: sleep, debounce, lift-off, DPI, Ripple, Hyper, Competitive, one real change with **Restore stock**, the receiver, the Latency page, speed consistency and the other benchmarks.

**Before you start**

- Close LAMZU Aurora and any game. Charge the mouse.
- Optional but recommended: run the read-only [Probe](probe.md) once, so you know reads work on your firmware (0.0.0.19) before any write.
- Run `PawTune.exe` from the **PawTune-App** artifact. If it will not open at all, that is the first thing to report, with a screenshot of any error.

## 1. Cable first

The cable has no radio link or sleep timer, so a failed read-back is the setting's fault and not the link's.

1. Plug the cable in. Unplug the receiver if you can.
2. **Device** page: press **Detect again**. The **Wired (USB cable)** card should list it. Press **Connect** on that card.
3. Expect: firmware `0.0.0.19`, **Stock snapshot** saved. Screenshot the page.

## 2. Latency page (reads nothing, sends nothing by itself)

1. Open **Latency**. Expect: a verdict line at the top, and one row per setting below it, each with a badge (Good / Worth testing / Info), what the mouse holds now, why, and a **Test it** button. Screenshot it.
2. Press **Test it** on **Polling rate**: it should open **Benchmark** with the Compare box already on "Polling rate" and the A/B values preset. Go back to **Latency**.
3. This page writes nothing until you press **Apply** on a row that offers it (only once a concrete, safe suggestion exists); that write goes through the same read-back/undo path as every Tune row. If an Apply button is present, you may try it here or wait for step 5 below — either way, note which setting and screenshot the result.

## 3. Unlock

1. **Tune**, "Unlocking changes": press **I understand**.
2. Press **Run self-test** (angle snapping). Expect a green "Verified" message and the other settings unlocking.
3. If it fails, stop: that means the write path does not work as documented on your firmware. Send the evidence.

## 4. Verify each setting

On each row press **Verify** (it changes the value slightly, reads back, puts the original back and reads that back). Do them in this order, one at a time, and note the message:

1. Sleep timeout
2. Click debounce
3. Polling rate (cable: 125 / 250 / 500 / 1000 Hz only)
4. Lift-off distance
5. Motion Sync
6. Ripple control
7. DPI stages (first stage moves by 50 and back)
8. Hyper mode, then Competitive mode, last and optional: their meaning isn't documented

A row that verifies gets a **Verified** or **Stored only** badge. Any "Self-test failed", "Rolled back" or "Rollback failed" message is a result, not a mistake: screenshot it and carry on with the others. If you ever see **Rollback failed**, go to Profiles, **Restore stock...**, and read the preview before confirming.

## 5. One real change and a restore

1. Set **Click debounce** one step away from its current value (for example 3 ms to 4 ms) and press **Apply**. Expect "Applied", and the value shown on the mouse's row to match.
2. **Profiles**, **Restore stock...**: the preview should list exactly that debounce change. Confirm. Go back to **Tune** and check the original value is back.
3. **Profiles**: save the current settings as a profile, change polling rate, then apply the saved profile and check polling returns.

## 6. Repeat on the receiver

1. Unplug the cable, plug the receiver in, move the mouse to wake it.
2. **Device**: **Detect again**, then **Connect** on the **Wireless (8K receiver)** card. The notice you accepted earlier still counts, but the stock snapshot and the angle-snapping self-test are separate for this connection: check **Stock snapshot** shows saved, press **Run self-test** on **Tune**, then repeat step 4.
3. Polling rate on the receiver offers 500 / 1000 / 2000 / 4000 / 8000 Hz. Verify it last. Verify moves it one step and straight back, so it should not strand the mouse. If the mouse ever stops answering after a polling change: switch it off and on, re-plug the receiver, **Connect** again and use **Restore stock...** on the receiver. Restoring over the cable is **not** a known way back (INFERRED: the cable and the receiver may store polling separately), so don't rely on it; LAMZU's Aurora can also set the rate.

## 7. Benchmarks (receiver, cable unplugged)

Each test opens a small window: click it once, keep it in front and follow its instruction. A run that loses focus is discarded.

1. **Diagnostics**: **Run health check** (5 seconds, keep moving the mouse). Note the result and any hints.
2. **Benchmark**: **Stationary noise** (hands off the mouse), **CPI check** (you'll move a measured distance, so have a ruler), **Speed consistency** (swipe slowly at least 5 times in the first window, the same motion quickly in the second; no ruler needed), **Flick tail**, **Click and chatter**.
3. **Polling A/B**: compare 1000 Hz with 8000 Hz, 3 pairs of 10 seconds. It restores your setting afterwards. Keep moving the mouse in circles for the whole run: pauses over 100 ms are left out of the figures, and a run that is mostly still is repeated once. Read the verdict as "evenness of delivery", not as latency.
4. Screenshot each result and the **Saved runs** table.

## 8. Optional: the sister-mouse commands (Lab, read-only, cable first)

Four settings exist on LAMZU's sister mice and nobody has checked whether the INCA has them: sensor angle tune, lightning trigger, per-button debounce, wheel guard. This step only asks the mouse and shows the answer.

1. Connect by cable, accept the notice (step 3) and make sure **Stock snapshot** shows saved.
2. **Lab**, card "Sister-mouse commands (read-only)". Press **Read** on one command, read the dialog, confirm. Do them one at a time, top to bottom, and screenshot each result.
3. What the result means: "answered (status A1)" with bytes: the command exists on your firmware (the bytes are shown, not interpreted). "not supported (A2)": it doesn't. "no answer" with A3 or A4: busy or unknown, or the link is down; wake the mouse and try once more.
4. If a result says a setting changed, or "could not be read afterwards": stop. PawTune locks probing. Open **Safety**, **Profiles**, **Restore stock...**, and send the screenshot. A read once changed a setting on a different CompX mouse, so this is the case the before/after comparison exists to catch. It only sees settings PawTune reads; it cannot see anything else the mouse might have changed.
5. Nothing here writes. Whatever the answers, no sister-mouse write is added without a separate decision.

## 9. Send back

- Screenshots from steps 1 to 8 (the Lab results, with their status and hex bytes), especially every message that isn't a plain "Verified".
- **Safety** page, **Open data folder**, then send `journal.jsonl`, `verified.json` and the `benchmarks` folder from `%LOCALAPPDATA%\PawTune`.
- The `stock-*.json` files from `%ProgramData%\PawTune` (the settings your mouse held at first read).
- Anything that felt wrong: a slow click, a stutter, a window that would not close.

These files hold settings read from your mouse and PC facts such as the Windows build; look them over before sending.
