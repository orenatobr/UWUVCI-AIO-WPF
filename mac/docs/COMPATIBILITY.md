# N64 compatibility

Two engines can run an injected N64 game. This page says what was actually run and what was not.

## Engines

**Nintendo Virtual Console (VC) is the engine this project is about.** The requested deliverable is these
games ported through the VC injection, like the other UWUVCI games: the ROM goes into an official N64 base
title and runs on Nintendo's own emulator, configured by a per game ini. The upstream list rates Conker, Jet
Force Gemini, Turok 2, Turok 3 and Rage Wars as not working there, and GoldenEye and Banjo-Tooie as having
issues. This build picks the ini automatically (save type, rumble or controller pak, timing flags) from the ROM
checksum and from the community inis in UWUVCI-IMAGES. **It was never run here**: it needs an official base
title and its title key, which this project does not ship and which were not available on the machine that
built it. So none of the five games has been verified on this path.

**Native (not64) is an extra, experimental fallback, not the VC port.** The app does not offer it: only the
`uwuvci-cli native-layout` and `native-pack` commands build it. It packs the not64-wiiu emulator as its
own title and keeps the ROM on the SD card. It does not depend on the VC emulator, so it does not inherit the
VC limits, but it is a different thing from what was asked and it was only used here because a VC test was not
possible. Everything under "What was run" below is about this fallback.

## What was run

Titles were built by `uwuvci-cli native-layout` from the real ROMs and started in Cemu 2.6 on an Apple
M series Mac. Only the first minutes were watched. Nobody played through a level.

The FPS figures are the counter in the Cemu window title, which is how fast the host presents frames. They are
not the game's own speed. The not64 accuracy log (`docs/ACCURACY.md` in not64-wiiu) measures speed in VI per
second and recorded Banjo-Tooie at 50 in game. The two numbers were not compared in this work.

**not64-wiiu 0.6.0 fixed a rendering bug** that the first runs hit. Texture scales and 8 bit colours were not
scaled (a `G_TEXTURE` scale of 0x8000 came out as 32768.0 instead of 0.5), so textured triangles sampled far
outside their textures. That drew a fixed grid of flat coloured squares over Banjo-Tooie's intro and made
surfaces noisy. The title the app builds downloads the latest not64 release, so new injects already carry the
fix. Details and the host test are in the not64-wiiu repository.

| Game | Result in Cemu (native engine) |
|---|---|
| Banjo-Tooie (EU) | Before 0.6.0: the intro showed a grid of flat coloured blocks. With 0.6.0 and a title built by this app: the intro terrain is textured and the title screen shows the logo and Banjo, window counter about 16 to 21 FPS. Nobody played further |
| Jet Force Gemini (US) | Reaches its title screen (before and after 0.6.0), now with the "press start" prompt and textured lighting in the frame captured with 0.6.0 |
| Conker's Bad Fur Day (EU) | Reaches its intro (the squirrel and the big N) and the main menu ("GAME 1", "Insert Rumble Pak"). The old emulator (0.5.2) reached the same menu in a control run but with broken textures (noise, a missing clock face, garbled walls); 0.6.0 shows them correctly. The earlier black frames were the game's loading phase, not a failure |
| GoldenEye 007 | Not tested, no ROM available |
| Turok, Turok 2, Turok 3, Rage Wars | Not tested, no ROM available |

None of this is "fully compatible". Speed is below full rate and the emulator is an interpreter. Real hardware
was not used.

## Choices in the VC profile that are guesses

* The Expansion Pak is **on by default for every game**: the engine's own default for `RamSize` is 0x800000 (read from
  the F-Zero X and Mario Golf engines), so leaving the key out never turned it off. The app writes `RamSize = 0x400000`
  only for the games whose published inis do. Earlier versions of this document said the opposite.
* The controller accessory follows the game database. The engine picks one pak (Rumble, then Transfer, then Controller
  Pak, and Rumble when none is set), so a Controller Pak has to be asked for with `MemPak = 1`. Not checked at runtime with
  a game that uses it.
* The GoldenEye break block hack is copied from a Japanese ini and only applied to Japanese ROMs.
* Turok, Turok 2, Turok 3 and Rage Wars have no community ini. They get the save type and controller pak
  setting from the checksum database and nothing else.

## What blocks "fully compatible"

These need something only the owner can provide:

* **GoldenEye 007 and the Turok games:** a legally owned ROM of each, to run them in Cemu and write or fix
  their ini. Without it nothing here is known to work for them.
* **The official Virtual Console engine:** an official N64 base title and its title key, to test the ini
  profiles for real.
* **Speed on the native engine:** the emulator interprets the N64 CPU and the recompiler is off, so heavy
  games run well under full speed. That is emulator work in not64-wiiu, not in this app. Conker's later
  frames in my runs were black and the cause was not found.
* **Real hardware:** every run so far is in Cemu.

## Tested vs untested (2026-11-24)

Official Virtual Console engine, run in Cemu 2.6 on an M1 Pro (see TESTING_VC.md for the Cemu workaround):

| Item | Result |
| --- | --- |
| Base download from the Nintendo CDN with real title keys (F-Zero X US, DK64 US/EU) | Works, seconds |
| `vc-layout` + `vc-pack` on a real DK64 US base with the Conker ROM | Produces an encrypted WUP (86 MB) in about 1.5 s, twice. The WUP itself was not installed or booted. |
| Unmodified F-Zero X base (control) | Runs at 46 to 59 FPS, 4-player race visible |
| Banjo-Tooie on the F-Zero X base (community ini, `BackupType = 3`, EEPROM) | In Cemu it stays on its first scene (a hung EEPROM access, see the section at the end). On a Wii U the community reports it working with this ini. |
| Banjo-Tooie on the F-Zero X base with `BackupType = 1` (SRAM) or `2` (Flash) | **Works in Cemu**: title screen, intro cutscene and gameplay (Banjo and Kazooie on the path, swimming), checked with captures. The game prints NO CONTROLLER because no analog stick is mapped in Cemu. Saves are not EEPROM saves in this mode. |
| Same, with 20 ini variants | TrueBoot, UseTimer, RetraceByVsync (all combinations), RamSize 8 MB, backup type, Rumble, RSPMultiCore, AIUseTimer, Cmp and Sound options: all identical, so the ini is not the cause. |
| Banjo-Kazooie on the F-Zero X base (control) | Works in the same Cemu: intro cutscene, title screen, and START enters the game. This shows the Cemu setup, the interposer and the key sender are sound, and that the Banjo-Tooie hang is specific to that game. |
| ROM integrity | Banjo-Tooie and Conker header CRCs verify (CIC 6105), so the dumps are not the cause. |
| Banjo-Tooie on the DK64 US base | Black screen after 4 min while shaders compile; not confirmed either way |
| Conker on the DK64 US base | Shows the DK64 base's Virtual Console info screen, not Conker; not confirmed |
| Jet Force Gemini on the DK64 EU base | Runs at 9 to 25 FPS but the picture stays black (the community table also lists it as "only sound, no picture", and Conker as "black screen" or "no picture" on every host). 13 ini variants (TrueBoot, UseTimer, RetraceByVsync, filter, copy, flush, RSP skip, RamSize, MemPak, AI timer) all stayed black. Unresolved; the cause is not known. |
| GoldenEye 007, Turok | Not run on any path: there is no GoldenEye or Turok ROM on the development machine (searched the home folder), and ROMs cannot be downloaded. Drop the ROM next to the others and run `tools/vc-play.py` to test. The community table lists GoldenEye US as "corrupted textures, crashes" on the DK64 host and Turok Dinosaur Hunter as "glitchy, freezes". |

Nothing above is "100% compatible". No game has been played past its first screens on the VC engine yet.

Pipeline cost on Apple Silicon: layout plus pack of a 53 MB base takes about 1.5 s of wall time, so there is no hot path worth tuning. The startup gain comes from ReadyToRun arm64 precompilation (1.85 s to 1.24 s).

Title keys: five keys from the public database at utik.91wii.com were saved into the user's settings.json (mode 600) after the user pointed to that site. They are checked against the SHA-1 list before use and are never printed or committed.

## Debugging notes for the Banjo-Tooie hang (2026-11-24)

What is known:

* **Reference run in ares (accurate emulator).** After a loading puzzle piece, Banjo-Tooie shows the Dolby legal screen over a rock and grass hillside, with the legal text drawn on top, then moves on. In Cemu the VC engine reaches that same hillside 12 s after start, draws it **without the text and without the loading puzzle**, and never moves on. So the game is frozen at the very first frames of that screen. The 3D background (one graphics task) is drawn; the 2D text (a later task) is not, and the game seems to wait for it. This is a hypothesis, not proven: a graphics microcode the VC engine does not handle would explain it, and would also explain Jet Force Gemini and Conker (no picture at all).
* **Cemu's GDB stub works.** `cemu --enable-gdbstub -g <rpx>` listens on port 1337 and halts at start. `c` continues, a raw `0x03` byte halts a running title, `qfThreadInfo` lists threads, `Hg<id>` then `p40` / `p43` read PC and LR, `m<addr>,<len>` reads guest memory (about 1 MB/s). Reply parsing must read raw bytes; an earlier attempt wrongly concluded that the stub ignored the interrupt. Clients: `tools/gdb2.py`, `tools/gdb-sample.py`.
* All guest threads are parked in the OS in the same places for Banjo-Tooie and for Banjo-Kazooie (which works), so thread states alone say nothing.
* The N64 RDRAM could not be located. The readable guest ranges are 0x01800000-0x01C00000, 0x02000000-0x50000000, 0xE0000000-0xE4000000, 0xE8000000-0xEA000000, 0xF4000000-0xFA000000 and 0xFFC00000-0xFFD00000. A search for the ROM boot code (three byte orders) and a scan for MIPS function prologues found nothing, and the same scan also finds nothing for Banjo-Kazooie, so the method is not able to see the emulated RAM. `lldb` attach needs a macOS Developer Tools approval that only the user can give.

