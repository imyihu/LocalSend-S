[中文](README.md) ｜ **English**

# LocalSend S

A prettier UI and streamlined interactions for the original [LocalSend](https://github.com/localsend/localsend), fully compatible with it. Thanks to the original authors!

## What is different from the original

The protocol, transport and encryption are unchanged — it still talks to the official LocalSend clients. These are the extras this build adds:

- **One Send button, not one entry per type**: the original Android app needs six entries (Files / Media / Clipboard / Text / Folder / Apps); here a single **Send** takes any number of files of any type and detects what they are
- **Drag onto a device card to send**: drop files straight onto a nearby device card and the transfer starts — no picking files first, no send button, no confirm dialog
- **Click to send, or confirm first — your call**: the "Nearby devices" row on the Send page carries a small switch (on by default). Switch on, and clicking a device card sends the queued files immediately; switch off, and a click only selects that device — you then press **Send** to confirm, which is handy if you'd rather not risk a mis-click
- **Send text directly**: both apps have a "Paste clipboard and send" entry under the send area, and on Windows the area's right-click menu offers it too; you can also drag selected text from another app into the area (queued) or onto a device card (sent immediately). The receiver gets it as a txt file
- **Clipboard screenshots send too**: take a screenshot, hit "Paste clipboard and send" and both apps queue it as a png; copied files on the clipboard work the same way (order: screenshot → files → text)
- **Tray "Pick files and send" / "Paste clipboard and send"** (Windows): the tray menu can pick files, or pull the clipboard (screenshot / files / text) straight into the queue; if a device is already selected it sends immediately
- **Long-press the launcher icon to send**: Android gives two shortcuts — **"Send files"** opens the system file picker straight away and queues whatever you pick, and **"Send clipboard"** pushes the clipboard (screenshot / files / text) into the queue without opening the app
- **Received text goes straight into the clipboard**: incoming text is still saved as a txt file, and its content is also copied to the local clipboard so you can paste it right away; both platforms can turn this off in Settings
- **One minimal visual language**: white cards, hairline borders, right-aligned values, bottom tab bar, custom-drawn title bar — dark mode included
- **White circular launcher icon**: the white plate is painted into the adaptive foreground layer so ROMs can't wash it out
- **Send To menu**: on by default — the app puts a "LocalSend S" entry into Explorer's right-click **Send To** menu, so picking files or folders there queues them straight away. It also works while the app sits in the tray: the window comes up and switches to the Send page
- **Launch at login / silent start**: two switches in Settings, both off by default. Launch at login registers the app in the Windows `Run` key and removes it again when switched off; silent start never shows the window at all (no flash on screen), leaving just a tray icon — double-click the tray icon or the exe again to bring the window up
- **Always on top**: a pin at the right end of the title bar; click it and the window stays above others (the pin turns teal), click again to release
- **Fully silent in the background**: closing to the tray pops no Windows notification and plays no sound — just an icon in the tray, still receiving files
- **Auto update check, one-click upgrade** (Windows): a few seconds after start the app asks GitHub for the latest release; if there is a newer one it opens a dialog listing that release's notes. **Confirm update** downloads the portable zip and unpacks it over the current program folder by itself, then the button turns into **Restart to update** — one click and the app exits, swaps the executable and relaunches the new build. No manual unzip, no file juggling; `data\` (settings and history) is left untouched. **Remind me later** and **Never remind me** are there too
- **Android gets the same choice**: the dialog lists the notes, **Update now** downloads the APK and hands it to the system installer, **Remind me later** does nothing this time, **Never remind me** only ignores that one version
- **The check can be switched off**: **Auto update check** sits in Settings on both platforms (Windows: Window & others, Android: Others), on by default; switching it back on also clears the ignored version
- **One design, five platforms**: Windows, Android, iOS, macOS and Linux all share the same design — a single Send entry, drag-to-send, paste-clipboard-and-send, received text copied to the clipboard, and the click-to-send switch all behave the same wherever you run it
- **Truly portable** (Windows): settings, alias and history live next to the executable, so copying the folder migrates everything

## One Send button instead of one entry per file type

The Android app used to offer six entries (Files / Media / Clipboard / Text / Folder / Apps) and Windows three buttons (Pick files / Pick folder / Send text), so you had to decide what kind of thing you were sending before you could even pick it. Both are now a single **Send** button:

- Tap **Send** → the system file picker opens and you can multi-select anything
- The file type is detected automatically from extension / MIME (image, video, audio, text, generic) — you never declare it
- On Windows the drop area reads "Drag the files or text you want to send here, or click to choose" and dropping files onto it queues them too; phones can't be dragged into, so Android just says "Choose files"
- Text has three routes: the "Paste clipboard and send" button under the drop area, the same item in the area's right-click menu, and dragging selected text into the area (queued) or onto a device card (sent immediately)
- A screenshot or copied files on the clipboard go through the same button on both platforms: the clipboard is read as screenshot → files → text, screenshots are queued as png, and on Windows the button plus menu item grey out when the clipboard is empty
- On Windows the tray icon menu also gained two items: **"Pick files and send"** (pick your files, the window comes up, and if a device is already selected the transfer starts right away — otherwise the files wait in the queue) and **"Paste clipboard and send"** (screenshot / files / text on the clipboard all go straight into the queue)

## Download (prebuilt) from [Releases](https://github.com/imyihu/localsend-simple/releases/latest):

| Platform | File | Notes |
|---|---|---|
| Windows | `localsend-simple-windows-portable.zip` | Portable archive — unzip and double-click `LocalSend S.exe` |
| Android | `localsend-s-arm64.apk` | arm64-v8a only, white plate + teal disc launcher icon |
| Android (coexisting) | `localsend-s-arm64-coexist.apk` | Package name carries a `.s` suffix: `org.localsend.localsend_app.s`, launcher name shows **LocalSend S**. **Different package name, so it installs side by side with the original / older build on the same phone** |
| iOS | `localsend-s-ios-unsigned.ipa` | **Unsigned** — sign it yourself (Sideloadly / AltStore / Xcode). Bundle ID `org.localsend.localsendAppS`, so it coexists with the official app |
| macOS (Apple Silicon) | `localsend-s-macos-arm64.zip` | **Unsigned** (ad-hoc) — drag into Applications, then allow it once under Privacy & Security |
| macOS (Intel) | `localsend-s-macos-x64.zip` | Same, for Intel Macs |
| Linux x64 | `localsend-s-linux-x64.tar.xz` | Unpack and run `bundle/localsend_app` (xz is about a third smaller than gz) |

Every package lives in the latest release and is rebuilt with each version; since 1.0.7 the desktop and Android builds check for updates by themselves.

> iOS and macOS are unsigned because there is no Apple Developer account behind this project. For iOS, sign the ipa once with your own Apple ID or certificate; on macOS you allow it once in System Settings. Both ask for the Local network permission on first launch — it must be granted, otherwise no devices are discovered.

## Screenshots

**Windows** (custom-drawn title bar, four entries on the left, right-aligned values)

| Send | Receive | Settings |
|---|---|---|
| <img src="docs/screenshots/desktop-send.png" width="280" alt="Send"> | <img src="docs/screenshots/desktop-receive.png" width="280" alt="Receive"> | <img src="docs/screenshots/desktop-settings.png" width="280" alt="Settings"> |

**Android** (white cards, hairline triangle markers, bottom tab bar)

| Receive | Send | Settings |
|---|---|---|
| <img src="docs/screenshots/android-receive.png" width="230" alt="Receive"> | <img src="docs/screenshots/android-send.png" width="230" alt="Send"> | <img src="docs/screenshots/android-settings.png" width="230" alt="Settings"> |

Screenshot files live in `docs/screenshots/` (`desktop-*.png`, `android-*.png`, `ios-*.png`, `macos-*.png`, `linux-*.png`).

**iOS** (same UI code as Android, only the status bar differs)

| Receive |
|---|
| <img src="docs/screenshots/ios-receive.png" width="230" alt="Receive"> |

**macOS** (left rail plus content, same palette in light and dark)

| Receive |
|---|
| <img src="docs/screenshots/macos-receive.png" width="560" alt="Receive"> |

**Linux** (built from the same code as macOS)

| Receive |
|---|
| <img src="docs/screenshots/linux-receive.png" width="560" alt="Receive"> |

## Drag onto a card to send — no second confirmation

On the **Send** page, drag a file or folder straight onto a nearby device card and release: the transfer starts immediately. No picking files first, no send button, no extra confirm dialog. Whichever card you drop on is the device that receives it — the card highlights and a progress row appears right below.

<img src="docs/screenshots/drag-to-send.gif" width="620" alt="Drag onto a device card to send">

---

## desktop — Windows

Single file, no installer, no third-party runtime — just double-click.

| File | Purpose |
|---|---|
| `Core.cs` | Business logic and state machine: settings persistence, device list, sessions, history, tray behaviour |
| `Proto.cs` | LocalSend v2 protocol: `/register`, `/info`, `/send-request`, `/upload`, self-signed HTTPS cert and fingerprint check |
| `Net.cs` | Network layer: UDP multicast discovery, HTTP(S) client and server, IP selection |
| `Ui.cs` | UI logic: custom title bar, tabs, right-aligned values / equilateral triangles, tray menu, **single-instance mutex and window bring-to-front** |
| `ui.xaml` | Resource dictionary: colours, fonts, cards, rows, switches, button templates |
| `app.manifest` | Manifest: PerMonitorV2 DPI, Win10/11 compatibility |
| `build.ps1` | Build script: calls the built-in `csc.exe` and packs xaml / ico / pfx / wav into the exe as resources |

### Build

```powershell
# Uses the .NET Framework 4.0.30319 shipped with Windows (always present on 10/11)
.\build.ps1
# Output: LocalSend S.exe
```

`build/` holds the resources used at compile time: `localsend.ico` (exe / taskbar / tray icon), `logo.png` (small title-bar logo), `ls.pfx` (self-signed HTTPS certificate). The icons are generated by `mk_desktop_icon.py` / `mk_logo.py` with Pillow: a transparent teal disc plus a **solid white** double arrow — solid white rather than cut-out, otherwise the arrow blends into a dark taskbar.

### Design tokens

- Primary `#0B988F` (dark `#0A7F78`, tint `#F1FAF9`, outline `#D5ECEA`)
- Text `#1A1A1A` / body `#3C3C40` / secondary `#8C8C92`
- Cards: white, radius 10, 1px border `#E3E3E6`; 1px `#E6E6EB` separator between title bar and content
- Row height 46 (62 with a caption); label on the left, control on the right, and every trailing marker shares one right edge (equilateral down triangle 7.4 × 6.4)

---

## android — Android

Based on `localsend 1.19.2 (+67)`, Flutter 3.41 with a Rust core. **Protocol, transfer and encryption are the original ones**; only the front-end UI and the launcher icon were redone. This directory builds directly with `flutter build`.

### Build

```powershell
# app/ is the Flutter project; needs Flutter 3.41+, JDK 17, Android SDK 36, Rust 1.97 + android target
cd app
flutter build apk --release --split-per-abi --target-platform android-arm64 `
    --obfuscate --split-debug-info=..\symbols
```

Output is about 19.8 MB (arm64-v8a only, obfuscated, native libraries stored compressed).

To build a variant that **coexists** with the official / older app, add the line `pkgSuffix=.s` to `app/android/gradle.properties` (or pass `-PpkgSuffix=.s` to Gradle) and build again: the package becomes `org.localsend.localsend_app.s` with the launcher label `LocalSend S`, and every `applicationId`-derived provider authority follows automatically, so both apps install side by side. Remove the line to get the original package id back.

> The repo does not contain signing keys (`*.jks` / `key.properties`). To sign builds locally, drop a keystore and a `key.properties` into `app/android/`, or just run with `--debug`.

### What changed

| Path | Notes |
|---|---|
| `app/lib/widget/simple/simple_ui.dart` | The simple design system: `SimpleColors` / `SimpleText` / `SimpleCard` / `SimpleRow` / `SimpleSwitch` / `SimpleCheck` / `SimpleValueMarker` etc. |
| `app/lib/widget/simple/simple_tab_icon.dart` | The three bottom tab icons (hand-drawn line art on a 24 viewport, one optical grid, one stroke weight) |
| `app/lib/pages/tabs/*`, `app/lib/pages/home_page.dart` | Send / Receive / Settings / History pages rebuilt to match the desktop layout; the empty Send page is now "Send" + "Paste clipboard and send" |
| `app/android/app/src/main/res/mipmap-*` | Launcher icon: white plate + teal disc + white arrow |
| `app/android/app/src/main/kotlin/.../MainActivity.kt`, `app/android/app/build.gradle` | The two launcher long-press shortcuts: `shortcuts.xml` is generated at build time from `applicationId`; "Send files" opens the system file picker directly, "Send clipboard" pushes the clipboard into the send queue, and both cold start and re-entry from the background respond |

### Launcher icon (the white-background trap)

`mk_android_icons.py` generates every density from `icon-new-1024.png`:

- **The adaptive-icon foreground layer is a full-bleed white plate carrying an 82.5% teal disc**, instead of relying on the `background` colour resource for the white — some OEM launchers replace or strip the background layer, leaving a bare coloured disc that looks like "no white background"
- The `<monochrome>` layer is removed from `mipmap-anydpi-v26/ic_launcher.xml` so themed icons cannot flatten the coloured plate into one colour
- Legacy square `ic_launcher.png`: white rounded square (18% radius) + teal disc; a round variant and a quick-settings tile are generated too

---

## iOS / macOS / Linux

All three reuse the same `app/` project (`app/ios`, `app/macos`, `app/linux`); only the shell differs, the UI and business code are the Android ones:

- **Identity**: Bundle ID `org.localsend.localsendAppS` everywhere (so it coexists with the official app), display name `LocalSend S`, and the Linux window/header title matches
- **Icons**: iOS is a full-bleed white canvas with a 78% teal disc (the system rounds the corners), macOS a white rounded plate with the disc, Linux a transparent disc — all generated by `gen_apple_icons.py`
- **Build**: iOS and macOS cannot be built on Windows, so all three go through GitHub Actions: `.github/workflows/build_apple_linux_release.yml` with `ios` / `macos_arm` / `macos_intel` / `linux` jobs (each switchable) plus simulator / virtual-display screenshots

```bash
# manual trigger, from the repo root with gh logged in
gh workflow run build_apple_linux_release.yml \
  -f take_screenshots=true -f build_ios=true -f build_macos=true -f build_linux=true
```

- **No signing account**: the macOS project uses `CODE_SIGN_STYLE = Manual` with `CODE_SIGN_IDENTITY = "-"` and hardened runtime off, and CI applies the same patch to `Pods.xcodeproj`, so no developer account is needed; iOS ships an unsigned ipa from `flutter build ios --release --no-codesign`
- **Screenshots**: iOS through `xcrun simctl`, macOS through `screencapture` (the network-permission prompt is dismissed and the window is resized to 980×720 first), Linux through Xvfb with `import` / `xdw`

---

## Changelog

- **1.0.7** — Auto update check: on start the app asks GitHub and, when a newer release exists, shows its notes in a dialog; on Windows **Confirm update** downloads and unpacks over the program folder, then **Restart to update** swaps the executable and relaunches; on Android you pick Update now / Remind me later / Never remind me; both platforms can switch the check off in Settings. Also adds the **iOS / macOS / Linux** builds (unsigned iOS ipa, macOS arm64/x64, Linux tar.xz)
- **1.0.6** — New "click a card to send" switch on the Send page: decide whether clicking a device card sends right away or just selects the device for a later **Send**; app name simplified — project, executable, window title and the **Send To** entry are all **LocalSend S** now, Settings shows `LocalSend S 1.0.6`, the device name defaults to the machine model (e.g. `MSI MS-7B93`) and the default port is 53317
- **1.0.5** — Explorer's **Send To** menu now really hands files over; silent start no longer flashes a window
- **1.0.4** — Settings gained launch-at-login and silent start; a pin in the title bar keeps the window on top; background mode is fully silent (no notification, no sound)
- **1.0.3** — Fixed the black taskbar/tray icon on Windows; Android long-press on the launcher icon opens the file picker directly
- **1.0.2** — Windows tray right-click can paste the clipboard and send; Android long-press sends clipboard content
- **1.0.1** — The six type entries became a single **Send** button that detects types on drop; tray "Pick files and send"
- **1.0.0** — First release

## License

- `android/` is derived from LocalSend (Apache-2.0); `LICENSE` and copyright notices are kept
- `desktop/` is implemented in this repository
