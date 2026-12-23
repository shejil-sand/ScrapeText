# ScrapeText

Press **Ctrl + Shift + T**, drag a box around any text on screen, and the text is on your clipboard.

It lives in the system tray, uses the OCR engine built into Windows, and needs nothing installed.

## Download

Get `ScrapeText.exe` from the [latest release](https://github.com/shejil-sand/ScrapeText/releases/latest),
or build it yourself (see Build below). Windows 10 or 11.

## Use

- Run `ScrapeText.exe`. A blue **T** icon appears in the tray.
- Press the hotkey (or left-click the tray icon, or run the exe again) and drag over the text.
- **Esc**, right-click, or switching to another window cancels.
- Right-click the tray icon for: Copy Last, Recent (last 10 captures), OCR Language, Change Hotkey,
  Keep Line Breaks, Show Notifications, Start with Windows, Exit.

Only one program can own a hotkey. If another tool already uses Ctrl + Shift + T, exit it or pick a
different combination under Change Hotkey.

`ScrapeText.exe --file picture.png [out.txt]` reads the text in an image file instead of the screen.

## Build

Double-click `build.bat`. It uses the C# compiler that ships with Windows (.NET Framework 4.8), so
there is nothing to install. Exit a running ScrapeText first, or the exe cannot be overwritten.

The compiler is the old C# 5 one, so the source avoids newer syntax such as `$"..."` and `?.`.

## Source

| File | What it does |
| --- | --- |
| `src/Program.cs` | Start-up, single instance, `--file` mode |
| `src/TrayApp.cs` | Tray icon, menu, global hotkey, the capture flow |
| `src/OverlayForm.cs` | The dimmed full-screen overlay and the selection box |
| `src/Ocr.cs` | Image preparation, Windows OCR call, turning the result into text |
| `src/Toast.cs` | The "Copied to clipboard" pop-up |
| `src/HotkeyDialog.cs` | The Change Hotkey window |
| `src/Settings.cs` | Settings file, hotkey names, Start with Windows registry entry |
| `src/Native.cs` | Win32 declarations |
| `make-icon.ps1` | Draws `app.ico` (delete `app.ico` and rebuild to regenerate it) |
| `app.manifest` | Per-monitor DPI awareness |

Settings are stored in `%AppData%\ScrapeText\settings.ini`. Capture history is kept in memory only.

More OCR languages: Windows Settings > Time & language > Language & region > add a language with
its "Optical character recognition" feature. It then shows up under OCR Language.

## License

MIT. See [LICENSE](LICENSE).