What would continue this work: a way to see the N64 RDRAM and program counter of the running title (an `lldb` session once approved, or a breakpoint at the VC engine's display list entry through the stub), then use the ini `[BreakBlockInst]` / `[Cheat]` hooks or a ROM patch for the instruction that blocks. Until then none of Banjo-Tooie, Conker or Jet Force Gemini works on the Virtual Console path, and GoldenEye 007 and Turok were not run.

## Status of the other goals (2026-11-24)

* **Apple Silicon build.** The app is a self-contained `osx-arm64` build with ReadyToRun precompilation (window in about 1.24 s instead of 1.85 s, median of 3 launches on an M1 Pro). Packing a 53 MB base takes about 1.5 s, so there is no other hot path to tune. No GPU or Metal specific work was done.
* **UI.** The window was reviewed against the `/ui-guidelines` Avalonia checklist (accessibility, keyboard, focus, dark mode). Findings: accessible names are present on icon buttons, inputs and tiles; visible focus styles exist on the custom buttons; the one gap was the keyboard, which is now fixed with macOS shortcuts (Back ⌘←, Continue and Inject ⌘↩, Settings ⌘,) and a test. Contrast was measured from the theme tokens: every text pair is at least 5.07:1 in both themes (WCAG AA needs 4.5:1). The card border is only 1.45:1 (light) and 1.33:1 (dark); it is decorative, since inputs and buttons carry their own borders.

## More negative results and what they mean for a real Wii U (2026-11-24)

* **ROM size is not the cause.** The three failing games have ROMs larger than 16 MB (32, 32 and 64 MB). Banjo-Kazooie padded with zeros to 32 MB runs exactly like the 16 MB version on the same base.
* **It is not just slow.** Banjo-Tooie left running for 28 minutes (START pressed every 30 s) shows the same scene; only the water texture changes.
* **The community table describes real Wii U hardware**, not Cemu (its notes mention Loadiine and GX2). For Banjo-Tooie (Europe) on the F-Zero X US base it lists "works with ini" using exactly the ini this app writes, with a known crash at one spot in the Terrydactyland train cutscene. So the Banjo-Tooie freeze seen here may be specific to Cemu. This cannot be confirmed without a Wii U, so the title the app builds follows the documented recipe, and the Cemu result is reported as a Cemu result. Conker and Jet Force Gemini are listed as not working on real hardware too (no picture), so no known-good recipe exists for them.

The full list of ini keys the engine reads, and what was tried with the graphics task keys, is in `VC_INI_KEYS.md`.

A scan of 1.3 GB of readable guest memory for the code the engine's JIT emits to reach the N64 RAM (`lis r27,0x1337; ori r27,r27,0x2760`) found no match in 29 minutes, so that route to the RDRAM base is also closed with the stub alone.

## Reading the emulated N64 with lldb (2026-11-25)

The macOS Developer Tools approval was given, so `lldb` can attach to the Cemu copy. `tools/lldump.py` dumps the guest memory (about 1.4 GB, 80 s) and `tools/n64-state.py` reads the emulated N64 out of the dump. What this showed for Banjo-Tooie (F-Zero X base, hung on the first scene):

* **Where the RDRAM is.** The engine global at guest 0x10054490 holds the host pointer of the N64 RDRAM (0xF546A014 in that run, inside the 0xF4000000 pool that the GDB stub could not read) and 0x100541a4 holds its size, 8 MB. N64 address 0x80000000+X is RDRAM byte X.
* **The N64 CPU is idle.** Its registers (guest 0x132E6CD0) show it inside libultra's boot thread idle loop (`b .` at 0x80013620). Eleven libultra threads exist; all but the idle one are WAITING in `osRecvMesg` (saved PC 0x8002d778) with empty message queues.
* **Graphics and audio keep running.** The pending graphics task uses microcode F3DEX2 2.08 (string `RSP Gfx ucode F3DEX.NoN fifo 2.08`) with ordinary F3DEX2 opcodes, and its fields change between two dumps, so the scheduler is alive and the picture keeps being redrawn.
* **Who waits for what.** The game logic thread (id 2, priority 35) runs a frame and then blocks on queue 0x80080e30, which is signaled by the video thread (id 6, priority 127) through the helper at 0x80013450, only when the flag at 0x80042ab0 is 1 (it is 1). The video thread is blocked at 0x80015178 inside its frame pacing loop, waiting for a vertical retrace message on queue 0x80083470, which stays empty. The event table (0x8008a1f0) routes COUNTER and VI to the VI manager queue 0x8008b420, SP and DP to the scheduler queue 0x80082800, and SI to the queue 0x80083f70.

Two dumps taken 11.5 minutes apart show the same threads waiting on the same queues, with the read index of the retrace, scheduler and other queues advanced, so messages do flow. The ring buffers wrap, so the index alone does not give a rate. Banjo-Tooie is therefore not spinning and not blocked on an event that never arrives; what is still unknown is how fast the emulated N64 advances (a very slow retrace rate would look exactly like a freeze for 28 minutes) and what the game logic is waiting for after its frame. Next steps: find a monotonic counter (the libultra retrace count or the game's frame counter) and read it in two dumps to get the real rate, then compare with Banjo-Kazooie. This is a diagnosis in progress, not a fix.

### Banjo-Tooie: the frame loop runs, the game state does not advance (lldb sampling, 2026-11-25)

An earlier version of this section said the video thread was stuck in its frame pacing loop. That was wrong: two static dumps had caught the counter at the same value by coincidence. Live sampling (`tools/lsample.py`, about 0.3 s per sample, 24 samples) shows the opposite:

* The retrace event queue of thread id 0 (0x80083410) and the video thread queue (0x80083470) each receive about 15 messages per second. The VI contexts are consistent (retraceCount 1, current and next framebuffer equal).
* Thread id 0 increments the counter at 0x80083550 for every retrace message, and the video thread resets it to 0 at the end of each frame (loop at 0x80015164 waits for it to reach 2). The sampled value alternates between 0 and 1. So a frame completes about every 2 retraces, roughly 8 frames per second, against 25 frames per second that a PAL title should run (retrace 50 per second, so the emulated N64 runs at about a third of real speed here).
* The graphics lists are the same 2006 standard F3DEX2 commands in both slots, with no TEXRECT, and the audio tasks keep cycling.

So Banjo-Tooie is not blocked in its pacing loop. The game is running frames, slowly, but its own state machine stays on the first scene for at least 28 minutes, and the Dolby legal text that comes later is never drawn. The wait is therefore at a higher level (a flag or message that the first scene needs, for example the end of a load) and has not been found. Loader style threads (ids 3, 4 and 8) and the PI manager are all idle with empty queues. Next steps: find the game's state variable (compare the RDRAM of the same game in ares at the same point) and see what flag the first scene waits for.

## Display stretch and a test contamination found (2026-11-25)

* **Stretch to fill the screen.** The VC frame layout holds the game picture in a `frame` pane that is 1440 x 1080 (4:3) in a 1920 x 1080 layout, which leaves black bars at the sides on a 16:9 output. The widescreen patch (`N64FrameLayoutPatcher`, as in the original UWUVCI) sets that pane to 1920 x 1080. It was only reachable from the app and had no test; it now has tests on a synthetic layout, and `vc-layout` and `vc-pack` accept `--widescreen` and `--no-dark-filter`. Measured in Cemu with Banjo-Tooie on the real F-Zero X base: the picture covers 71% of the window width without it and 95% with it (the side bars shrink from 733 px to 125 px; the rest is the picture's own side crop). Only 16:9 is covered; a 4:3 window shows the 4:3 picture without bars already.
* **Stale saves contaminated the earlier ini tests.** The engine creates `Ucfze0.242.sav` in the title's save folder at the first save access (after about 1 to 2 minutes). It is 131072 bytes with `BackupType = 3` and 512 bytes with `BackupType = 0` (automatic). The earlier ini matrices reused whatever save the previous variant had left. Re-running the unmodified recipe and the automatic type with the save deleted first still leaves Banjo-Tooie on its first scene for the full run (about 5 minutes each), so the freeze does not come from the save either. Delete `mlc01/usr/save/00050002/<title id>/user/80000001/*.sav` between variants when testing.

## Banjo-Tooie runs in Cemu with SRAM or Flash saves (2026-11-25)

With the save deleted before each variant, `BackupType = 1` (SRAM) and `BackupType = 2` (Flash) take Banjo-Tooie past its first scene (a 46 to 47% change between captures, then the title screen and the game), while `BackupType = 3` (EEPROM, any size: 512, 2048, 4K, 16K) and `0` (automatic) stay stuck. The earlier ini searches never tried SRAM or Flash for this game, and their results were also contaminated by saves left by the previous variant. The lldb data fits: the SI thread waits for an event that never arrives, and EEPROM access goes through the SI, while SRAM and Flash use the PI DMA. So the EEPROM path of the engine hangs under Cemu; the community table reports the EEPROM ini working on a real Wii U, so the default profile is unchanged.

* `vc-layout` and `vc-pack` take `--save-type auto|sram|flash|eeprom`, and the Options page has a Save hardware choice (Profile, Automatic, SRAM, Flash, EEPROM). Profile follows the game database. Use SRAM to test in Cemu.
* Verified end to end in Cemu: `vc-layout ... --save-type sram --widescreen --no-dark-filter` on the F-Zero X base gives a title that reaches the title screen and gameplay, with the picture filling 95% of the window width.
* Conker (EEPROM 16K) and Jet Force Gemini (Flash) have not been retried with this finding yet.

## Banjo-Tooie (EU): the picture was drawn 5% short of the frame (2026-11-25)

With the widescreen patch the picture stopped at 95% of the window width, with a black bar on the right (the same 5% shortfall exists in the 4:3 mode, where the picture is also pushed to the left). Adding `[Render]` `ClipRight = 55` to the ini, the value the community uses to centre Banjo-Kazooie, made the picture fill 100% of the width in Cemu (28 gave 99%, the Banjo-Kazooie set of four clip values did nothing). The profile of Banjo-Tooie (Europe) now writes it. The US version was not measured and does not get it.

Observed while testing: after a fresh start Banjo-Tooie spends a while on its first scene before the title screen (up to a few minutes, longer when other Cemu windows run at the same time), and then plays. The game prints NO CONTROLLER because the Cemu keyboard profile maps no analog stick, no ZL or ZR and no HOME; a controller profile is the next step.

## Controller, accessories and the lldb limits (2026-11-25)

* **Banjo-Tooie never sees the controller.** In every run the game shows NO CONTROLLER (title, cutscenes, gameplay), ignores START and all the keys, and plays its intro and attract sequence by itself. Keys do reach the emulator: the Banjo-Kazooie title started the game with START in the same Cemu. So the cause is not the Cemu keyboard profile. I added ZL (Z), ZR (V) and Home (H) to the profile and a hypothesis for the stick (GamePad button ids go from 1 to 19, so the left stick axes would be 20 to 23 and the right stick 24 to 27); it could not be checked, because the game does not read the pad at all.
* **Accessory variants (title screen frames):** with the default Rumble Pak and with no Rumble Pak the game reaches the title and shows NO CONTROLLER in both. With `MemPak = 1` or `NoCntPak = 1` it stays on its first scene for the whole run (68 s), like the EEPROM save did. So any SI based peripheral access (EEPROM, Controller Pak) hangs the engine under Cemu, which fits the SI thread waiting for an event that never arrives.
* **Memory probes.** `lldb` attach takes about 45 s and fails or crashes before about 60 s of run time (a race in lldb while stopping and continuing in asynchronous mode). Loops of stop and continue also crash it. What works: one `lldb` per sample, after 60 s, reading the RDRAM in 64 KB pieces (`tools/dumpfull.py`, `tools/ctrl-probe.py`). The GDB stub is not reliable for game state: `c` does not seem to resume the PPC threads, and it reads zeros where `lldb` reads the real values. My earlier thread findings from the stub should be read with that in mind.
* Looking for the pad structure in the RDRAM (the A button bit 0x8000 while J was held) only found pointer lists, so the structure was not located.

Next steps: try the Wii U Pro Controller type in Cemu instead of the GamePad (the VC has separate handling for the GamePad, Classic and Pro types), and launch the title under `lldb` from the start to read the SI state in the first scene.

Update: the same input test with the emulated controller set to the Wii U Pro Controller type instead of the GamePad gives the same result (NO CONTROLLER in every frame, START and the other keys ignored, the intro plays by itself), so the controller type is not the cause either. Not tried yet: launching the title under `lldb` from the start to read the SI state in the first scene, and checking the Banjo-Tooie ini on a real Wii U, where the community table reports the game working.

## Reliable testing, and what the Banjo-Tooie ini keys do (2026-11-25, afternoon)

**Use a direct launch for hang tests.** The same title that reaches the title screen at about 30 s when Cemu is started directly (`tools/repeat-launch.py`, `tools/ini-variants.py`: plain `Popen`, output to /dev/null, nothing else touching the window) stayed on its first scene for the whole run when started through my earlier `vc-play.py` and `vc-matrix2.py` harness. I could not find which detail of that harness causes it (bringing the window to the front does not, and a plain copy of the folder does not). Results taken with that harness that are only about hangs should be treated as unreliable; the ones that were repeated with a direct launch are listed below.

Confirmed with a direct launch:

* EEPROM save (`BackupType = 3`): stuck on the first scene in 5 of 5 runs (79 s each). SRAM (`BackupType = 1`): the title screen at about 26 to 37 s and the game by about 62 s, in every run seen (with a fresh save and with the save of a previous run alike).
* Keys that make the game stay on the first scene when present: `TimeIntDelay`, `AIUseTimer`, `BootPCChange = 0`, `PlayerNum` (any value, including the default 4), `SIDelay` (any value, including 0, in `[RomOption]`; in `[RSPG]` it does nothing), `MemPak = 1`, `NoCntPak = 1` and removing `TrueBoot`. `TrueBoot = 1` is required. No effect on the result: `RetraceByVsync = 0` with `UseTimer = 1`, removing `[Input]` `StickModify`, `Rumble` on or off.
* The Banjo-Tooie profile is therefore close to the only working set of keys, which matches the community recipe.

**NO CONTROLLER.** None of the variants above removes it. The game's controller command block (the libultra PIF RAM at 0x8008B48C: four `FF 01 04 01` read commands followed by `FE`) is identical in RDRAM dumps taken with no key and with 15 different keys held, and its data bytes stay zero. (Retracted on 2026-11-25: a full RDRAM dump of F-Zero X, which does react to the keys, shows the same block at 0x800F9C50 with the same zero data bytes, so the zero block does not tell the two games apart and is not evidence that the SI response is missing.) The same keys do reach other titles (F-Zero X). The dark translucent box seen behind the characters is drawn behind the NO CONTROLLER text (it moves with it), and none of ten `[Render]` options changes it, so it most likely goes away with the controller problem.

Framing: the first scene shows a thin black bar on the right and the title and cutscenes a wider band at the top than at the bottom; neither was changed by `ClipRight = 55` alone, and `ClipTop` and `ClipBottom` have still not been measured on a title or cutscene frame.

## Conker and Jet Force Gemini with SRAM/Flash, and what the engine log says (2026-11-25)

Both built with `vc-layout --save-type` on the F-Zero X US base (EU ROMs) and launched directly in Cemu 90 s each; the engine's own console lines are in Cemu's `log.txt` (`[OSConsole]`).

* **Jet Force Gemini (SRAM and Flash alike):** now draws the Rare logo, then a dark scene with a small pak icon in the corner (before: no picture at all). The log holds about 208,000 `undefined microcode G1_RESERVED1/G1_RESERVED2` lines (136,787 and 71,894), with commands such as `0x05110020` and `0x07070038`. Opcodes 0x05 and 0x07 are TRI1 and QUAD in F3DEX2, so the engine is reading the game's display lists with its generation 1 (F3DEX1) parser, which treats them as reserved and draws no geometry. The engine data holds the names `G2_VTX`, `G2_QUAD`, `RUT_S2DEX1` and `RUT_S2DEX2` and parsers for F3DEX1, S2DEX1 and S2DEX2 only; no ini key selects the microcode. Fixing it means making the engine choose the generation 2 path for this game (a code patch of VESSEL.rpx), or finding out how it identifies the microcode.
* **Conker (SRAM):** stays on the Virtual Console card for the whole run. The engine reads the 64 MB ROM and its ini (`g_RomId 0x4e465550`), logs no microcode errors, and then prints one line per frame with `frameinstct = 0 frameblockct = 1 g_nN64CPUCmpCheckCt 1` (2,345 frames in 50 s), so the emulated CPU is running one block per frame: most likely a loop waiting for something (the same shape as the controller wait in Banjo-Tooie). The real save type of the game is a 16 Kbit EEPROM; EEPROM hangs Banjo-Tooie in Cemu, SRAM was used here as the Cemu workaround.
* The Banjo-Tooie title picture has a 12.5% band at the top and 1.2% at the bottom, and `ClipTop`/`ClipBottom` (15, 30, 47) change neither.

## Where the engine picks the microcode (VESSEL.rpx, guest addresses, 2026-11-25)

Found by scanning the code dump for the loads of the `undefined microcode` and `RUT_S2DEX*` strings (the strings sit above 0x10008000, so the loads are `lis 0x1001` plus a negative `addi`).

* `0x2069ac4`: the task start routine. It keeps a list of known microcodes keyed by the RSP task's code and data addresses (`r24`, `r26`). A hit copies the type from the entry (`+0x60`) into the object at `+0x203c` (store at `0x2069b38`).
* A miss (`0x2069bbc`) sums the 64-bit words of the code and data into `r30:r31` and compares that checksum against a chain of constants (the first ones start at `0x2069cb8`); the result goes to `+0x203c` at `0x206a52c`.
* `0x2069a68`: reads `+0x203c`; types 9 and 10 take one path, all others the other. `0x2058310` reads the same field and treats 7 as S2DEX1. The F3DEX1 parser (`0x20570b8` prints `undefined microcode G1_RESERVED1`) handles the generation 1 opcodes.
* Jet Force Gemini's microcode is not in that chain, so it falls to the default, which is the F3DEX1 path.
* A patch has to make `0x206a52c` store the type that selects the generation 2 parser for this game's checksum, or add the game's checksum to the chain. The type numbers for F3DEX2 are not yet known: next step is to log `+0x203c` for a game that is known to use F3DEX2 and compare. A patched `VESSEL.rpx` is needed for a real Wii U; a Cemu graphic pack patch of the same instruction is enough to test the idea in Cemu first.

## Negative results and discarded evidence (2026-11-25)

* **JFG microcode type test (does not work).** A Cemu graphic pack patch (`moduleMatches = 0xC0C21308`, `0x0206A314 = li r0, 9`, the default type written at `+0x203c` for unknown microcode) was applied (the log confirms the group) and changed nothing: still about 180,000 `undefined microcode` lines and the same dark scene. The field that selects the parser is probably `+0x2044` (the 5 and 7 families set by the checksum chain), not `+0x203c`. Do not repeat this patch; the next try is to change what the chain stores in `+0x2044`.
* **Discarded: every result taken with `vc-play.py` and `vc-matrix2.py`** (the old test harness). Launched through it, the same Banjo-Tooie title stayed on its first scene while a direct launch reached the title in about 30 s. Only the results repeated with `tools/repeat-launch.py` and `tools/ini-variants.py` are kept; they are in the section "Reliable testing" above.
* **Banjo-Tooie is not at 100% in Cemu.** Open: NO CONTROLLER and no input, the vertical band (12.5% top, 1.2% bottom, not changed by `ClipTop` or `ClipBottom`), and the dark box behind the NO CONTROLLER text. The community table lists the game as working on a real Wii U, so the controller failure may be specific to Cemu's handling of this engine; it has not been tested on hardware.

## Vertical bands are not specific to Banjo-Tooie (2026-11-25, direct launch)

The F-Zero X base (a working game, launched directly in Cemu for 60 s, no input) shows the same uneven bands as Banjo-Tooie on its title screen and a balanced picture in the race:

| Scene | Top band | Bottom band | Window body |
| --- | --- | --- | --- |
| F-Zero X title (twice, 17 s and 57 s) | 173 px | 47 px | 1,422 px |
| F-Zero X race (30 s and 43 s) | 76 px | 95 px | 1,422 px |
| Banjo-Tooie title | 178 px | 17 px | about 1,420 px |

So the offset follows the scene (the picture's own vertical position in the frame), not this game's ini: `ClipTop` and `ClipBottom` leave it unchanged, and a game that is known to work has it too. Treat it as an engine and frame layout effect to compare on a real Wii U, not as a Banjo-Tooie defect.

The saved N64 CPU register block in the controller dumps (`ctrl/idle.bin`, read at engine address `0x132E6CD0`) is all zeros, so those dumps do not show where the game's CPU is waiting; the dump script's register address or layout is wrong.

## Retraction: the PIF command block does not explain NO CONTROLLER (2026-11-25)

Full 8 MB RDRAM dumps, taken once with lldb after 68 s, of F-Zero X (reacts to input) and Banjo-Tooie (NO CONTROLLER): both hold four `FF 01 04 01` read commands followed by `FE` with all data bytes zero (F-Zero X at `0x800F9C50`, Banjo-Tooie at `0x8008B490`). The earlier reading of that block as a missing SI response was wrong. What differs between the two games is still unknown; the next comparison is the pad status the game keeps after its read (the `OSContPad` array and `osContStartQuery` result), found by following the pointer the game passes to `osContGetReadData` in each dump.

## NO CONTROLLER: port 1 answers with CONT_NO_RESPONSE_ERROR (2026-11-25, full RDRAM dumps)

Searching both full dumps for the libultra `OSContStatus` array (4 entries of `type u16, status u8, errno u8`, written by `osContStartQuery`) separates the two games:

| Game | Array | Entries |
| --- | --- | --- |
| F-Zero X (reacts to input) | `0x800DCE70` | `00 05 01 00` four times: all four ports normal controllers, `errno 0` |
| Banjo-Tooie (NO CONTROLLER) | `0x80083FA0` | `00 05 01 08`, then `00 05 01 00` three times: port 1 has `errno 0x08`, ports 2 to 4 are fine |

`0x08` is `CONT_NO_RESPONSE_ERROR` in `os_cont.h`. So the game's own query result says that player 1 gave no response while the other three ports did, which is exactly what the NO CONTROLLER screen reports. The cause is therefore in what the engine's emulated PIF returns for port 1 in the query for this game (the zero PIF command block is the same in both games and is not the difference). Next: find which engine setting changes the status of port 1 alone (the pak selection at `0x204b280`, the device initialisation in `trlEmuShellInputInitDevice`, or the per game ini), and check the array after a variant that boots, one at a time with the dump.

Variants tested with `tools/port1-errno.py` (direct launch, one full RDRAM dump after 68 s each, F-Zero X is the working reference): the base SRAM Banjo-Tooie title and the same title with `Rumble = 0` give the identical array at `0x80083FA0` (`00 05 01 08` for port 1, ports 2 to 4 normal), so the rumble pak setting does not change the status of port 1. The variants that hang the first scene (`MemPak`, `NoCntPak`, `PlayerNum`, `SIDelay`, `TimeIntDelay`) cannot be read this way because the game never reaches the query. The Apple Silicon work (the port to Avalonia and .NET 10 arm64, the wizard UI built with the /ui-guidelines checks, the `--widescreen`, `--save-type` and EU clip options) is already in main since v1.4.1; this round shipped no new code.

## Port 1 status: two more variants and how to read the array (2026-11-25)

* `delrumble` (the `Rumble` line removed, so the engine picks the pak) and `tpak` (`Rumble = 0`, `TPak = 1`) give the same array as the base title: `00 05 01 08` for port 1, ports 2 to 4 normal. No pak setting changes the status of port 1.
* How to read the entry (hypothesis, not yet checked against a second dump): in libultra `type` and `status` are only written when the port answers, and `errno` is taken from the answer's error bits (`0x08` means no response). So the `00 05 01` in port 1's entry is probably left over from an earlier query that worked, and the `0x08` comes from a later one. Banjo-Tooie repeats the query while NO CONTROLLER is shown; F-Zero X does not need to. To check: dump twice, early (before the NO CONTROLLER text) and late, and see whether the `errno` of port 1 changes from 0 to 8.
* GoldenEye 007 and Turok cannot be tried on this machine: the ROMs are not here (only Banjo-Tooie, Conker, Jet Force Gemini, Banjo-Kazooie, Majora's Mask and Pokemon Stadium 2 were found).
* Early and late dump (`tools/port1-early-late.py`, same title, dumps about 60 s and 85 s after launch): both show `00 05 01 08` for port 1. The hypothesis above is not confirmed or refuted: the status was already `errno 0x08` before the first dump, and lldb cannot attach earlier than about 45 to 60 s. Seeing the change from 0 to 8 would need a dump from the first seconds (for example a Cemu debugger breakpoint, or a graphic pack patch that logs the write).

## The engine's PIF command processor, and two refuted ideas for port 1 (2026-11-25)

Found from the string `Received empty PIF message.` (VESSEL.rpx, guest addresses; the 64 byte PIF RAM image is at `0x133002AC`):

* `0x2060F3C`: processes the PIF RAM. It walks the channels, and for each command dispatches on the command byte (a jump table for 0 to 7, and 0xFF for reset). The info command (0) for channel 4 answers as the EEPROM (`0x8000`, plus `0x4000` when the backup size is 2048); for channels 0 to 3 it calls `0x2060D90`.
* `0x2060D90`: for each controller channel, if the flag at `0x10054404` is 0 and the first word of the per port record at `0x100C097C + port * 0x58` (the Virtual Console controller state, set through `VC_setControllerInfo`) is 0, it sets bit `0x80` in the channel's receive size byte, which libultra reads as `errno 0x08` (no response). Otherwise it answers type 5 and a status byte from the `Rumble`, `MemPak` and `TPak` settings.
* `0x2061050` to `0x2061074`: a check that only runs for ROM ids starting with `NB7` (Banjo-Tooie): if the command's first byte has bit 7 or 6 set, the engine returns without processing it.
* The flag at `0x10054404` is the ini key `[Input] AlwaysHave`.

Two ideas tested and refuted, each with a direct launch, a full RDRAM dump after 68 s and the F-Zero X engine data as the reference:

* Connected state: in the engine data dumps both Banjo-Tooie and F-Zero X have the flag `AlwaysHave` = 1 and the per port records `[1, 0, 0, 0]`, so the connected check is the same in both games. A title with `AlwaysHave = 1` written in its ini gives the same array as before (`00 05 01 08` for port 1).
* The `NB7` check: a Cemu graphic pack that replaced the branch at `0x2061074` with a nop (applied, confirmed in the log) leaves port 1 at `errno 0x08`.

Also refuted: the counters that differ in the engine data (`0x13372440` to `0x13372540`) are instruction counts of the CPU recompiler's floating point handlers, not controller state.

What is still open: why port 1's receive size byte ends with the no response bit while ports 2 to 4 do not. The remaining places to look are the other commands the game sends to channel 0 (read buttons, `0x2061364` onward) and the code that writes the receive size byte back to the game's PIF buffer.

## PIF traffic log: the engine answers every port correctly (2026-11-25)

A Cemu graphic pack (`tools/graphicpack-piflog`) patches the engine's PIF processor to print each command and, at the common exit (`0x20616B0`), the processed PIF image through the engine's own `printf` (`0xE05DB8`), which shows up as `[OSConsole]` lines in Cemu's `log.txt`. Technique notes: the patch must be a `patch_*.asm` file (a `.origin = codecave` in `patches.txt` is rejected), the Cemu assembler has no `mfcr` (hook where the condition register is recomputed right after, here `0x2061078`), and `titleIds` in `rules.txt` must be the title's id. The pack is for development only; it prints thousands of lines.

Result for the Banjo-Tooie SRAM title, 72 s, 3,915 processed PIF images:

* The first message is the controller query. All four channels answer `ff 01 03 00 05 00 01` (type 5, status 1) with no receive error bit. The EEPROM query answers `00 80` (4 Kbit). A second single channel query is answered the same way.
* The game then probes the pak on all four ports (reads `tx 03 rx 21 cmd 02` and writes `tx 23 rx 01 cmd 03`); the reads return `80` fill bytes (a rumble pak), as set by `Rumble = 1`.
* From then on the game reads the buttons every frame (3,530 times, `ff 01 04 01` on four channels, data bytes zero with no key held). None of the 3,915 images has a receive error bit (`0x80`, `0x40`) on any command.

So the engine never reports "no response" to Banjo-Tooie, and the earlier work on the PIF processor, `AlwaysHave` and the `NB7` branch looked in the wrong place. The `errno 0x08` at `0x80083FA0` in the game's own RAM is not coming from a PIF error bit, and what that array is, and why the game shows NO CONTROLLER while all four ports answer, is open. Next: find what the game does with the query result (follow the reads of `0x80083FA0` in the game's code) and compare the same pak probe in F-Zero X, which does not probe paks at all.

## The game's PIF buffer equals the engine's, and BackupSize does not reach the EEPROM answer (2026-11-25)

Measured with the PIF log pack (the engine image and the buffer copied to the game printed side by side) and full engine data dumps after 68 s.

* The 64 byte buffer the game receives (`PIFGAME`, the copy destination) is byte for byte the engine's processed image. The PIF data reaches the game intact, so the NO CONTROLLER decision is inside the game's own code.
* EEPROM title (`BackupType = 3`, `BackupSize = 2048`, the community recipe): the game is alive at the end of the run (364 of the last 400 PIF messages are button reads, one batch per frame), but the first scene does not advance. It reads EEPROM blocks 0 to 0x0F only (`02 08 04 <block>`) and the EEPROM info answer is `00 80 00` (4 Kbit).
* Why 4 Kbit: the engine answers the EEPROM info with `0x8000`, and adds `0x4000` (16 Kbit) only when the backup size variable at `0x100543D4` is exactly `0x800` (`0x2061108`). In the EEPROM title that variable is `0x20000` (the default of the `BackupSize` key, read at `0x205FD1C`), not 2048. With `BackupSize = 0x800` written in hexadecimal it is `0x20000` as well. So in this engine the `BackupSize` key, in decimal or hexadecimal, does not reach the variable that decides the EEPROM size answer, and Banjo-Tooie (a 16 Kbit EEPROM game) is told it has a 4 Kbit one. (The backup type variable `0x100543D0` is `3`, as set.)
* Tested and refuted: a Cemu graphic pack that changes the default of the `BackupSize` key at `0x205FD20` from `lis r5,2` to `li r5,0x800` (applied, confirmed in the log) makes the engine announce 16 Kbit, and the EEPROM title still stays on the first scene for the whole 75 s run (frames at 17, 31, 44, 57 and 71 s are the same scene). The 4 Kbit answer is wrong for this game, but it is not what holds the first scene.

## Fixed: Banjo-Tooie NO CONTROLLER (2026-11-25)

Cause, from the game's own code (dumped RDRAM, MIPS at `0x8001660C`): Banjo-Tooie calls `osEepromProbe` and, when the result is below 2 (16 Kbit), writes `errno = 8` into the controller 1 status and shows NO CONTROLLER. The engine answered every EEPROM size query with 4 Kbit, because it adds the 16 Kbit flag only when its backup size variable is exactly `0x800`, and the `BackupSize` key never sets it. It was never a pad problem, which is why no pak, input or PIF setting changed anything.

Fix: the injector patches one instruction of the base's `code/*.rpx` (`li r11,0` to a `nop` in the EEPROM answer), found by its instruction sequence so it does not depend on addresses, with the CRC table updated (`RpxPatcher`, `VcEnginePatches`). The Banjo-Tooie profile now uses the SRAM save, because with the EEPROM save the first scene still does not advance in Cemu (a separate, open problem). Verified in Cemu with a title generated by the CLI on the F-Zero X base, no graphic pack: no NO CONTROLLER text on the title and the PRESS START prompt on the demo scenes.

Not verified: that keys reach the game (the key sender used here does not reach the engine, for any game), that the progress is saved (the game's EEPROM writes under the SRAM setting), and a real Wii U. The earlier claim that F-Zero X reacted to injected keys was wrong: its race was the title's demo.

## Banjo-Tooie US: the picture is 95% by 95% of the frame (2026-11-26)

Measured in Cemu with the US ROM (NB7E), generated by `vc-layout` on the F-Zero X base:

* The engine draws the picture 5% short of the frame on the right and 5% short at the bottom. In 4:3 that was a black bar on the right and one at the bottom, in 16:9 the same two bars.
* The engine honors only the first key of `[Render]`: with `ClipRight = 33` first, `ClipBottom` was ignored, and the reverse. Writing the four keys in the community order (`ClipBottom`, `ClipLeft`, `ClipTop`, `ClipRight`) still dropped `ClipRight`. So the ini cannot close both bars.
* The crop is now done in `FrameLayout.arc`: the frame pane's texture rectangle goes from (0,0)-(1,1) to (0,0)-(1 - 33/640, 1 - 24/480) (`FrameCrop`). `ClipBottom = 24` was the smallest bottom crop that closed the bar (20 left 12 px of 1496).
* Result with the generated US title: 4:3 has equal side margins (319 px each of 2560, the pane centred) and no bottom bar; 16:9 has no bar on any side.
* EU keeps no bottom crop: its picture is cut at the bottom, not short of it. Since 2026-12-16 its right bar is cut in the layout
  too (before that, `ClipRight = 33` in the ini).
* Also learned: the US picture shows the whole file select ("GAME 1: EMPTY" complete), so the cut at the bottom is specific to the EU (PAL) game. The two dark banners are the game's own translucent text backgrounds.
* Not tested on a real Wii U.

## Banjo-Tooie: draws that need a texture are told to sample none (2026-11-26, US ROM)

How it was found (Cemu 2.6 under Rosetta; screenshots are Cemu's own frame captures, so they work with the screen locked):

* In gameplay and on the pause screen some elements were missing: the counter digits next to the note, feather, egg and jigsaw icons, and the dust puffs under Banjo. mupen64plus (Rice and glide64mk2) draws them.
* The pixel shader of the engine reads `uf_remappedPS[0].z` as the mask of textures a draw samples (bit 0 TEXEL0, bit 1 TEXEL1). Showing it as a colour, it is 0 for those draws, so the shader never fetches their texture and the texel is 0.
* The engine builds the mask in the function at guest 0x2026600 (struct in r26, field +0, copied to +0xc8 at 0x2026964 and 0x2026984). Replacing the shader's tests with true brought the digits and the puffs back.
* Fix: `VcEnginePatches.SampleBothTextures` changes the two loads of the mask to `li r10,3`, found by instruction pattern, applied only to Banjo-Tooie. Checked in Cemu with a title made by the CLI: the digits of the pause screen show, and the title, file select and the first area (with its dialogue) look the same as before.
* `RpxPatcher` now takes the space up to the next section as the size limit. After one patch the section's recorded size shrinks, so a second patch that grew the stream by a few bytes was refused although the file had room.

Still open in Banjo-Tooie US (both absent from mupen64plus):

* A dark translucent rectangle at the bottom centre during gameplay and behind dialogue boxes: the HUD counter panel, drawn without its rounded shape. Its draw has the alpha of texel 0 as the combiner's D input and texel 0 alpha is 0; with sampling forced, texture unit 1 holds a wavy-edged alpha shape, but swapping the units did not fix it.
* The pause screen background is black (no frozen scene behind the menu).
* The 27 `[Render]` keys of the engine, tried one at a time, change neither (the engine reads only the first key of the section).
* Not tested on a real Wii U.

## Banjo-Tooie US: dark rectangle under characters and black pause menu (2026-11-27)

Two defects remain in Cemu with the Banjo-Tooie US title: a dark translucent rectangle under Banjo and the other characters, and a pause menu (START) that shows only the HUD over black. Instrumenting the engine in Cemu (graphic pack hooks, window captures) gives this chain:

* The rectangle is the character shadow. Its draw is the engine's generic RDP rectangle draw (call site `0x202c09c`, quad primitive `0x13`) with N64 blender word `0x504241`; skipping that call site removes the rectangle (and the shadow with it, so that is not a fix). The rectangles are strips 112 wide (x2 for 128, 144, 160, 176, 192 as the shadow scales with distance).
* The texture those draws sample is an R8 (I8) texture whose data is all zero, so the shader reads texel 0 as (0, 0, 0, 0): the blob shape is lost and the whole quad is blended with a flat alpha.
* The engine fills such textures from a CPU read-back of the picture: around `0x2032c30` it calls `GX2CopySurface` from the 640 x 480 RGBA8 output into an RGBA4 (3521 calls in a 140 s run) or R8 (1178 calls) surface, waits with `GX2DrawDone`, then reads that surface on the CPU and writes it into the emulated N64 RDRAM. The game reads that RDRAM as a texture (shadows) and as the saved picture behind the pause menu.
* Cemu's `GX2CopySurfaceInternal` (`src/Cafe/OS/libs/gx2/GX2_Surface_Copy.cpp`) compares only the bits per pixel of the two surfaces and returns without copying when they differ, with a debug-only log line. RGBA8 (32 bpp) to RGBA4 (16 bpp) or R8 (8 bpp) is therefore dropped and the read-back buffer stays zero.

So both defects have the same likely cause: the Cemu `GX2CopySurface` limitation with the engine's format-converting read-back. The official engine depends on that conversion on a Wii U, so the defects are expected to be absent on real hardware. This is not proven: no Wii U was available, and Cemu could not be changed here (no source tree). The shipped title therefore keeps the engine as it is. The experimental patch that hides these rectangles (five words in place: `0x202bf74` to `0x202bf84`, `blender == 0x504241` jumps to the draw exit `0x202c174`) works in Cemu but removes the shadows, so it is not applied.

Test notes: the `screencapture -l <window id>` capture works with the screen unlocked; graphic pack hooks must not start the codecave with a hook (put two `blr` first), and pointers read in a hook need a range check.

### Update (2026-11-27): the black pause background in Cemu

A clean pause (one START about 300 PIF reads after the first gameplay frame; repeated START presses toggle the pause and give misleading black frames) shows the whole menu (RETURN TO GAME, VIEW TOTALS, SAVE AND QUIT, the HUD counters), drawn correctly, over a black background from the first pause frame. A pause frame has about 115 draws (HUD and menu); the 3D scene is not drawn, so the background has to come from the engine's persistence of the previous picture.

What was measured (Cemu 2.6, graphic pack hooks, US ROM):
* Each N64 frame has two passes into two 640 x 480 RGBA8 buffers (A and B). The initial copy of the previous output (call site `0x2029868`, texture 960 x 720 = the output buffer) only goes to the first pass target; the output is rewritten from A in one host frame and from B in the next, so both buffers are shown on the TV in turn.
* Ruled out, one by one, in a clean pause: the copy-in quad (full 0,0 to 304,228 in game and pause), viewport and scissor, blend of the copy-in, `GX2ClearColor` and `GX2ClearBuffersEx`, a full-screen overlay (none), every texture class of the pause frame, the whole N64 draw list, the output shader (it only scales and biases), copying A into B at the start of pass two.
* A `GX2ClearColor` on A at the end of a frame does show on the TV, so hooks reach what is displayed: the black is in the content of both buffers.
* Not settled: whether the scene is lost in the copy-in or the game really expects the engine to keep the picture. Reading buffers back from a hook (`GX2CopySurface` to the engine's staging surface) returned zeros, and a `GX2ClearColor` on the auxiliary buffer hangs the title.

Test notes: the shader replacement and hook scripts are not in the repository; hooks must not start the codecave, and `GX2ClearColor` must only be used on the two pass buffers.

## Correction: the ini was written with LF, and the engine reads only half of such a file (2026-11-30)

The engine's ini parser needs CRLF (details and the parser model in `VC_INI_KEYS.md`). A number that ends at an LF makes the parser skip
the next line, so every ini this project wrote before this date reached the engine with every second key of a run missing. For the
Banjo-Tooie profile it kept `BackupType`, `EEROMInitValue` and `TrueBoot` and lost `BackupSize`, `RetraceByVsync` and `Rumble`.

What this changes in the sections above:

* **The ini variant results are unreliable.** Adding or removing one line moved which lines were dropped, so "this key keeps the first
  scene" (`TimeIntDelay`, `AIUseTimer`, `PlayerNum`, `MemPak`, `UseTimer` with `RetraceByVsync = 0`, removing `TrueBoot`, the 20 and 13
  variant matrices) mostly measured whether `EEROMInitValue = 255` survived. With CRLF `UseTimer`, `RetraceByVsync = 0` and the others
  boot Banjo-Tooie to the title and the intro like the base profile.
* **"The engine reads only the first key of `[Render]`"** was the same effect. With CRLF `ClipTop`, `ClipBottom`, `ClipLeft` and `ClipRight`
  can all be set, and no blank line is needed after a key. The layout crop (`FrameCrop`) for the US picture still works and was left alone.
* **"`BackupSize` never reaches the engine"** was the same effect again, and it is why the engine patch for the 16 Kbit EEPROM answer was
  needed. With CRLF `BackupSize = 2048` is read, as in the community ini. The patch is harmless and stays.
* **The key for the Controller Pak is `MemPak`.** The injector wrote `MemPack`, a name the engine does not have, so the games with a Controller
  Pak save (the Turok titles) never got one.
* On a console the LF title ran without `RetraceByVsync` and `Rumble`. If it was slow there, part of that may come from this.

## Speed, measured in Cemu (2026-11-30)

The engine prints `framect N` for every emulated frame with a time stamp in Cemu's log. N per second is how fast the emulated N64 runs
(60 is full speed), which the Cemu title bar FPS cannot show (it is the host presenting rate and sat at 20 to 30 while the game was
slower). Cemu 2.6 under Rosetta on an M1 Pro, Banjo-Tooie (US) on the F-Zero X (US) base, ini written with CRLF, 100 s per run, mean of
the windows from 40 s on (the logos run at 57, the title screen and the intro are heavy). Run to run noise is about 3, so only the
three first rows, each repeated, are conclusions. CRLF alone makes the Cemu run slower than the old LF ini (17 against 19.5), because it turns `RetraceByVsync = 1` on, and the timer is
slightly faster than before (20.6). The timer is nevertheless opt in (see the crash below): the default is the community recipe, which is the
one reported to work on a Wii U.

The engine already detects `b .` idle loops by itself (the idle check at `0x2073310` returned type 1 for the libultra idle thread of the
US ROM at `0x800136a0`, and the other loops at `0x8001eaf0`, `0x8002da18` and the boot panic loop at `0x80001958`), so the `[Idle]` table the
official inis carry is not needed for them.

| Variant | Emulated frames per second | Notes |
| --- | --- | --- |
| The LF ini of releases up to 1.5.11 (the engine sees neither vsync nor timer) | 19.6, 19.5 | what the console ran before this fix |
| CRLF, community recipe (`RetraceByVsync = 1`, no timer) | 17.6, 16.8 (13.0 and 14.3 with a cold shader cache) | what the same ini would do once the engine reads it |
| CRLF, `UseTimer = 1`, `RetraceByVsync = 0` (as the official Donkey Kong 64 ini and the community Banjo-Kazooie ini) | 20.4, 20.8 (16.2 to 20.8 in six other runs) | opt in (`--pacing timer`, Options choice): not confirmed on a console |
| plus `FlushMemEachTask = 0`, `Resample = 31900` | 16.9 | no change |
| plus `[Cmp]` `BlockLimit = 65536`, `BlockSize = 262144` or `FrameBlockLimit = 100000` | 16.4, 20.6, 18.9 against 18.6 and 19.9 for the control | no change |
| plus `FirstFrameAt = 1000`, `AIUseTimer = 1` or `AIIntPerFrame = 1` | 14.6 to 19.9 | inside the noise |
| `[Cmp] W32OverlayCheck = 0` (the DK64 ini sets it) | does not start | Banjo-Tooie never reaches its first frame |
| `RSPMultiCore = 1` (the DK64 ini sets it) | Cemu crashes within 20 s | SIGBUS or SIGSEGV at different places, also with Cemu in single core mode, so not only a thread race; untested on a console, not used |

Other bases (same ROM, same ini, no engine patches, 110 s): Ogre Battle 64 (engine build 2395), Excitebike 64 (2404) and F-Zero X (2428)
run Banjo-Tooie the same, about 20 FPS on the title screen and 170% CPU. Bomberman 64 and Harvest Moon 64 have the very same `VESSEL.rpx` as
F-Zero X. The older engines (Donkey Kong 64, Mario Kart 64, Pokemon Snap; builds 1680, 2043 and 2195, from 2015 and January 2016) show
nothing for 110 s. The engine patches (EEPROM answer, texture sampling) find nothing to patch in any build before 2427, so only the
F-Zero X, Bomberman 64 and Harvest Moon 64 engine can take them. The F-Zero X (US) base stays the one to use.

`lldb` can no longer attach on this machine (Developer mode is off), so the guest memory work of the earlier sections could not be repeated.

## Banjo-Tooie (US) at 864 x 648 is an option, not the default (2026-11-30)

The engine draws into a 640 x 480 canvas and scales it to the 720p TV, which makes the picture soft. The ini keys `[Render] CanvasWidth`
and `CanvasHeight` change the canvas (they work now that the ini is read completely, see the correction above). On a Wii U 864 x 648 was
reported sharper, but 1.5.13 showed what it costs there: **no shadows and a pause menu background stretched on the vertical axis**. The engine reads the
frame back assuming 640 x 480 (the section of 2026-11-27 above: `GX2CopySurface` of the 640 x 480 output into the RGBA4 and R8 surfaces that the shadows
and the pause background are made of), and at any other canvas that read-back is wrong. So 640 x 480 stays the default and 864 x 648 is an option
(`--canvas 864x648`, the "sharper picture" switch, which says what it costs); `vc-layout` and `vc-pack` take `--canvas <w>x<h>` (`--canvas 640x480` goes back),
and the Options page has a switch.

* **There is a hard ceiling.** The canvas buffers come out of the 32 MB MEM1 together with the 8 MB N64 RDRAM. In Cemu the free MEM1 after
  start is 637 KB at 640 x 480, 103 KB at 864 x 648 and 61 KB at 896 x 672. From 912 x 684 the log prints `trlMemAllocMEM1 fail` and the engine
  crashes at boot, as it does for 960 x 720 and 1280 x 960. The console has the same 32 MB, so `--canvas` refuses anything above 896 x 672 and
  864 x 648 is the size to keep (896 x 672 leaves almost nothing).
* **Shadows.** With a canvas other than 640 x 480 the console's frame buffer read-back is wrong, so the shadow strips hold data that is not the
  silhouette and the engine draws nothing. Drawing the ellipse regardless (`--shadow-always`, an Options switch) brings the shadows back, but that code
  path has only ever run in Cemu, so it is opt in. Without it Banjo-Tooie (US) has no shadows at 864 x 648 on a console (the state the owner saw);
  the silhouette of the console is only seen at 640 x 480.
* Checked in Cemu 2.6: the title screen and intro render at 864 x 648 with the layout crop unchanged, and the emulated speed is the same
  within noise (18.5 against 20.8). The picture edges are smoother; the title logo and the 2D art look the same because they are
  low resolution in the ROM. Not checked on a Wii U with this build.

## A console crash after skipping the intro, and what the defaults are now (2026-11-30)

The first 1.5.12 default (timer pacing, 864 x 648, ellipse forced on) installed on a Wii U played the intro, then showed a blue screen and
rebooted the console right after the cutscene was skipped, which is when the game enters the file select and reads its save. It does not
reproduce in Cemu, also not with an old 131072 byte save next to the new 2048 byte size (the engine uses a fixed 128 KB save buffer) and with
START forced through the PIF (`tools/graphicpack-forceinput`: the file select shows "GAME 1: EMPTY"). What reached the console for the first time
in that build: the ini read completely (`Rumble`, `BackupSize`, `RetraceByVsync`), `UseTimer`, and the shadow ellipse path, on top of the
864 x 648 canvas that did run on a console in 1.5.11.

1.5.13 went back to the pieces with evidence on a console (the community ini, 864 x 648, no forced ellipse, no timer). It did not crash, which clears the
fully read ini of blame: the crash came from `UseTimer` or the forced ellipse. But on the console it was **very slow**, had **no shadows** and a **stretched pause
background** (both from 864 x 648, see above), and a sound glitch when the intro is skipped (probably a load stall of a slow game; not reproduced).

The 1.5.14 defaults: the engine's 640 x 480, and **no pacing key at all** (`RetraceByVsync = 0`, no `UseTimer`), which is what the 1.5.11 console builds really
ran with (the LF ini had lost both keys) and is faster than the vsync recipe in Cemu (19.5 against 17.2). `--pacing none|timer|vsync` and an Options choice
select another one; `--shadow-always` and 864 x 648 are opt in. The timer, the fastest in Cemu (20.6), stays opt in until the console bisection says
whether it or the forced ellipse caused the blue screen.

`vc-layout` and `vc-pack` now refuse an option they do not know: a badly split `--pacing vsync --canvas 640x480` used to be ignored without a word and produced
three identical titles.

## Every N64 inject fills the 4:3 frame, and renders at 864 x 648 (2026-12-16)

Measured in Cemu 2.6 with the games the UWUVCI compatibility data lists as working, plus the official releases of the bases on disk.
Banjo-Tooie was left out of this round. Black bands are in lines of 480 (top, bottom) and columns of 640 (left, right), the smallest
value seen over several captures.

| Game (base) | Before: top, bottom, left, right | After |
| --- | --- | --- |
| Banjo-Kazooie EU (Donkey Kong 64 EU) | 0, 0, 0, 55 | 0, 0, 0, 0 at 640 x 480 and at 864 x 648 |
| Bomberman 64 US | 11, 13, 15, 17 | 0, 0, 0, 0 |
| Donkey Kong 64 EU | ?, 14, 11, 14 (the top was only seen in the dark intro) | 0 on the three measured sides |
| Mario Kart 64 US | 0 (Nintendo's ini has `ClipRight = 2`, which an inject used to drop) | 0, 0, 0, 0 |
| F-Zero X US (official release, layout cut added) | 15 to 31, 17 to 31, 23, 23 | 0, 0, 0, 0 in races and title screens with a cut of 31, 31, 23, 23; split screen loses 16 lines of scenery, not of the HUD |
| Majora's Mask EU (F-Zero X US) | 63, 63, 0, 0 | 0, 0, 0, 0: the game no longer draws its letterbox (see below) |
| Donkey Kong 64 US, Harvest Moon 64, Pokemon Snap, Excitebike 64 | 0, 0, 0, 0 | listed as full frame, not cut |

* **The cut is made in `FrameLayout.arc`**, by shrinking the texture rectangle of the `frame` pane, so what is left is stretched over the
  4:3 frame. The `[Render]` Clip keys were tried first: in Cemu they work on the 2016 engines, but the 2015 engine of the Donkey Kong 64
  base ignored them there, and they count canvas pixels. All nine bases on disk have the same pane. A layout that cannot take the cut keeps its
  bars and the inject still succeeds. An ini that sets a Clip key above zero frames the picture itself and is not cut again.
* **The values per game** are in `src/UWUVCI.Core/N64/Data/n64-picture-clips.txt`, shared with the Windows app: measured here, or
  published by UWUVCI (UWUVCI-IMAGES `game.ini`) and by Nintendo's inis in the official releases. A game that is not listed loses 16
  pixels on each side, the usual overscan margin. A listed game keeps its bars only where the game itself draws them.
* **Majora's Mask** draws its own 64 line bars (32 of 240) in cutscenes, on the title screen and while targeting: two
  `gDPFillRectangle` commands from its ShrinkWindow code, which also shrinks the 3D viewport. Cutting the layout would cut the HUD in
  normal play, so the game is told not to draw them: `ShrinkWindow_Update` stores the height with `sb t8,1(t9)` at `0x80161ED4`, and a
  `[Cheat]` rewrites it to `sb zero,1(t9)`. The whole screen is then rendered, so nothing is lost. Cheat **type 2** is needed: the
  engine compares and rewrites it every frame, while type 1 is written once, before the game has loaded its code (no effect). Found by
  comparing RDRAM in mupen64plus, checked there and on the VC engine in Cemu. A `[Cheat]` applies only to the exact ROM (by header
  checksums); another version keeps its letterbox until its address is found with its ROM.
  * **Majora's Mask (USA) 1.0:** the same store is at `0x80160D64`. At 640 x 480 the title screen has 66 black rows above and below
    in mupen64plus; with the cheat, none.
  * **Ocarina of Time (USA) 1.2** keeps the size in a global (`sLetterboxSize`), read by `Letterbox_GetSize`. Two calls use it to
    draw: `View_ApplyLetterbox` (the scissor) at `0x80092190` and `Gfx_SetupFrame` (the bars) at `0x8007F7E0`. Each `jal` is
    rewritten to `addiu v0,zero,0`. Both are needed: with the size forced to 32, one alone still shows 64 rows of bars, both
    show none. The call from the pause code is left alone, so pausing keeps working during a cutscene. Found in a mupen64plus RDRAM
    dump, checked by rendering. Not run on the VC engine or on a console.
  * Not covered, no ROM here: Majora's Mask Japan and 1.1, Ocarina of Time 1.0, 1.1, Europe and Japan.
* **864 x 648 is the default.** All nine bases boot with it in Cemu without an allocation failure, and it is the largest size that has
  run on a Wii U (896 x 672 leaves 61 KB of MEM1). Games known to read the drawn picture back keep 640 x 480 (the "640" line of the
  data file), because the console gets the read-back wrong at any other size. That list comes from what these games are known to do, not
  from a console test of each one. Cemu drops the read-back copy, so a broken effect cannot be seen here: choose Original in the app
  (`--canvas 640x480`) if a pause screen looks wrong or a game runs slowly.
* **Not covered.** The native not64 engine is unchanged; one capture (Conker, Europe) fills the whole height, with 3 to 4 of 640 columns black at the sides. An F-Zero X ROM
  injected with the generic profile stops Cemu with a bus error at both sizes and also with the untouched layout, so it is not caused by
  this change; the official release with its own ini runs. Nothing here was tested on a Wii U.

## 30 US ROMs injected and run in Cemu (2026-12-18)

Each ROM was injected with `vc-layout` into a base and run in Cemu 2.6 for 2 minutes, with the window captured at 60, 90 and 120 seconds and the black
bands counted by `tools/black-bars.py` (lines of 480, columns of 640, inside the 4:3 area). Base: Mario Golf (US) unless said otherwise. The seven games the
compatibility list marks as broken are blocked by the app and were not run.

| Result | Games |
| --- | --- |
| No black band in any capture | Banjo-Kazooie, Bomberman 64, Mario Kart 64, Paper Mario, Pokemon Stadium, Turok Dinosaur Hunter, Yoshi's Story, Diddy Kong Racing (F-Zero X base), Pokemon Snap (Mario Kart 64 base), Super Mario 64 (after the fix below) |
| No band after the cut measured here | Mischief Makers (the game draws a black frame of 30, 42, 57 and 35 of 640 x 480, now cut), Donkey Kong 64 (22, 22, 19, 22), Kirby 64 (19 on each side; the HUD of a stage leaves 6 more lines of the game's own margin at the bottom) |
| Letterbox gone | Majora's Mask and Ocarina of Time (see above): the title screen runs without bars |
| About 2 columns left | F-Zero X: 2 of 640 on the right in two of three captures |
| Did not start in Cemu (0 FPS and a black picture for 260 s) | Killer Instinct Gold (F-Zero X base), Castlevania and Castlevania Legacy of Darkness (Excitebike 64 base), Pokemon Stadium 2. Not measured; the cause is not known |

* **Super Mario 64 (USA) did not start at all** with the generated ini (0 FPS for 260 s, on the Mario Golf and Donkey Kong 64 bases). Nintendo's own ini for
  it has an `[Idle]` section, and adding only that section to the generated ini is enough: 30 FPS and no bars. `UseTimer` alone and `[BreakBlockInst]` alone
  did not help. The inject now copies that section from the official ini in the base's `content/config` (named U + game code + ROM version, for example
  `Unsme0.005.ini`), for a verified dump of a game listed as needing it. Donkey Kong 64's official `[Idle]` was tried too and takes the game from 30 to
  6 FPS in Cemu, so it is not used. Which other games need theirs is not known: the four that did not start have no official ini in this base.
* The cuts of Donkey Kong 64, Mischief Makers and Kirby 64 are the border that a 16 pixel cut (or none) left on the Mario Golf base. The Donkey Kong 64 US
  row used to say 0, which was measured on that game's own base (a 2015 engine that already fills the frame); on a newer engine that left 3 to 4% of black
  at the sides. The top of Donkey Kong 64 was seen only in a dark scene and is taken equal to the bottom.
* Majora's Mask runs at 14 to 20 FPS and Ocarina of Time at 20 (both games run at 20 on the N64). Not run on a Wii U.

## Mischief Makers cut a little of the picture (2026-12-19)

A player saw part of the picture cut on a Wii U. In mupen64plus and in Cemu the cut equals the game's own black frame (42, 56, 30, 36 against 42, 57, 30, 35)
on the title, the menu and the first conversation, so nothing of the game is cut there. mupen64plus stops at that first conversation (the picture stays still
for 20000 frames with more buttons pressed), so no later scene was measured, and a scene that draws past the frame could be cut. The row now keeps 6 pixels
less on each side (36, 51, 24, 29) until the scene is known. The same limit holds for every row of `n64-picture-clips.txt`: each is the smallest border seen
in the scenes the scripted run reached (title, menus and the first scenes), not in the whole game.

## Reinstalling a package (2026-12-19)

The title id used to be drawn at random for every inject, so a rebuilt package was installed as a second title with the same name and the first one kept
running (the second console test opened the old Pokemon Stadium 2, installed 16:39, instead of the new one, 20:29). The id now comes from the ROM
(a hash of its bytes): the same ROM always gets the same id, so installing a rebuilt package replaces the earlier one and keeps its save. Packages made
before this change have random ids and still need to be removed once in Data Management.

## Measuring the border of any N64 game without a Wii U (2026-12-18)

`tools/mupen-borders.py` boots a ROM in mupen64plus with a controller plugged in, reads the 640 x 480 picture every 15 frames and prints the smallest black
border per edge. It takes about 20 seconds per game and needs no base, no title key and no Cemu, so it also covers the games that do not start in Cemu.
Against the Cemu measurements it differs by 1 pixel (Bomberman 64 12, 14, 16, 16 against 11, 13, 15, 17; Donkey Kong 64 20, 22, 20, 22 against 22, 22, 19, 22;
Kirby 64 18, 20, 20, 18 against 19 on each side).

The border is not in the video registers. For Bomberman 64 the VI window is the full one (`H_START` 108 to 748, `V_START` 37 to 511): the black is inside the frame
buffer, drawn by the game. That is the difference with DuckStation, whose PS1 GPU states the display range, so it can crop to it. On the N64 the equivalent is
to look at the picture, which is what the tool does, offline and per game, and the result goes into `n64-picture-clips.txt`. Detecting it while the game runs
would mean patching the VC engine (`VESSEL.rpx`) for every build, with no Wii U here to try it on; bundling an emulator in the app only to measure was not done.

The tool can press buttons: `--press 120` plugs in a controller that a script drives (`tools/mupen-input-script.c`, built with clang on first use) and holds
Start, then A, every 120 frames, which gets past the title, menus and prompts into the first scenes. `--patch ADDR=INSN` applies the letterbox cheats
of the data file (Majora's Mask with `80160D64=A3200001`: 66 black rows above and below without it, none with it).

Result for the 30 US ROMs, 9000 frames each with `--press 120`, against the cut the app applies (the table before 2.5.2 for the two rows marked *):

| Raw border (top, bottom, left, right) | Games |
| --- | --- |
| 0 to 3 on every edge, the usual 16 pixel cut is more than enough | Banjo-Kazooie, Banjo-Tooie, Castlevania, Conker, Diddy Kong Racing, Earthworm Jim 3D, GoldenEye, Killer Instinct Gold, Majora's Mask (patched), Ocarina of Time, Mario Kart 64, Ogre Battle 64, Paper Mario, Pokemon Snap, Pokemon Stadium and 2, Turok Dinosaur Hunter, Turok 2 and 3, Yoshi's Story |
| Up to 16, covered by the 16 pixel cut | Star Fox 64 (14, 16, 16, 14), Super Mario 64 (16, 16, 0, 0) |
| More than 16, covered by their own row | Bomberman 64, Donkey Kong 64, F-Zero X, Kirby 64, Mischief Makers |
| Wider than the cut* | Castlevania: Legacy of Darkness (14, 16, 24, 22: 8 and 6 columns would have stayed black at the sides; now has its own row, measured here only, the game does not start in Cemu), F-Zero X (the Cemu run showed 2 columns on the right; the right cut is now 25, and three Cemu captures at 57 to 59 FPS show none) |
| Wider than the cut, but blocked by the app | Turok Rage Wars (41, 24 rows in some scene), Jet Force Gemini (39 and 40 columns at the sides in the title) |

So with the table of 2.5.2 no game that the app lets through is left with a black border in the scenes reached. Not reached: scenes that the two buttons do not
get to (deep gameplay, or a letterboxed cutscene later in a game), and Killer Instinct Gold, where the pressed buttons led to a black picture (its title-only run
gave 0, 0, 0, 0). Differences of 1 to 3 pixels between this tool, Cemu and the table are within what each of them can resolve (the engine draws the picture 2 or 3
pixels off in some builds); where Cemu showed more, the table follows Cemu.

## What the first console test of the 2.5 packages showed (2026-12-18)

The user installed packages made with 2.5.x on a Wii U. Two games did not work and the artwork of games without an official one was off the template.

* **Pokemon Stadium 2 (USA) showed a black screen**, although the list says it works on Mario Golf. The generated ini had only `BackupType = 2`. The community ini of the game
  (UWUVCI-IMAGES `n64/NP3E/game.ini`, which UWUVCI itself starts from, and what the list calls "the config ini provided") sets `UseTimer = 1`, `Rumble = 0` and
  `[Render] NeedPreParse = 1`. Cemu, same base: generated ini 0 FPS; community ini 30 FPS; generated ini plus only `UseTimer = 1` 30 FPS; plus only `NeedPreParse` or
  only `Rumble = 0` still 0 FPS. The same missing ini explained Super Mario 64 (see above) and Diddy Kong Racing.
  The inject now starts from the community ini of a verified dump when there is one (21 of the 22 games tried have one), and fills in from the game profile what it
  does not set; where both set a key, the community's wins. Its `Clip` keys are dropped (the cut is made in the frame layout), and the letterbox cheats of this project
  are numbered after the ones it has. A ROM that is not a verified dump keeps the profile alone.
* **Diddy Kong Racing (USA) was injectable and is unplayable.** The list has one report, status "issues", with the note "game will boot, missing and messed up graphics,
  sound works but stutters, somewhat playable but unplayable". It was dark and near 0 FPS on the console. A game whose best reports are all "issues" and all say
  unplayable, or that it does not work, is now blocked like a broken one (this also catches Hey You Pikachu). Games with "issues" that are playable stay open.
* **Artwork off the template.** The TV screen and the icon of a game without official artwork were a bare picture. They are now composed in the Virtual Console template:
  the TV screen is the frame that the Windows app already has (picture in the box, name, "Players"), and the icon keeps the bands that every official icon shares, with
  the "Virtual Console" strip. A game with no picture at all gets its drawn card inside the same template. The release year is left out because the data has none.
  The same session found that a slow raw.githubusercontent.com (7 to 16 seconds per file) made the 10 second timeout return a drawn card instead of the artwork;
  downloads now wait 30 seconds and try three times.

## The other Virtual Console systems, injected only by the Windows app (2026-12-17)

**None of these was run or measured**: there is no base title, ROM or title key for them here, and no Windows machine. What follows is
what outside sources say about the picture the official emulator already draws.

| System | Default picture on a 16:9 TV | Source | Change made |
| --- | --- | --- | --- |
| NES, SNES | 4:3 at full height, black only at the sides | [ChangeAspectRatio](https://github.com/andot/ChangeAspectRatio) README and source | The Pixel Perfect option, which narrowed it to 16:15 or 8:7, was removed |
| Game Boy Advance | 3:2 at full height (1620 x 1080), black only at the sides | [ConsoleMods, GBA video output](https://consolemods.org/wiki/GBA:Video_Output_Notes) | None. It is not 4:3, and on a 4:3 output it would have bars above and below |
| Game Boy, Game Boy Color | Run by goomba inside the GBA picture: 160 x 144 in 240 x 160, so 8 lines of border above and below are expected | the two resolutions | None |
| TurboGrafx-16 | 4:3 by default, other sizes in the Virtual Console menu | [Siliconera](https://www.siliconera.com/wii-us-turbografx-16-virtual-console-games-offer-screen-settings/) | None |
| Nintendo DS | Two 4:3 screens placed in layouts with a background | the DS screen size | None |
| MSX | Unknown | | None |

To close this, one base title of each system (with its title key), a ROM for it and a Windows PC or a Wii U are needed. Capture the
picture and count the black bands with `tools/black-bars.py`.
