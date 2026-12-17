# Keys the Wii U N64 Virtual Console engine reads from the game ini

Extracted from the strings of the engine (VESSEL.rpx) loaded in Cemu, so these are names the engine knows, not documented behavior. Meanings marked "?" are guesses from the name. Values are numbers or 0/1 unless stated.

## The ini must have CRLF line endings

The engine reads the ini with its own state machine (VESSEL.rpx at `0x2003198`, F-Zero X base). A number ends at the first
character that is not a digit; that character is consumed and the parser then skips to the end of the line. With LF endings the
character that ends the number is the LF, so the whole next line is skipped. With CRLF the CR ends the number and the LF starts the
next line, so every line is read. `VcIni` writes CRLF, and `VcIniEngineParserTests` carries a model of this parser.

Before 2026-11-30 the injector wrote LF. For the Banjo-Tooie ini the engine saw only `BackupType`, `EEROMInitValue` and `TrueBoot`;
`BackupSize`, `RetraceByVsync` and `Rumble` were dropped, and adding a key moved which lines were dropped. That is the source of the
earlier "only the first key of `[Render]` is read", "`BackupSize` never reaches the engine" and "this key hangs the first scene"
findings, which are corrected in `COMPATIBILITY.md`. The same holds for hand written inis: `vc-layout` and the app convert a custom
ini to CRLF when they copy it.

The key is `MemPak` (the engine has no `MemPack`). Keys are looked up by name (`iniGetInt`, `0x2003978`), so their order does not matter.

## Defaults when a key is missing

Read from the calls to `iniGetInt`; sections are the ones listed below. `[RomOption]`: `Rumble 0`, `TPak 0`, `MemPak 0`, `NoCntPak 0`,
`TimeIntDelay 0`, `UseTimer 0`, `RetraceByVsync 0`, `TrueBoot 0`, `BootPCChange 1`, `TicksPerFrame 781250`, `RSPMultiCore 0`,
`AIUseTimer 0`, `AIIntPerFrame 0`, `RamSize 0x800000` (8 MB, so the Expansion Pak is already on), `BackupType 0`,
`BackupSize 0x20000`, `EEROMInitValue 0`. `[Render]`: `CanvasWidth 640`, `CanvasHeight 480`, `bForce720P 1`, `ZClip 1`,
`UseColorDither 1`, `FogVertexAlpha 1`, `FirstFrameAt 0`, every `Copy*` key `0`. `[Cmp]`: `OptEnable 1`, `BlockSize 0x20000`,
`BlockLimit 0x8000`, `W32OverlayCheck 1`. `[RSPG]`: `RSPGDCFlush 1`. `[Sound]`: `Resample 32000`. `[Input]`: `StickModify 1`.

* `[RomOption]`: BackupType, BackupSize, EEROMInitValue, RamSize, RomType, Rumble, TPak, MemPak, NoCntPak, PlayerNum, UseTimer, RetraceByVsync, TrueBoot, BootPCChange, TLBMissEnable, TicksPerFrame, TimeIntDelay, AIUseTimer, AIIntPerFrame, RSPMultiCore, RSPMultiCoreInt, RSPAMultiCoreWait, FrameTickHack, Hack0, Hack1, Hack2, Hack3, Hack32, BufFull, BufHalf, BufHave, rxBufFull, RomHack, SpecialInst, FGISPDFURL, PDFURL.
* `[RSPG]` (graphics task): RIntAfterGTask, GTaskDelay, RDPDelay, RDPInt, Skip, WaitOnlyFirst, WaitDelay, SIDelay, RSPGDCFlush.
* `[Render]`: FilterHack, ClipTop, ClipBottom, ClipLeft, ClipRight, ZClip, CopyDepthBuffer, CopyColorBuffer, CopyMiddleBuffer, CopyColorAfterTask, CopyAlphaForceOne, DoubleFillCheck, InitPerspectiveMode, ConstValue0..2, useViewportZScale, NeedTileSizeCheck, TileSizeCheckSpecial, PolygonOffset, PreparseTMEMBlock, NeedPreParse, TLUTCheck, CheckTlutValid, bCutClip, ClearVertexBuf, FlushMemEachTask, ForceFilterPoint, ForceRectFilterPoint, CalculateLOD, FirstFrameAt, TexEdgeAlpha, UseColorDither, DepthCompareLess, FogVertexAlpha, bForce720P.
* Other sections: `[Sound]`, `[Input]`, `[Idle]`, `[BreakBlockInst]` (Address, Inst, JmpPC, Type, Count), `[Cheat]` (Addr, Value, Bytes), `[Cmp]`, `[Cheat]`.

The engine contains a real RSP emulator and display list parsers for F3DEX1, S2DEX1 and S2DEX2 (strings such as `Unhandled F3DEX1 command`, `undefined microcode`, `ParseGBI [F3DEX1]`). Those messages never appeared in the Cemu log for Banjo-Tooie.

## What was tried on Banjo-Tooie (Cemu, F-Zero X US base)

* Same picture as with no extra key: WaitOnlyFirst, WaitDelay, SIDelay, TimeIntDelay, TLBMissEnable, BootPCChange, FrameTickHack, AIIntPerFrame, NoCntPak, RSPAMultiCoreWait (value 1).
* `RIntAfterGTask`, `GTaskDelay`, `RDPDelay`, `RDPInt` and `Skip` (value 1) change the behavior: the loading puzzle piece appears, but Cemu then presents about 0 frames per second and the picture does not progress in 5 minutes. These keys likely take other values than 1; the right values are not known.

## Clip keys

`[Render] ClipTop`, `ClipBottom`, `ClipLeft` and `ClipRight` cut that many canvas pixels and stretch the rest (scale them with the canvas).
In Cemu the 2015 engine of the Donkey Kong 64 base (SVN 1680) ignored them, so the injector cuts the frame layout instead (see
COMPATIBILITY.md).

## Canvas size limit (MEM1)

`[Render] CanvasWidth` and `CanvasHeight` set the internal render size (default 640 x 480). The engine takes its color and depth
targets from MEM1, the 32 MB of eDRAM, together with the 8 MB N64 RDRAM and the 720p TV and GamePad buffers. Measured in Cemu
(the allocator logs `Free size of MEM1`): free MEM1 after start is 637 KB at 640 x 480, 103 KB at 864 x 648 and 61 KB at 896 x 672.
At 912 x 684 and above the pitch grows to the next 64 pixel step, the log prints `trlMemAllocMEM1 fail`, a buffer pointer stays null and
the engine crashes at boot (960 x 720 and 1280 x 960 did). The console has the same 32 MB, so the largest canvas is 896 x 672 and
864 x 648, the size checked on a Wii U, is already at the edge. `bForce720P` is already 1 by default.
