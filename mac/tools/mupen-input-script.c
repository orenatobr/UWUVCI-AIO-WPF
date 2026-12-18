/* A mupen64plus input plugin with one controller whose buttons a script sets: SetButtons(bits) from ctypes.
 * Build: clang -arch arm64 -dynamiclib -O2 -o mupen64plus-input-script.dylib mupen-input-script.c
 * Bits (N64 controller word): 0x10 Start, 0x80 A, 0x40 B, 0x20 Z, 0x01 D-right, 0x02 D-left, 0x04 D-down, 0x08 D-up. */
#include <stddef.h>

typedef struct { int Present; int RawData; int Plugin; } CONTROL;
typedef struct { CONTROL *Controls; } CONTROL_INFO;
typedef union { unsigned int Value; } BUTTONS;

static volatile unsigned int buttons;

#define EXPORT __attribute__((visibility("default")))

EXPORT void SetButtons(unsigned int value) { buttons = value; }
EXPORT int PluginStartup(void *core, void *context, void *debug) { return 0; }
EXPORT int PluginShutdown(void) { return 0; }
EXPORT int PluginGetVersion(int *type, int *version, int *api, const char **name, int *caps)
{
    if (type) *type = 4;               /* M64PLUGIN_INPUT */
    if (version) *version = 0x010000;
    if (api) *api = 0x020100;
    if (name) *name = "Scripted input";
    if (caps) *caps = 0;
    return 0;
}
EXPORT void InitiateControllers(CONTROL_INFO info)
{
    for (int i = 0; i < 4; i++) { info.Controls[i].Present = i == 0; info.Controls[i].RawData = 0; info.Controls[i].Plugin = 1; /* none */ }
}
EXPORT void GetKeys(int control, BUTTONS *keys) { keys->Value = control == 0 ? buttons : 0; }
EXPORT void ControllerCommand(int control, unsigned char *command) { }
EXPORT void ReadController(int control, unsigned char *command) { }
EXPORT int RomOpen(void) { return 1; }
EXPORT void RomClosed(void) { }
EXPORT void SDL_KeyDown(int keymod, int keysym) { }
EXPORT void SDL_KeyUp(int keymod, int keysym) { }
EXPORT void RenderCallback(void) { }
