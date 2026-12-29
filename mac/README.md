# UWUVCI for macOS

A native Apple Silicon port of the UWUVCI Wii U Virtual Console injector, built with Avalonia 12 on .NET 10.
The conversion and packing logic lives in `src/UWUVCI.Core`. `src/UWUVCI.Mac` is the window around it.

You bring your own legally obtained ROM and keys, and for N64 a base game. The app ships none of them.

## Install

On an Apple Silicon Mac:

```
curl -fsSL https://raw.githubusercontent.com/orenatobr/UWUVCI-AIO-WPF/main/mac/install.sh | bash
```

It downloads the latest release, checks its SHA-256, installs `UWUVCI.app` into `/Applications` (or `~/Applications` if that is not writable) and clears the quarantine flag, because the app is ad-hoc signed and not notarized. Read the script first if you like: `mac/install.sh`.

## Scope

Super Nintendo and Nintendo 64 work today. NES, Game Boy Advance, Nintendo DS, TurboGrafx-16 and MSX are listed in the picker but disabled, because Core does not implement them yet. Wii and GameCube are left out on purpose: inject those with TeconMoon's injector. Each card has a small line art icon (a pad, handheld or keyboard silhouette drawn as vector geometry, no logos) in its own accent colour.

The flow is a single window with a step list: console, ROM, base, name and images, N64 options, output. You can drop a ROM or choose one, and a card shows what was detected (game, region, save type, controller accessory, Expansion Pak) with a read only preview of the ini that will be written. The base is chosen from a dropdown of the 11 N64 Virtual Console bases, as in the original UWUVCI. Choosing one downloads it automatically: the first time you type that base's title key (the app checks it against a stored hash and ships no keys), it is saved in `settings.json` and later picks download with no prompt. A base already downloaded under the app folder is reused at once. Downloads need the common key from Settings. A decrypted folder (`code`, `content`, `meta`) is still available below the dropdown as a secondary option. The Wii U common key is set once in Settings.

The app always injects into the official Virtual Console emulator of a base title you supply. The Options step has widescreen, the dark filter and the resolution; the ini (save hardware, controller accessory, per game fixes) comes from the game's profile.

Settings are stored in `~/Library/Application Support/UWUVCI/settings.json` with file mode 600. The log is `~/Library/Logs/UWUVCI/uwuvci.log`. Keys are never written to the log.

## Super Nintendo

