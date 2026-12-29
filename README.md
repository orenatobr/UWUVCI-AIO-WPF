# UWUVCI-AIO-WPF
 
 Wii U All-in-One Injector.
 
 ## macOS (Apple Silicon)

 This fork adds a native macOS app in [`mac/`](mac/README.md). It runs without Wine, packs titles with a
 managed encrypter. It builds NES titles around the bundled FCE Ultra GX, SNES titles around Snes9x GX and N64 titles around Our64, with no base. Install it with:

 ```
 curl -fsSL https://raw.githubusercontent.com/orenatobr/UWUVCI-AIO-WPF/main/mac/install.sh | bash
 ```

 or download the zip from the Releases page.

 ## Windows

 The WPF app still injects into a Virtual Console base. Install it from PowerShell with:

 ```
 irm https://raw.githubusercontent.com/orenatobr/UWUVCI-AIO-WPF/main/windows/install.ps1 | iex
 ```

 It installs the latest release into `%LOCALAPPDATA%\Programs\UWUVCI` and adds a Start menu shortcut.

 ## Systems Supported
 
 * DS
 * GBA
 * N64
 * Snes
 * Nes
 * Turbo Grafx
 * MSX

Wii and GameCube injects are not part of this project: use TeconMoon's injector for those.
 
 ## Questions and Concerns
 
 Check out our discord:
 * https://discord.gg/mPZpqJJVmZ
 
 Written help:
 * [UWUVCI guides](https://uwuvci-prime.github.io/UWUVCI-Resources/)
 * [Bundled FAQ](<UWUVCI AIO WPF/uwuvci_installer_creator/app/Readme.txt>)
 
 ## V3.N2 Retirement Release
 
 V3.N2 is ZestyTS' final update to UWUVCI-3 and retirement release.
 Any future updates or ongoing maintenance would need to be community-driven.
