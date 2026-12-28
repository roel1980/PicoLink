<img src="src/PicoLink/Resources/picolink.png" width="100" align="right" alt="PicoLink">

# PicoLink

Windows x64 desktop terminal for Raspberry Pi Pico. Built with .NET 10, .NET MAUI, CommunityToolkit.Mvvm and System.IO.Ports. The application icon comes from the cover of the PicoLink manual.

## Start

1. Download **PicoLink-win-x64** from a successful [Windows build](https://github.com/roel1980/PicoLink/actions/workflows/windows.yml). Extract the entire archive and keep all files together. Open **PicoLink.exe** on Windows 10 version 2004 or later, or Windows 11.
2. Connect the board by USB. Pick its COM port and baud rate, then choose **Connect**. The first launch uses **115000**. Select **115200** under **Rates** for firmware expecting the rate in the manual, or type another value. Disconnect before changing the rate. The app remembers the last rate that opened successfully.
3. Use the top-left menu to open **Settings**. Choose the [official picotool](https://github.com/raspberrypi/picotool) executable, firmware file, log folder and backup folder as needed. Alternatively place picotool.exe with its runtime dependencies in the Dependencies folder next to PicoLink.exe. The configured executable takes precedence. PicoLink does not distribute picotool, USB drivers or board firmware.

## Terminal

- **Auto-connect** opens a port when the detected list changes to exactly one port. Scanning starts at launch. Enable this only when connecting to the sole serial device is appropriate.
- **Auto-start** starts display on connection. **Pause** discards incoming text, including for continuous logging. **Clear on connect** clears the window at the start of each new connection.
- **Send** or Enter appends LF unless raw mode is selected. An empty command always sends LF. The terminal uses UTF-8 and 8N1.
- Set a positive line limit with **Set** or Enter. **Export** saves the current normalized window to the log folder. Continuous logging writes the original received text independently of window trimming and clearing. A window is capped at two million characters. More than 150,000 pending characters disconnects the reader.
- Local settings are saved in `%LOCALAPPDATA%\PicoLink\settings.json`.

## Pico operations

Connect only the intended Pico. The COM port selection controls serial traffic and the 1200-baud reset. Picotool discovers its target independently over USB. PicoLink closes serial before running picotool. A compatible USB firmware interface or manual BOOTSEL may be required. To start in BOOTSEL, hold BOOTSEL while connecting USB, then release it.

| Action | Behavior |
| --- | --- |
| Pico Info | Request detailed info with forced BOOTSEL, then ask the board to reboot. |
| Backup Pico | Save all flash into a timestamped Picolink_backup_*.uf2 file. |
| Reflash Pico | Check UF2 block framing, ask for confirmation, load, verify and execute. |
| Normal reboot | Reboot from compatible running firmware. |
| Enter BOOTSEL | Use picotool, or disable that option for a 1200-baud DTR reset. |
| Leave BOOTSEL | Reboot into normal mode. |

Check your exact board and firmware before writing. File structure checks cannot determine board compatibility. Back up first and keep the board connected until the operation finishes.

## Build from source

On Windows x64, install the .NET 10 SDK. Open PicoLink.slnx in Visual Studio with MAUI support, or run these commands from the repository root in PowerShell.

```powershell
dotnet workload install maui-windows
dotnet test tests/PicoLink.Tests -c Release
./publish.ps1
./artifacts/PicoLink/PicoLink.exe
```

The publish script bundles .NET and Windows App SDK in the output folder. Copy that entire folder. The source archive from GitHub does not contain a compiled program.

## Layout and checks

- **src/PicoLink** contains the MAUI views, Windows pickers, dialogs and startup.
- **src/PicoLink.Core** contains the view model, settings, serial reader, terminal buffer and picotool process adapter.
- **tests/PicoLink.Tests** exercises behavior with simulated devices and temporary files. It runs on any .NET 10 development host.

For a hardware smoke test, open a known board, confirm its output, pause and resume, send a harmless supported command and compare an export with its live log. Test both BOOTSEL methods where supported and inspect a backup before using Reflash. Automated tests do not establish device or driver compatibility.
