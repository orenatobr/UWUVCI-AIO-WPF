# Bundled emulators

The app builds these titles around an emulator instead of a Virtual Console base. The binaries are embedded in
`UWUVCI.Core`; this folder holds what they are built from, so that anyone who gets the app can rebuild them.

| Folder | Emulator | Upstream source | License |
|---|---|---|---|
| `snes9xgx/` | Snes9x GX 5.1.0 | [dborth/snes9xgx](https://github.com/dborth/snes9xgx), tag `5.1.0` | GPL; its Snes9x core is free for non-commercial use only |

`build.sh` needs Docker. The committed binary has run on a Wii U.

## snes9xgx patches

- `pro-controller-first.patch`: a Wii U Pro Controller that is on is Player 1.
- `pro-controller-buttons.patch`: Snes9x GX 5.1.0 leaves the Pro Controller without any button after resetting the controls
  (its default), so the Pro did nothing in game.
- `sharp-filter-off-on-cemu.patch`: Cemu cannot compile the Sharp Bilinear shader and shows a black screen, so the filter is
  left out when running in Cemu. On the console it is the emulator's own code path and default.
