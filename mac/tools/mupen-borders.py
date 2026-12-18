"""mupen-borders.py <rom> <last-frame> [step] [--press N] [--patch ADDR=INSN,...]

Measures the black border of an N64 game without a Wii U, a base or a title key: boots the ROM in mupen64plus (dynarec, no speed
limit, a controller plugged in), reads the 640 x 480 picture every <step> frames after frame 60 and counts the black rows and
columns at each edge. Prints the smallest border seen per edge, in the 640 x 480 units of n64-picture-clips.txt. Frames that are
entirely black are skipped. About 20 seconds for 4000 frames.

It agrees with the Cemu measurements to 1 pixel (Bomberman 64, Donkey Kong 64, Kirby 64).

--press N   hold Start for 6 frames every N frames, and A halfway between, through mupen-input-script.c (built here with clang on
            the first use). Without it nothing is pressed, and a game that waits at a prompt (Castlevania: Controller Pak note)
            shows only that screen. 120 gets through menus and into the first scenes of most games.
--patch     ADDR=INSN pairs (hex, comma separated) written into RDRAM every frame, in the pure interpreter, for the letterbox
            cheats of n64-picture-clips.txt. A game that draws its own letterbox shows it otherwise (Majora's Mask).

Needs `brew install mupen64plus` and clang. Run with `python3 -I` from a folder you can write to (it keeps a mupen config in ./m64cfg).
"""
import ctypes as C
import os
import sys
import threading
import time

import subprocess

args = sys.argv[1:]
press, patches = 0, []
for flag in ('--press', '--patch'):
    if flag in args:
        i = args.index(flag)
        value = args[i + 1]
        del args[i:i + 2]
        if flag == '--press':
            press = int(value)
        else:
            patches = [(int(a, 16), int(v, 16)) for a, v in (pair.split('=') for pair in value.split(','))]
rom, last = args[0], int(args[1])
step = int(args[2]) if len(args) > 2 else 15
HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPT_PLUGIN = os.path.abspath('mupen64plus-input-script.dylib')
if press and not os.path.exists(SCRIPT_PLUGIN):
    subprocess.run(['clang', '-arch', 'arm64', '-dynamiclib', '-O2', '-o', SCRIPT_PLUGIN, os.path.join(HERE, 'mupen-input-script.c')], check=True)
LIB = '/opt/homebrew/lib/'
core = C.CDLL(LIB + 'libmupen64plus.dylib')
Debug = C.CFUNCTYPE(None, C.c_void_p, C.c_int, C.c_char_p)
quiet = Debug(lambda ctx, level, msg: None)
assert core.CoreStartup(0x20001, os.path.abspath('m64cfg').encode(), b'/opt/homebrew/share/mupen64plus', None, quiet, None, None) == 0
data = open(rom, 'rb').read()
buf = C.create_string_buffer(data, len(data))
assert core.CoreDoCommand(1, len(data), buf) == 0                       # M64CMD_ROM_OPEN
plugins = []
for name, kind in (('video-rice', 2), ('rsp-hle', 1), ('input-script' if press else 'input-sdl', 4)):
    plugin = C.CDLL(SCRIPT_PLUGIN if name == 'input-script' else LIB + f'mupen64plus/mupen64plus-{name}.dylib')
    assert plugin.PluginStartup(C.c_void_p(core._handle), None, quiet) == 0
    assert core.CoreAttachPlugin(kind, C.c_void_p(plugin._handle)) == 0
    plugins.append(plugin)
video, controls = plugins[0], plugins[2]
if patches:
    section = C.c_void_p()
    core.ConfigOpenSection(b'Core', C.byref(section))
    core.ConfigSetParameter(section, b'R4300Emulator', 1, C.byref(C.c_int(0)))   # pure interpreter, so that memory writes take effect
core.DebugMemGetPointer.restype = C.POINTER(C.c_uint32)
state = {'done': False, 'min': [9999] * 4, 'seen': 0, 'blank': 0}


def edges(raw, width, height):
    """Black rows and columns at the top, bottom, left and right, or None for an all-black picture."""
    px = memoryview(raw)

    def row_dark(y):
        return max(px[y * width * 3:(y + 1) * width * 3]) < 12

    def col_dark(x):
        return all(max(px[(y * width + x) * 3:(y * width + x) * 3 + 3]) < 12 for y in range(0, height, 4))

    top = 0
    while top < height and row_dark(height - 1 - top):          # the buffer starts at the bottom left
        top += 1
    if top == height:
        return None
    bottom = 0
    while row_dark(bottom):
        bottom += 1
    left = 0
    while col_dark(left):
        left += 1
    right = 0
    while col_dark(width - 1 - right):
        right += 1
    return top, bottom, left, right


def on_frame(n):
    if patches:
        ram = core.DebugMemGetPointer(1)
        for address, instruction in patches:
            ram[(address & 0x7FFFFF) >> 2] = instruction
    if press and n > 200:
        k = n % press
        controls.SetButtons(0x10 if k < 6 else 0x80 if press // 2 <= k < press // 2 + 6 else 0)   # Start, then A
    if n < 60 or n % step or state['done']:
        return
    w, h = C.c_int(), C.c_int()
    video.ReadScreen2(None, C.byref(w), C.byref(h), 0)
    pic = C.create_string_buffer(w.value * h.value * 3)
    video.ReadScreen2(pic, C.byref(w), C.byref(h), 0)
    found = edges(pic.raw, w.value, h.value)
    if found is None:
        state['blank'] += 1
    else:
        state['seen'] += 1
        state['min'] = [min(a, b) for a, b in zip(state['min'], found)]
    if n >= last:
        state['done'] = True


Frame = C.CFUNCTYPE(None, C.c_uint)
callback = Frame(on_frame)
core.CoreDoCommand(15, 0, callback)                                      # M64CMD_SET_FRAME_CALLBACK
core.CoreDoCommand(17, 5, C.byref(C.c_int(0)))                           # M64CMD_CORE_STATE_SET, speed limiter off


def watchdog():
    start = time.time()
    while not state['done'] and time.time() - start < 400:
        time.sleep(0.2)
    core.CoreDoCommand(6, 0, None)                                       # M64CMD_STOP


threading.Thread(target=watchdog, daemon=True).start()
core.CoreDoCommand(5, 0, None)                                           # M64CMD_EXECUTE; SDL video needs the main thread
top, bottom, left, right = state['min']
print(f"{os.path.basename(rom)}\tframes={state['seen']} blank={state['blank']}\t"
      f"min border top={top} bottom={bottom} left={left} right={right}", flush=True)
os._exit(0)
