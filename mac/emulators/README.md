# Bundled emulators

The app builds its titles around an emulator instead of a Virtual Console base. The binaries are embedded in
`UWUVCI.Core`; this folder holds what they are built from, so that anyone who gets the app can rebuild them.

| Folder | Emulator | Upstream source | License |
|---|---|---|---|
| `genplusgx/` | Genesis Plus GX ULTIMATE for Wii U | [cassiojsl/Genesis-Plus-GX-ULTIMATE-for-Wii-U](https://github.com/cassiojsl/Genesis-Plus-GX-ULTIMATE-for-Wii-U), tag `wiiu-v1.4.0`, commit `a2e2da2` | [Non-commercial](genplusgx/LICENSE.txt); a modified build must come with its complete source |
| `fceugx/` | FCE Ultra GX 4.1.0 | [dborth/fceugx](https://github.com/dborth/fceugx), tag `4.1.0` | GPL (FCEUX core) |
| `snes9xgx/` | Snes9x GX 5.1.0 | [dborth/snes9xgx](https://github.com/dborth/snes9xgx), tag `5.1.0` | GPL; its Snes9x core is free for non-commercial use only |
| `our64/` | Our64 1.4.0 | [Ch0nbo/Our64](https://github.com/Ch0nbo/Our64), commit `a1d9cc4` | GPL-2.0-or-later. It carries Not64 and GLideN64 (GPL-2.0), CafeGLSL (MIT), FatFs (BSD style), cheat list `mupencheat.txt` (GPL-2.0-or-later) |

`autocrop.h` is shared: it trims the black margins a game draws, measured as the game plays (cinematic letterboxes and mostly
black screens change nothing). A crop that held is remembered and comes back at once with the same borders. Each emulator takes it in through its `video-auto-crop.patch`; `autocrop_test.cpp` tests it alone.

Each `build.sh` needs Docker. The Snes9x GX and Our64 binaries have run on a Wii U. A rebuild of Our64 differs from the committed one only in the
build date and time written in its log header.

## genplusgx patch

`single-game-title.patch` (the sources use CRLF line endings, so the patch does too):

- One game mode: a title that has `content/genplusgx.ini` starts the ROM named in it. Nothing but saves is written to the SD card:
  no configuration, history or per game settings.
- Fixed settings: 4:3 and the sharp filter, no borders, no update check and no RetroAchievements.
- A Wii U Pro Controller that is on is Player 1, and the GamePad is then Player 2.
- The buttons listed in [the app's README](../README.md#sega-genesis), with no turbo.

With no such file it is the plain port.

`video-auto-crop.patch`: in a one game title, the black margins are measured on every frame and trimmed.

## fceugx patches

- `pro-controller-first.patch`: a Wii U Pro Controller that is on is Player 1, unless another order is chosen in the menu.
- `gamepad-start-select.patch`: FCE Ultra GX 4.1.0 maps GamePad + to Select and − to Start, the reverse of the Pro Controller.
- `sharp-filter-off-on-cemu.patch`: the same as for Snes9x GX below.
- `video-auto-crop.patch`: trims the black lines above and below the picture, beyond the fixed overscan (`videoAutoCrop`).

## snes9xgx patches

- `pro-controller-first.patch`: a Wii U Pro Controller that is on is Player 1.
- `pro-controller-buttons.patch`: Snes9x GX 5.1.0 leaves the Pro Controller without any button after resetting the controls
  (its default), so the Pro did nothing in game.
- `sharp-filter-off-on-cemu.patch`: Cemu cannot compile the Sharp Bilinear shader and shows a black screen, so the filter is
  left out when running in Cemu. On the console it is the emulator's own code path and default.
- `audio-underrun-resync.patch`: after one long enough stall the audio playhead stayed ahead of the writer, which then kept
  lapping it: noise that builds up, a stutter, and again. The voices now restart on an underrun.
- `video-auto-crop.patch`: trims the black lines above and below the picture (`videoAutoCrop`).

## our64 patch

`our64-dedicated.patch`:

- One game mode: a title that has `content/our64-game.txt` starts that ROM, keeps its files in `sd:/wiiu/our64-wup/<id>/` and copies
  `content/seed/` there, never over a file already there. With no such file it is plain Our64.
- A Wii U Pro Controller that is on is Player 1.
- The black margin set in the game's GLideN64 section is cut and the rest fills the same picture area.
- A `Sharp` picture filter.
- Fixes so that one build also runs in Cemu.

`video-auto-crop.patch`: with the `Sharp` filter, the last pass cuts that margin and gives it back while something is drawn in it.

Our64's shaders and per game GLideN64 settings are not here: the app downloads them from the Our64 release.
