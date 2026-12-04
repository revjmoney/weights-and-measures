<h1 align="center">Weights and Measures</h1>

<p align="center"><b>A ruler and color picker for your screen. Every measurement certified.</b><br>
Program No. 10 from the <a href="https://github.com/revjmoney/office-of-useless-software">Office of Useless Software</a>. Bureau of Weights and Measures.</p>

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

<p align="center">By Rev. J. Money · <a href="https://jmscnc.com">jmscnc.com</a></p>

## Internal Affairs notice

Policy 5 of the Office of Useless Software states that reports of utility will be investigated. Internal Affairs has received a report concerning the Bureau of Weights and Measures. The report alleges that the Bureau measures things correctly, that the measurements are useful, and that it does not interrupt anyone.

The investigation is ongoing. Pending its outcome, the Bureau remains open. Every measurement is certified by Inspector No. 10, who has asked not to be named.

<p align="center"><img src="docs/img/sheet.png" width="700" alt="The measuring sheet: a box measured at 500 x 250 pixels, 400 x 200 logical at 125%, with the loupe and a certified readout"></p>

## How to measure

Press **Ctrl+Alt+M**, or click the ruler in the tray. Your monitors hold still while you measure (the Bureau measures a still picture of the screen, so nothing moves under you).

| To | Do |
|---|---|
| Measure a box | Drag from its first pixel to its last. A 100 pixel button reads 100. |
| Measure a distance | Click one point, then the other. Reads the distance, how far across and down, and the angle. |
| Read a color | Point at it. The loupe shows the pixels around the pointer, 9 times larger at 100%, with the measured pixel outlined. |
| Copy the color | **C** for hex (`#3A7BD5`), **R** for `rgb(58, 123, 213)`. A right-click copies the hex and leaves. |
| Copy the measurement | **Enter**, **M** or **Ctrl+C**: `1200 x 630 px (960 x 504 logical)` |
| Move one pixel | Arrow keys move the pointer 1 pixel, Shift+arrows 10. |
| Start over | **Delete** or **Backspace**. |
| Leave | **Esc**. |

**Physical and logical pixels.** Physical pixels are the real dots on the monitor, which is what an image file needs. Logical pixels are physical pixels divided by the monitor's scale (Windows Settings, Display, Scale). On a monitor at 125%, 100 physical pixels are 80 logical pixels. In a web browser at 100% zoom, logical pixels are CSS pixels. On a monitor at 100% the two are the same, so only one number is shown. A box that spans two monitors with different scales is measured in physical pixels only.

## Install

64-bit Windows 10 or Windows 11, with .NET Framework 4.5 or later, which they include. Nothing to download. Build it with the compiler Windows already has:

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

Then run `WeightsAndMeasures.exe`. It waits in the tray.

## What it really does to your PC

*This section is not a joke.*

- **Exit:** **Ctrl+Alt+Q** quits, and so does **Leave the Bureau** in the tray menu. Ctrl+Alt+Q is shared with the other programs from the Office of Useless Software: one press closes all of them. If a different program has taken the shortcut, Weights and Measures refuses to start.
- **Ctrl+Alt+M** is registered as a hotkey while the program runs. If another program already has it, the program still starts, says so, and measuring works from the tray icon. **Esc** is registered only while the measuring sheet is open.
- **The screen is read only while you measure.** Pressing Ctrl+Alt+M takes one still picture of each monitor, into memory. The sheet shows those pictures; colors are read from them. When the sheet closes, the pictures are thrown away. Nothing is ever saved to disk or sent anywhere.
- **The measuring sheet covers your monitors** until you press Esc or right-click. It takes the keyboard while open, so the keys above go to it and not to the program underneath. If another program comes to the front anyway, the sheet closes, so a still picture never hides a live desktop.
- **The arrow keys move the mouse pointer** by 1 or 10 pixels while the sheet is open (`SetCursorPos`). Nothing else about the pointer or Windows is changed.
- **The clipboard** is written only when you press a copy key. It holds plain text.
- **No mouse or keyboard hook, no sounds, no settings file.** Nothing is written anywhere, so there is nothing to clean up.
- **No network, no telemetry, no autostart, no installer, no admin rights.**
- Honors the Department of Quiet Hours (see the catalog's quiet protocol), catalog Id `WeightsAndMeasures`. The only thing it shows on its own is the short opening notice, which is skipped while quiet. Measuring is always something you asked for, so it always works.
- **Removal:** quit the program and delete it.

## Status

**Pre-release.** The automated tests pass with a simulated pair of monitors (one at 125%), fake screenshots with known pixels, and every window placed off-screen, including real mouse and key messages sent to the sheet windows. Screen capture was checked on a real two-monitor PC (one at 125%, one at 100% to its left): a test patch was read back at the exact pixel on both. The measuring sheet has not been opened on a real desktop yet.

```powershell
powershell -ExecutionPolicy Bypass -File .\Test.ps1
```

## Support

The Inspector does not accept gifts. Coffee is not a gift. Coffee is evidence.

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

For products that do something, visit **[jmscnc.com](https://jmscnc.com)**.

## License

[GPL-3.0](LICENSE). Copyright © 2026 Rev. J. Money, [jmscnc.com](https://jmscnc.com).
