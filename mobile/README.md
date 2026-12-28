# KW1281 Car Check (Android)

An Android app that reads VW / Audi / Seat / Skoda control modules over a KKL
cable and explains the results in plain **English** or **German**.

All communication with the car is done by
[KW1281Test](https://github.com/gmenounos/kw1281test) by Greg Menounos, compiled
unchanged from the submodule in `external/kw1281test`. His MIT license is shown in
the app under **About and licenses** and must stay in every build.

| Folder | What it is |
| --- | --- |
| `Engine` | Greg's tool, USB cable drivers (FTDI, CH340), the explanations, a simulated car |
| `App` | The screens |
| `App.Android` | USB access, permission, sharing |
| `App.Preview` | Draws every screen to PNG files without a phone |
| `Tests` | Tests against the simulated car |

The explanations are in `Engine/Explain/faults.tsv` and `advice.tsv`.

## Build

Requires the .NET 10 SDK with `dotnet workload install android`, the Android SDK
(platform 36) and Java 21.

```
git submodule update --init
dotnet test mobile/Tests
dotnet run --project mobile/App.Preview -- /tmp/screens
dotnet publish mobile/App.Android -c Release
```

Sign the unsigned `.apk` from `App.Android/bin/Release` for distribution:

```
zipalign -f -P 16 4 io.github.jceviker1.kw1281mobile.apk aligned.apk
apksigner sign --ks <keystore> --ks-key-alias kw1281 --out KW1281-Car-Check.apk aligned.apk
```

Updates only install over a copy signed with the same key. The key is not in this
repository. Raise `MobileVersion` and `MobileVersionCode` in `Directory.Build.props`
for every release.
