# UWUVCI for macOS

A native Apple Silicon port of the UWUVCI Wii U injector, built with Avalonia 12 on .NET 10.
The conversion and packing logic lives in `src/UWUVCI.Core`. `src/UWUVCI.Mac` is the window around it.

You bring your own legally obtained ROM and your Wii U common key. The app ships neither.

## Install

On an Apple Silicon Mac:

```
curl -fsSL https://raw.githubusercontent.com/orenatobr/UWUVCI-AIO-WPF/main/mac/install.sh | bash
```

It downloads the latest release, checks its SHA-256, installs `UWUVCI.app` into `/Applications` (or `~/Applications` if that is not writable) and clears the quarantine flag, because the app is ad-hoc signed and not notarized. Read the script first if you like: `mac/install.sh`.

## Scope

NES, Super Nintendo, Nintendo 64 and Sega Genesis work today. Game Boy Advance, Nintendo DS, TurboGrafx-16 and MSX are listed in the picker but disabled, because Core does not implement them yet. Wii and GameCube are left out on purpose: inject those with TeconMoon's injector. Each card has a small line art icon (a pad, handheld or keyboard silhouette drawn as vector geometry, no logos) in its own accent colour.

The flow is a single window with a step list: console, ROM, name and images, output. You can drop a ROM or choose one, and a card shows what was detected (game, region, players, how the picture will look).

