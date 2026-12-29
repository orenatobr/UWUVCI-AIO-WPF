# Bundled emulators

The app builds its titles around an emulator instead of a Virtual Console base. The binaries are embedded in
`UWUVCI.Core`; this folder holds what they are built from, so that anyone who gets the app can rebuild them.

| Folder | Emulator | Upstream source | License |
|---|---|---|---|
| `snes9xgx/` | Snes9x GX 5.1.0 | [dborth/snes9xgx](https://github.com/dborth/snes9xgx), tag `5.1.0` | GPL; its Snes9x core is free for non-commercial use only |
| `our64/` | Our64 1.4.0 | [Ch0nbo/Our64](https://github.com/Ch0nbo/Our64), commit `a1d9cc4` | GPL-2.0-or-later. It carries Not64 and GLideN64 (GPL-2.0), CafeGLSL (MIT), FatFs (BSD style), cheat list `mupencheat.txt` (GPL-2.0-or-later) |

Each `build.sh` needs Docker. The committed binaries have run on a Wii U. A rebuild of Our64 differs from the committed one only in the
build date and time written in its log header.

## snes9xgx patches

- `pro-controller-first.patch`: a Wii U Pro Controller that is on is Player 1.
- `pro-controller-buttons.patch`: Snes9x GX 5.1.0 leaves the Pro Controller without any button after resetting the controls
  (its default), so the Pro did nothing in game.
- `sharp-filter-off-on-cemu.patch`: Cemu cannot compile the Sharp Bilinear shader and shows a black screen, so the filter is
  left out when running in Cemu. On the console it is the emulator's own code path and default.

## our64 patch

`our64-dedicated.patch`:

- One game mode: a title that has `content/our64-game.txt` starts that ROM, keeps its files in `sd:/wiiu/our64-wup/<id>/` and copies
  `content/seed/` there, never over a file already there. With no such file it is plain Our64.
- A Wii U Pro Controller that is on is Player 1.
- The black margin set in the game's GLideN64 section is cut and the rest fills the same picture area.
- A `Sharp` picture filter.
- Fixes so that one build also runs in Cemu.

Our64's shaders and per game GLideN64 settings are not here: the app downloads them from the Our64 release.
