"""mupen-shot.py <rom> <frame> <out.ppm> [--poke ADDR=VAL]... [--patch ADDR=INSN]...
Needs `brew install mupen64plus`. Used to check the letterbox patches of n64-picture-clips.txt: run a ROM with and without
`--patch` and compare the black rows. Run it with `python3 -I`, from a folder you can write to (it keeps a mupen config there).
Boots the ROM in the pure interpreter (so memory writes take effect), applies pokes and patches
every frame, and saves the frame buffer at <frame> as a PPM. Prints the count of black rows at the top and bottom."""
import ctypes as C, sys, threading, time, os
a=sys.argv[1:]; rom,frame,out=a[0],int(a[1]),a[2]
writes=[]
i=3
while i<len(a):
    k,v=a[i+1].split('='); writes.append((int(k,16),int(v,16))); i+=2
L='/opt/homebrew/lib/'
core=C.CDLL(L+'libmupen64plus.dylib')
DBG=C.CFUNCTYPE(None,C.c_void_p,C.c_int,C.c_char_p)
dbg=DBG(lambda c,l,m: None)
cfg=os.path.join(os.path.dirname(os.path.abspath(out)),'m64cfg').encode()
assert core.CoreStartup(0x20001,cfg,b'/opt/homebrew/share/mupen64plus',None,dbg,None,None)==0
h=C.c_void_p(); core.ConfigOpenSection(b'Core',C.byref(h))
v=C.c_int(0); core.ConfigSetParameter(h,b'R4300Emulator',1,C.byref(v))   # pure interpreter
data=open(rom,'rb').read(); buf=C.create_string_buffer(data,len(data))
assert core.CoreDoCommand(1,len(data),buf)==0
for name,typ in (('video-rice',2),('rsp-hle',1)):
    p=C.CDLL(L+f'mupen64plus/mupen64plus-{name}.dylib')
    assert p.PluginStartup(C.c_void_p(core._handle),None,dbg)==0
    assert core.CoreAttachPlugin(typ,C.c_void_p(p._handle))==0
    globals()[name.replace('-','_')]=p
core.DebugMemGetPointer.restype=C.POINTER(C.c_uint32)
FCB=C.CFUNCTYPE(None,C.c_uint); st={'done':False}
def onframe(n):
    p=core.DebugMemGetPointer(1)
    if n==frame: print('state/target/size before poke:',[hex(p[(a&0x7FFFFF)>>2]) for a in (0x8010EAC0,0x8010EAC4,0x8010EAC8)],flush=True)
    for addr,val in writes: p[(addr&0x7FFFFF)>>2]=val
    if n==frame and not st['done']:
        w=C.c_int(); hh=C.c_int()
        video_rice.ReadScreen2(None,C.byref(w),C.byref(hh),0)
        b=C.create_string_buffer(w.value*hh.value*3)
        video_rice.ReadScreen2(b,C.byref(w),C.byref(hh),0)
        W,H=w.value,hh.value; raw=b.raw
        rows=[raw[y*W*3:(y+1)*W*3] for y in range(H)]       # origin is bottom left
        rows.reverse()
        open(out,'wb').write(b'P6 %d %d 255\n'%(W,H)+b''.join(rows))
        dark=lambda r: max(r)<12
        top=0
        while top<H and dark(rows[top]): top+=1
        bot=0
        while bot<H and dark(rows[H-1-bot]): bot+=1
        print(f'size {W}x{H} black rows top={top} bottom={bot}',flush=True)
        st['done']=True
fcb=FCB(onframe)
core.CoreDoCommand(15,0,fcb)
sp=C.c_int(0); core.CoreDoCommand(17,5,C.byref(sp))         # no speed limiter
def watch():
    t0=time.time()
    while not st['done'] and time.time()-t0<240: time.sleep(0.2)
    core.CoreDoCommand(6,0,None)
threading.Thread(target=watch,daemon=True).start()
core.CoreDoCommand(5,0,None)
print('ok' if st['done'] else 'timeout',flush=True)
os._exit(0)