Each title carries its own emulator and the ROM: [FCE Ultra GX](https://github.com/dborth/fceugx) for NES, [Snes9x GX](https://github.com/dborth/snes9xgx) for Super Nintendo, [Our64](https://github.com/Ch0nbo/Our64) for Nintendo 64, [Genesis Plus GX](https://github.com/cassiojsl/Genesis-Plus-GX-ULTIMATE-for-Wii-U) for Sega Genesis. No Virtual Console base and no title key: only the common key, to pack. The emulators are inside the app; their patches and build scripts are in [`emulators/`](emulators/README.md).

Settings are stored in `~/Library/Application Support/UWUVCI/settings.json` with file mode 600. The log is `~/Library/Logs/UWUVCI/uwuvci.log`. Keys are never written to the log. Title keys and bases saved by earlier versions are no longer used; the keys stay in `settings.json` and the bases in `~/Library/Application Support/UWUVCI/bases`, which you can delete.

## NES

A NES title is FCE Ultra GX 4.1.0 with the ROM (`.nes`, iNES header) and that game's settings in the title's `content/`.

- Boots straight into the game, 4:3 on the 16:9 screens (TV and GamePad), with Sharp Bilinear upscaling.
- The top and bottom lines a TV did not show are cut and the rest fills the height. Measured games are in
  `src/UWUVCI.Core/Nes/Data/nes-games.tsv` (by ROM hash, 26 US releases): 12 of them (Battletoads, Chip 'n Dale 2, Dragon Warrior I to IV,
  Mega Man 3 to 6, River City Ransom and Zelda II) also lose the 8 pixel columns at the sides, which they leave black.
  Any other game has only the top and bottom cut, with two pads.
- The black lines a game draws beyond that are trimmed while it plays, as for Super Nintendo below.
- The console's 8 sprite limit stays on.
- A Wii U Pro Controller that is on is Player 1. On the GamePad, + is Start and − is Select.
- While Player 1 is on a Pro Controller the picture goes to the TV only: the GamePad screen is off.
- A is A and B is B. X and Y do nothing: no button is mapped to turbo.
- Saves go to `sd:/fceugx/saves`, named after the ROM; the game resumes where it was left (the emulator's default Save Mode).
  HOME opens the emulator's menu; Exit returns to the Wii U.
- Art is from [libretro-thumbnails](https://github.com/libretro-thumbnails/Nintendo_-_Nintendo_Entertainment_System), inside the
  Virtual Console frame of the Windows app.
- The boot movie and sound are the same as for Super Nintendo.

## Super Nintendo

A SNES title is Snes9x GX 5.1.0 with the ROM (`.sfc` or `.smc`) and that game's settings in the title's `content/`.

- Boots straight into the game, in a 4:3 column on the 16:9 screens (TV and GamePad), with Sharp Bilinear upscaling.
- The black lines a game draws at the top and bottom are trimmed by the emulator, which measures every frame as the game plays
  (`emulators/autocrop.h`, shared by the bundled emulators): it first trims after they have held for a second, gives a line back in the same frame as
  something is drawn there (so menus and title screens are whole), and trims borders it has already trimmed again at once. Cinematic letterboxes and mostly black screens (a logo, a
  text box, more than 32 black lines or columns) change nothing.
- `src/UWUVCI.Core/Snes/Data/snes-games.tsv` (by ROM hash) gives a four player game four pads, and Star Fox its side bars trimmed the
  same way. Any other game runs with two pads.
- A Wii U Pro Controller that is on is Player 1. While Player 1 is on a Pro Controller the
  picture goes to the TV only: the GamePad screen is off.
- The controllers' motors are sent a command only when something asks for a change (the menus' taps). Snes9x GX stopped them again every
  frame, which on a console stalled the game for more than a tenth of a second now and then.
- Saves go to `sd:/snes9xgx/saves`, named after the ROM. HOME opens the emulator's menu; Exit returns to the Wii U.
- Art is from [libretro-thumbnails](https://github.com/libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System), inside the
  Virtual Console frames of the Windows app.
- The boot movie is a second of black and the boot sound is silence, both made for this app. The console needs the movie (error 157-1101
  without it).

## Sega Genesis

A Genesis title is Genesis Plus GX (the ULTIMATE Wii U port) with the ROM (`.md`, `.gen` or `.bin` with a cartridge header) in the title's `content/`.
Interleaved `.smd` dumps and 32X games are refused.

- Boots straight into the game, 4:3 on the 16:9 screens (TV and GamePad), with sharp pixels.
- The black margins a game draws (top, bottom and sides) are trimmed while it plays, as for Super Nintendo above.
- No per game settings: the emulator reads the region and the 3 or 6 button pad from the ROM.
- A Wii U Pro Controller that is on is Player 1, and the GamePad is then Player 2. The picture then goes to the TV only: the
  GamePad screen is off.
- A, B and Y are A, B and C. On a 6 button game X, L and R are X, Y and Z. + is Start, - is Mode.
- Only the saves go to the SD card, in `sd:/wiiu/apps/genplusultimate/saves`, named after the ROM. HOME opens the emulator's menu;
  what is changed there lasts until the title is closed.
- Art is from [libretro-thumbnails](https://github.com/libretro-thumbnails/Sega_-_Mega_Drive_-_Genesis), inside a Virtual Console
  frame drawn for this app (the Windows app has none for Genesis). The icon is the title screen.
- The boot movie and sound are the same as for Super Nintendo.
- Genesis Plus GX is free for non-commercial use only: see [its license](emulators/genplusgx/LICENSE.txt).

## Nintendo 64

An N64 title is Our64 1.4.0, patched to run one game, with the ROM (`.z64`, `.v64` or `.n64`) and that game's settings.

- The first N64 inject downloads Our64's precompiled shaders and GLideN64 settings (about 10 MB) from its
  [v1.4.0 release](https://github.com/Ch0nbo/Our64/releases/tag/v1.4.0), checks them by SHA-256 and keeps them in
  `~/Library/Application Support/UWUVCI/our64-1.4.0`.
- 4:3 on both screens with a `Sharp` filter. The black margin a game draws is cut and the rest stretched over the 4:3 area; Zelda's
  letterbox is turned off by a cheat that starts on.
- The margin measured for the game is cut from the start, never more than that, and comes back while a menu or a title screen
  draws in it. The usual TV overscan (4 columns each side, 3 lines at the bottom) is always cut.
- For the 31 games measured so far (`src/UWUVCI.Core/N64/Data/our64-games.tsv`, by game code): resolution (480p for all of them), auto
  resume and the margins, measured on the US releases. Any other game runs at 480p with the usual overscan
  margin cut.
- A Wii U Pro Controller that is on is Player 1. While Player 1 is on a Pro Controller the picture goes to the TV only and the
  GamePad screen is off.
- Banjo-Kazooie runs at counter factor 1 (twice the emulated CPU work per frame, as Our64 does for Banjo-Tooie), on trial.
  Writing `2` into `count-per-op` in its SD folder gives Our64's own factor back (a deleted file is copied again at the next
  start).
- Banjo-Kazooie's rumble pulses are held, as Our64 does for Resident Evil 2: the game dims the motor by running it for one frame
  out of a few, too short for a Wii U motor to be felt.
- The wait on the Wii U's graphics decoder is capped, and the cap moves by itself in every game (24, 28, 32 ms of emulated time, or
  none): it goes up when the emulator falls behind and is tried lower again after a quiet stretch. No fixed value suited every
  scene. Rayman 2 keeps 24 ms, which it needs to run at all.
- Saves, states, settings and the log go to `sd:/wiiu/our64-wup/<code>-<crc>/`. The title's settings are copied there only when absent:
  delete that folder to take the values of a rebuilt title.
- How well a game runs is up to Our64. In Cemu both Castlevanias stay black (Cemu cannot translate their exact texture coordinate
  shaders).
- The boot movie and sound are the same as for Super Nintendo.

## Name and images

Picking a ROM also fills the **Name and images** step, every field of it:

- **Name:** from the ROM database (or the file name for an unknown ROM), without dump tags, with the subtitle on the second line.
- **Images:** icon and TV boot screen from [UWUVCI-IMAGES](https://github.com/UWUVCI-PRIME/UWUVCI-IMAGES) by the game code in the ROM (falling back to another region; its Banjo-Tooie US pictures lack the Virtual Console frame and are skipped). What it lacks, and the logo, come from [libretro-thumbnails](https://github.com/libretro-thumbnails/Nintendo_-_Nintendo_64) by name: box art cropped square for the icon, the title screen filling 16:9 for the TV. The GamePad gets the TV image.
- **Nothing online:** an image with the game name is drawn, so no field is left empty.

Of the 473 retail titles in the ROM database, libretro has box art for 471, a picture for the TV (title screen, snapshot or box art) for 471 and a logo for 466. `src/UWUVCI.Mac/Data/libretro-n64.tsv` is a snapshot of its file names. Images are cached in `~/Library/Application Support/UWUVCI/images`. A name you typed or an image you chose is never replaced.

## Apple Silicon build

`scripts/package-macos.sh <version>` publishes a self-contained osx-arm64 build with ReadyToRun and
invariant globalization, wraps it in `UWUVCI.app`, ad-hoc signs it and zips it into `dist/`. ReadyToRun
cut the time to a visible window from about 1.85 s to about 1.24 s in a quick local measurement (3 launches
each, one M series Mac). The bundle grows from 109 MB to 128 MB. Packing and image work run natively on
arm64 with no Rosetta, Wine or Java.

Scope of the optimization: that is all. Packing takes seconds, so there is no hot path worth parallelizing, and no Metal or Accelerate work was done because the app does no GPU or numeric work. The Wii U title itself is produced by the same steps as on Windows, so performance on the console does not depend on the Mac.

## Rebuilding an installed title

A title built again from the same ROM can be installed over the old one. WUP Installer GX2 only installs, and the console then keeps the old file table, so every package gets a higher title version (the hours since 2026) and new content ids. A title rebuilt by an earlier build of this app could read its new content at the old offsets: delete it in Data Management and install again.

## Command line

`src/UWUVCI.Cli` builds titles without the window: `detect`, `nes-layout`, `nes-pack`, `snes-layout`, `snes-pack`, `n64-layout` and `n64-pack` (run it with no arguments for the usage). `tools/cemu-test.sh` runs a title in Cemu and captures only its window.

## Build, run, test

```
cd mac
dotnet build -warnaserror
dotnet run --project src/UWUVCI.Mac
dotnet test
dotnet test --collect:"XPlat Code Coverage"
```

Set `UWUVCI_SCREENSHOT_DIR` before `dotnet test` to keep the PNGs rendered by the headless tests.

## What is verified

- Unit tests cover the injectors, the Our64 download, the view models, the settings store (round trip, mode 600), path and file validation, and ROM detection.
- Headless Skia tests render the pages in light and dark and fail if the XAML does not load. Screenshots are in `docs/screenshots`.
- The committed emulator binaries have run on a Wii U, in titles built by the tools this app's injectors were ported from.

## What is not verified

- A title built by the app has not been installed on a console yet: its own boot movie and silent boot sound are the difference.
- Drag and drop and the native file panels were not exercised by hand or by automation.
- VoiceOver was not tried. Controls have automation names and keyboard focus styles, but that is not a substitute for testing.
- Cancel takes effect at the next step boundary of the injector, not instantly.
