# KW1281GUI

A cross-platform GUI front-end for
[KW1281Test](https://github.com/gmenounos/kw1281test), the free open-source tool
for VW / Audi / Seat / Skoda KWP1281 diagnostics over a KKL serial cable.

One codebase (Avalonia, .NET 8) runs on **Windows** and **Linux / ChromeOS**.
It gives you buttons for the common jobs, a dropdown exposing **all** of
KW1281Test's commands, a live console, an **English / Deutsch** interface, and
**auto-update** via GitHub Releases (Velopack).

> This app shells out to KW1281Test. The Chromebook installers include a copy;
> for Windows and the AppImages, download KW1281Test separately and point this
> app at its executable (or `.dll`).
>
> All original code was developed and is credited to the awesome work of Greg Menounos (@gmenounos)!!!

The **Android** app is a separate project in [`mobile`](mobile/README.md).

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

1. Turn on **Settings > About ChromeOS > Developers > Linux development environment**.
2. Run `uname -m` in the Linux terminal. Download `KW1281Gui-chromebook-arm64.deb`
   for `aarch64`, or `KW1281Gui-chromebook-amd64.deb` for `x86_64`.
3. Move it to **Linux files**, double-click it and install it with Linux. KW1281Test
   is included and already selected.
4. Plug in the cable, connect it to Linux and check it with `ls /dev/ttyUSB*`.

Dump files are saved in the `KW1281` folder in **Linux files**.

## Publishing updates (maintainer)

1. Push your changes to `main`.
2. Open **Actions > Release > Run workflow** and enter a version higher than the last.

GitHub builds Windows, Linux and ARM and publishes one release. Installed copies
offer it the next time they start. The app updates itself, but the KW1281Test copy
from a Chromebook installer only changes when a newer `.deb` is installed.

To build the same files yourself on Linux: `packaging/build-release.sh 1.0.1`.
`release-windows.ps1` and `release-linux.sh` still publish a single platform by hand.

## Credits

Built on **[KW1281Test](https://github.com/gmenounos/kw1281test)** by **Greg
Menounos** (`gmenounos`), licensed under the MIT License. All of the actual
vehicle communication is his work; this project is only an independent
front-end and is **not affiliated with or endorsed by** the author.
KW1281Test's source is not in this repository. The Chromebook installers bundle his
released program together with his license.

Greg has given permission for this project on the condition that his license is
included in any derived work. The full text is in
[LICENSE-KW1281Test.txt](LICENSE-KW1281Test.txt) and is packaged with every
build. Keep that file in any fork or redistribution.

The license texts of the libraries the apps include are in [`licenses`](licenses/README.md).
They ship with every build too: behind the **Licenses** button of the desktop app, under
**About and licenses** on Android, and in `/usr/share/doc/kw1281gui` on a Chromebook.

## Disclaimer

Diagnostic / immobiliser work can disable a vehicle if done wrong. Use at your
own risk. Keep battery voltage steady and back up EEPROM before any write.
