# LogiBattery

A small Windows app that monitors the battery of a gaming mouse through a Logitech
LIGHTSPEED receiver and shows it as a battery icon in the system tray. Clicking the
icon opens a menu with the current charge and the settings.

🇷🇺 Русская версия: [README-ru.md](README-ru.md)

> **Note.** The app was tested **on a single model only** —
> **Logitech G703 LIGHTSPEED** with the LIGHTSPEED receiver (`USB\VID_046D&PID_C539`),
> on Windows 11 and .NET 10. The code looks for the battery across several HID++
> features and receiver channels, so it will probably work with other Logitech
> LIGHTSPEED mice as well, but this has **not been verified** and is not guaranteed.

## Features

- Tray battery icon: colour depends on the charge (green > 40 %, yellow ≤ 40 %,
  red ≤ 15 %, gray — no connection to the device).
- A left or right click on the icon opens the menu: current charge, «Refresh»,
  «Settings…», «Exit».
- Settings:
  - run at system startup (written to the current user's autostart key — no
    administrator rights needed);
  - tray notification when the charge drops below a threshold (15 % by default),
    threshold configurable;
  - polling interval (5–3600 seconds, 60 by default);
  - «Test notification» button to preview the balloon tip.
- If the mouse is not found or is asleep, the app retries every 10 seconds and picks
  the charge up as soon as the mouse wakes.
- **While charging** the battery voltage is unreliable (the device reports the
  charger voltage ~4.2 V, so the percent would always look like 100 %). The app
  catches the charging flag and shows the last accurate level read while not
  charging, with a bolt icon and a «charging» label. After unplugging, the level
  becomes accurate again and is remembered.
- **Calibration window** (Settings… → «Calibration…»): shows the current battery
  voltage in millivolts, lets you add a «voltage → charge percent» point (e.g.
  cross-checked against Logitech G HUB) and delete saved points from the list. The
  voltage-to-percent curve is built from these points; if there are none, a built-in
  calibrated curve is used.
- **UI language**: Russian (default) and English. Chosen in the settings («Language»);
  applied right after saving — the tray menu and all windows switch over.
- The found device location is remembered in the config — the next launch starts
  polling immediately, without a full re-scan.

## Requirements

- Windows 10/11 x64.
- .NET 10 Desktop Runtime (the app is published without a self-contained bundle).
- No administrator rights needed.

## Build

```powershell
dotnet publish LogiBattery.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

The resulting file is `publish\LogiBattery.exe`.

## Running and flags

- `LogiBattery.exe` — normal launch into the tray.
- `LogiBattery.exe --probe` — diagnostic device scan: writes a detailed HID++
  transcript to `%APPDATA%\LogiBattery\probe.log` and shows a summary.
- `LogiBattery.exe --debug` — extra operation log in `%APPDATA%\LogiBattery\debug.log`.

The app runs as a single instance: launching it again shows a message and exits.

## Files in `%APPDATA%\LogiBattery`

| File         | Purpose                                              |
|--------------|------------------------------------------------------|
| `config.json`| settings and the remembered device location          |
| `probe.log`  | probe transcript (always written)                    |
| `debug.log`  | detailed log, only with the `--debug` flag           |

## How it works

The mouse talks to the receiver over the **HID++ 2.0** protocol using long HID
reports (prefix `0x11`, battery feature set). The app:

1. enumerates Logitech HID interfaces (`VID_046D`) via SetupAPI;
2. on suitable interfaces (vendor usage page) walks the receiver's device channels
   and checks the `GetProtocolVersion` response;
3. detects the supported battery feature — voltage (`0x1001`, percent computed from
   a voltage curve) or direct percent (`0x1004`/`0x1000`);
4. polls the charge in the background and updates the icon/notifications.

## Limitations

- Single instance of the app, single device (the first one found).
- The charge is read only through the LIGHTSPEED receiver; the Bluetooth connection
  is not used.