A SNES title is [Snes9x GX](https://github.com/dborth/snes9xgx) 5.1.0 with the ROM (`.sfc` or `.smc`) and that game's settings in the title's
`content/`. No Virtual Console base and no title key: only the common key, to pack. The emulator is inside the app; its patches and build
script are in [`emulators/`](emulators/README.md).

- Boots straight into the game, in a 4:3 column on the 16:9 screens (TV and GamePad), with Sharp Bilinear upscaling.
- For the 64 games measured so far (`src/UWUVCI.Core/Snes/Data/snes-games.tsv`, by ROM hash): the black lines a game keeps during play are
  trimmed, and a four player game gets four pads. Cinematic letterboxes are left alone. Any other game runs with two pads and nothing trimmed.
- A Wii U Pro Controller that is on is Player 1.
- Saves go to `sd:/snes9xgx/saves`, named after the ROM. HOME opens the emulator's menu; Exit returns to the Wii U.
- Art is from [libretro-thumbnails](https://github.com/libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System), inside the
  Virtual Console frames of the Windows app.
- The boot movie is a second of black and the boot sound is silence, both made for this app. The console needs the movie (error 157-1101
  without it).

## Compatibility check

For N64. When you pick a ROM the app looks the game up in the [UWUVCI compatibility list](https://github.com/UWUVCI-PRIME/UWUVCI-Compatibility) (the Windows app does the same for every console):

- **Works, or works with issues:** the documented base is selected for you. A base already on disk or with a saved title key is preferred among equally good ones. When the app cannot download the best documented base, it says which one it is.
- **Every report says it does not work:** the game is refused ("not supported yet"). Reports for the ROM's region win; with none, the other regions decide. So Conker's Bad Fur Day and Jet Force Gemini cannot be packed from the app (the `uwuvci-cli` commands are not gated).
- **Not in the list:** allowed, marked as untested.

The app ships a snapshot of the list and reads the current one from GitHub at start, keeping the snapshot when offline. Windows matches games by file name, so keep the ROM's usual name.

## Accessories and the Expansion Pak

Both are chosen from the game, with nothing to set.

- **Controller accessory:** the emulator plugs one per controller, as the hardware does (Rumble before Controller Pak, and Rumble when the ini asks for neither). A game that supports only the Controller Pak gets it, and so does one that supports both but has no cartridge save. Otherwise a game with Rumble support gets the Rumble Pak. Both at once is not possible.
- **Expansion Pak:** the emulator gives every game 8 MB. The ini turns it off only for the games whose published inis do (F-Zero X, Doom 64, Castlevania Legacy of Darkness and a few more). `uwuvci-cli --pak on|off` overrides it.

## Name and images

Picking a ROM also fills the **Name and images** step, every field of it:

- **Name:** from the ROM database (or the file name for an unknown ROM), without dump tags, with the subtitle on the second line.
- **Images:** icon and TV boot screen from [UWUVCI-IMAGES](https://github.com/UWUVCI-PRIME/UWUVCI-IMAGES) by the game code in the ROM (falling back to another region). What it lacks, and the logo, come from [libretro-thumbnails](https://github.com/libretro-thumbnails/Nintendo_-_Nintendo_64) by name: box art cropped square for the icon, the title screen filling 16:9 for the TV. The GamePad gets the TV image.
- **Nothing online:** an image with the game name is drawn, so no field is left empty.

Of the 473 retail titles in the ROM database, libretro has box art for 471, a picture for the TV (title screen, snapshot or box art) for 471 and a logo for 466. `src/UWUVCI.Mac/Data/libretro-n64.tsv` is a snapshot of its file names. Images are cached in `~/Library/Application Support/UWUVCI/images`. A name you typed or an image you chose is never replaced.

## Apple Silicon build

`scripts/package-macos.sh <version>` publishes a self-contained osx-arm64 build with ReadyToRun and
invariant globalization, wraps it in `UWUVCI.app`, ad-hoc signs it and zips it into `dist/`. ReadyToRun
cut the time to a visible window from about 1.85 s to about 1.24 s in a quick local measurement (3 launches
each, one M series Mac). The bundle grows from 109 MB to 128 MB. Packing and image work run natively on
arm64 with no Rosetta, Wine or Java.

Scope of the optimization: that is all. Packing a 53 MB base takes about 1.5 s on an M1 Pro, so there is no hot path worth parallelizing, and no Metal or Accelerate work was done because the app does no GPU or numeric work. The Wii U title itself is produced by the same steps as on Windows, so performance on the console does not depend on the Mac.

## Picture and resolution

An N64 inject on the Virtual Console engine fills the whole 4:3 frame: the black border each game draws is cut in the frame layout.
It renders at 864 x 648, except games known to read the screen back (Zelda, Pokemon Snap, Donkey Kong 64, Banjo-Tooie and others), which
keep 640 x 480. The Options step can force either size. Values and measurements are in [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).

## Command line

`src/UWUVCI.Cli` builds titles without the window: `snes-layout`, `snes-pack`, `detect`, `vc-layout`, `vc-pack`, `native-layout` and `native-pack`, `base-download` (run it with no arguments for the usage). `tools/cemu-test.sh` runs a title in Cemu and captures only its window. The steps for checking a Virtual Console inject are in [docs/TESTING_VC.md](docs/TESTING_VC.md).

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

- Unit tests cover the view models, the settings store (round trip, mode 600), path and file validation, and ROM detection. View model line coverage is about 96 percent.
- Headless Skia tests render each page in light and dark and fail if the XAML does not load. Screenshots are in `docs/screenshots`.
- The app was launched with `dotnet run` on macOS and its window rendered.

## What is not verified

- A full Nintendo Virtual Console inject from the window against a real base was not run by automation, because it needs a base title and its key.
- Downloading a base from the Nintendo CDN was not run.
- Drag and drop and the native file panels were not exercised by hand or by automation.
- VoiceOver was not tried. Controls have automation names and keyboard focus styles, but that is not a substitute for testing.
- Cancel takes effect at the next step boundary of the injector, not instantly.
