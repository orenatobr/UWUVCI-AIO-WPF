"""Checks wiiu-ftp-install.py against an in-memory FTP server: python3 -I test-wiiu-ftp-install.py"""
import ftplib, importlib.util, io, os, shutil, sys, tempfile
spec = importlib.util.spec_from_file_location('w', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'wiiu-ftp-install.py'))
w = importlib.util.module_from_spec(spec); spec.loader.exec_module(w)

class Fake:
    """In-memory FTP: files by absolute path, folders as a set."""
    def __init__(self): self.files = {}; self.dirs = {'/', '/storage_usb', '/storage_usb/install'}; self.cwd_ = '/'
    def voidcmd(self, c): pass
    def quit(self): pass
    def cwd(self, p):
        if p not in self.dirs and p != '/': raise ftplib.error_perm('550 no such dir')
    def mkd(self, p): self.dirs.add(p)
    def rmd(self, p):
        if any(f.startswith(p + '/') for f in self.files): raise ftplib.error_perm('550 not empty')
        self.dirs.discard(p)
    def rename(self, a, b):
        self.dirs.discard(a); self.dirs.add(b)
        for f in [f for f in self.files if f.startswith(a + '/')]: self.files[b + f[len(a):]] = self.files.pop(f)
    def delete(self, p):
        if p not in self.files: raise ftplib.error_perm('550')
        del self.files[p]
    def nlst(self, p):
        return [f for f in self.files if f.rsplit('/', 1)[0] == p] + [d for d in self.dirs if d != p and d.rsplit('/', 1)[0] == p]
    def size(self, p):
        if p not in self.files: raise ftplib.error_perm('550')
        return len(self.files[p])
    def retrbinary(self, cmd, cb):
        p = cmd[5:]
        if p not in self.files: raise ftplib.error_perm('550')
        cb(self.files[p])
    def storbinary(self, cmd, fh, blocksize=0, callback=None, rest=None):
        p = cmd[5:]; data = fh.read(); old = self.files.get(p, b'')
        self.files[p] = (old[:rest] + data) if rest else data
        if callback: callback(data)

def make(src, name, tmd, apps):
    d = os.path.join(src, name); os.makedirs(d, exist_ok=True)
    open(os.path.join(d, 'title.tmd'), 'wb').write(tmd)
    for n, b in apps.items(): open(os.path.join(d, n), 'wb').write(b)

def run(fake, src):
    w.connect = lambda host: fake
    st = w.Status(os.path.join(src, '..', 'st.json'), 1, 1)
    w.run_once('x', src, '/storage_usb/install', w.plan(src), st)

src = tempfile.mkdtemp() + '/src'; os.makedirs(src)
make(src, 'T1', b'TMD-A', {'0.app': b'a' * 100, '1.app': b'b' * 50})
f = Fake(); run(f, src)
assert f.files['/storage_usb/install/T1/0.app'] == b'a' * 100 and '/storage_usb/install/T1' in f.dirs
assert not any('.part' in d or '.id' in k for d in f.dirs for k in f.files), 'no part or marker left'
print('1 fresh upload ok')

before = dict(f.files); run(f, src); assert f.files == before; print('2 same package skipped ok')

make(src, 'T1', b'TMD-B', {'0.app': b'c' * 100, '1.app': b'd' * 50})     # package made again, same sizes
run(f, src)
assert f.files['/storage_usb/install/T1/0.app'] == b'c' * 100 and f.files['/storage_usb/install/T1/title.tmd'] == b'TMD-B'
print('3 changed package replaced ok')

# a half sent part of ANOTHER package must not be continued
make(src, 'T2', b'TMD-C', {'0.app': b'x' * 100})
f.dirs.add('/storage_usb/install/.T2.part'); f.files['/storage_usb/install/.T2.part/.id'] = b'someone-else'; f.files['/storage_usb/install/.T2.part/0.app'] = b'z' * 60
run(f, src)
assert f.files['/storage_usb/install/T2/0.app'] == b'x' * 100, 'old partial bytes must not survive'
print('4 foreign part discarded ok')

# a half sent part of THIS package continues from the partial file
make(src, 'T3', b'TMD-D', {'0.app': b'q' * 200000})
import hashlib
f.dirs.add('/storage_usb/install/.T3.part'); f.files['/storage_usb/install/.T3.part/.id'] = hashlib.sha1(b'TMD-D').hexdigest().encode()
f.files['/storage_usb/install/.T3.part/0.app'] = b'q' * 70000
run(f, src)
assert f.files['/storage_usb/install/T3/0.app'] == b'q' * 200000
print('5 own part resumed ok')
