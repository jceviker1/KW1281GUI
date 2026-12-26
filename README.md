# KW1281GUI

A cross-platform GUI front-end for
[KW1281Test](https://github.com/gmenounos/kw1281test), the free open-source tool
for VW / Audi / Seat / Skoda KWP1281 diagnostics over a KKL serial cable.

One codebase (Avalonia, .NET 8) runs on **Windows** and **Linux / ChromeOS**.
It gives you buttons for the common jobs, a dropdown exposing **all** of
KW1281Test's commands, a live console, an **English / Deutsch** interface, and
**auto-update** via GitHub Releases (Velopack).

> This app shells out to your own copy of KW1281Test — it does **not** include
> it. Build or download KW1281Test separately and point this app at its
> executable (or `.dll`).
>
> All original code was developed and is credited to the awesome work of Greg Menounos (@gmenounos)!!!

## Features

- Quick buttons: Identify Cluster / Engine, Read Faults, Get SKC, Adapt Keys
- Full command dropdown — every KW1281Test command, with address + arguments
- Write commands prompt for confirmation; interactive ones (ActuatorTest,
  GroupRead, BasicSetting) open a terminal where the keyboard works
- Remembers exe path, port, baud, SKC and language between runs
- Auto-update on launch, plus a manual **Check for updates** button

## Build & run

Requires the .NET 8 SDK.

```
dotnet run --project src/KW1281Gui.csproj
```

- **Windows** port is a COM name (e.g. `COM1`).
- **Linux / ChromeOS** port is a device path (e.g. `/dev/ttyUSB0`).

### ChromeOS notes

Run inside the Linux (Crostini) container. Enable the flags
`chrome://flags/#crostini-usb-support` and `#crostini-usb-allow-unsupported`,
share the USB cable with Linux, confirm it with `ls /dev/ttyUSB*`, and add
yourself to the `dialout` group (`sudo usermod -aG dialout $USER`).

## Publishing updates (maintainer)

One-time: `dotnet tool install -g vpk` and set a GitHub token in `GH_TOKEN`.

- Windows:  `.\release-windows.ps1 -Version 1.0.1`
- Linux:    `./release-linux.sh 1.0.1`  (run in Crostini)

Both upload to the same GitHub Release under one version tag; each platform's
installed app updates from its own channel.

## Credits

Built on **[KW1281Test](https://github.com/gmenounos/kw1281test)** by **Greg
Menounos** (`gmenounos`), licensed under the MIT License. All of the actual
vehicle communication is his work; this project is only an independent
front-end and is **not affiliated with or endorsed by** the author.
KW1281Test is not included here — download it from its repository.

Greg has given permission for this project on the condition that his license is
included in any derived work. The full text is in
[LICENSE-KW1281Test.txt](LICENSE-KW1281Test.txt) and is packaged with every
build. Keep that file in any fork or redistribution.

## Disclaimer

Diagnostic / immobiliser work can disable a vehicle if done wrong. Use at your
own risk. Keep battery voltage steady and back up EEPROM before any write.
