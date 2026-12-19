"""Copies packed titles to the install folder of a Wii U over FTP, and shows how that is going.

  python3 -I wiiu-ftp-install.py send <host> <folder-with-WUP-folders> [--dest /fs/vol/external01/install] [--status FILE]
  python3 -I wiiu-ftp-install.py monitor [--status FILE] [--notify]

send     Uploads every folder in <folder>. It survives what a Wii U on Wi-Fi does:
         * a dropped or stalled connection is reconnected after a pause that grows from 5 to 60 seconds, without limit;
         * a file that is already there with the right size is skipped, and a half sent one continues where it stopped
           (the last 64 KB are sent again, in case the end of the cut write was not kept);
         * every file is checked by its size after it is sent;
         * a title goes to a hidden folder (.<name>.part) and is renamed to its own name only when all of it is there, so
           the installer never sees a half sent title. Run it again after any stop and it picks up the rest;
         * a title that is already there under the same name is compared by its title.tmd: the same one is skipped, a different
           one (a package made again) is replaced, and a half sent copy of another package is thrown away, never mixed.
monitor  Reads the status file that `send` keeps and shows one line: titles, bytes, speed, time left, retries, the last error.
         It warns when nothing has moved for 90 seconds. --notify also raises a macOS notification when it ends or stalls.

Anonymous FTP, as the Wii U FTP servers (ftpiiu, Aroma) offer it. Nothing here asks for or prints a key.
"""
import argparse
import ftplib
import hashlib
import io
import json
import os
import subprocess
import sys
import time

BLOCK = 64 * 1024
OVERLAP = 64 * 1024
STALL_SECONDS = 90
DEFAULT_STATUS = os.path.expanduser('~/Library/Logs/UWUVCI/ftp-status.json')


class Status:
    """What `monitor` reads: written whole to a temporary file and renamed, so it is never half written."""

    def __init__(self, path, total_titles, total_bytes):
        self.path = path
        self.data = {'state': 'starting', 'titles_total': total_titles, 'titles_done': 0, 'title': '', 'file': '',
                     'bytes_total': total_bytes, 'bytes_done': 0, 'rate_kbps': 0.0, 'retries': 0, 'last_error': '',
                     'wait_seconds': 0, 'started': time.time(), 'updated': time.time()}
        self._last_write = 0.0
        self._mark = (time.time(), 0)
        os.makedirs(os.path.dirname(path), exist_ok=True)

    def set(self, force=False, **fields):
        self.data.update(fields)
        now = time.time()
        if now - self._mark[0] >= 3:
            sent = self.data['bytes_done'] - self._mark[1]
            instant = sent / (now - self._mark[0]) / 1000
            self.data['rate_kbps'] = round(instant if self.data['rate_kbps'] == 0 else 0.7 * self.data['rate_kbps'] + 0.3 * instant, 1)
            self._mark = (now, self.data['bytes_done'])
        if force or now - self._last_write >= 1:
            self.data['updated'] = now
            tmp = self.path + '.tmp'
            with open(tmp, 'w') as fh:
                json.dump(self.data, fh)
            os.replace(tmp, self.path)
            self._last_write = now


def plan(folder):
    """{title: [(file name, size)]} for every folder inside <folder>, in name order."""
    titles = {}
    for name in sorted(os.listdir(folder)):
        path = os.path.join(folder, name)
        if os.path.isdir(path):
            titles[name] = [(f, os.path.getsize(os.path.join(path, f))) for f in sorted(os.listdir(path))
                            if os.path.isfile(os.path.join(path, f))]
    return titles


def connect(host):
    ftp = ftplib.FTP(timeout=45)
    ftp.connect(host, 21)
    ftp.login('anonymous', '')
    ftp.voidcmd('TYPE I')
    return ftp


def remote_size(ftp, path):
    try:
        return ftp.size(path)
    except ftplib.error_perm:
        return None


def exists(ftp, path):
    try:
        ftp.cwd(path)
        ftp.cwd('/')
        return True
    except ftplib.error_perm:
        return False


def read_remote(ftp, path):
    """The bytes of a small remote file, or None when it is not there."""
    out = io.BytesIO()
    try:
        ftp.retrbinary(f'RETR {path}', out.write)
    except ftplib.error_perm:
        return None
    return out.getvalue()


def remove_tree(ftp, path):
    """Deletes a remote folder with its files (titles have no subfolders)."""
    for name in ftp.nlst(path):
        ftp.delete(name)
    ftp.rmd(path)


def read_local(path):
    with open(path, 'rb') as fh:
        return fh.read()


def send_file(ftp, local, remote, size, status, title):
    """Sends one file, continuing a partial one."""
    have = remote_size(ftp, remote)
    if have == size:
        return
    if have is not None and have > size:
        ftp.delete(remote)
        have = None
    offset = max(0, (have or 0) - OVERLAP)
    status.set(state='uploading', title=title, file=os.path.basename(local))
    with open(local, 'rb') as fh:
        fh.seek(offset)

        def count(block):
            status.set(bytes_done=status.data['bytes_done'] + len(block))
        ftp.storbinary(f'STOR {remote}', fh, blocksize=BLOCK, callback=count, rest=offset or None)
    if remote_size(ftp, remote) != size:
        raise IOError(f'size of {os.path.basename(local)} differs after sending')


def run_once(host, folder, dest, titles, status):
    ftp = connect(host)
    try:
        for name, files in titles.items():
            final, part = f'{dest}/{name}', f'{dest}/.{name}.part'
            local_dir = os.path.join(folder, name)
            # What identifies a package: its title.tmd, which lists the hash of every content file.
            tmd = read_local(os.path.join(local_dir, 'title.tmd'))
            ident = hashlib.sha1(tmd).hexdigest().encode()
            if exists(ftp, final):
                same = read_remote(ftp, f'{final}/title.tmd') == tmd
                if same and all(remote_size(ftp, f'{final}/{f}') == s for f, s in files) and len(ftp.nlst(final)) == len(files):
                    status.set(titles_done=status.data['titles_done'] + 1, bytes_done=status.data['bytes_done'] + sum(s for _, s in files))
                    continue
                if same and not exists(ftp, part):
                    ftp.rename(final, part)          # an earlier run that sent it straight to its name: finish it as a part
                else:
                    status.set(state='replacing', title=name, force=True)
                    remove_tree(ftp, final)          # another package under the same name
            if exists(ftp, part) and read_remote(ftp, f'{part}/.id') != ident:
                remove_tree(ftp, part)               # a part of another package: never continue it with these files
            if not exists(ftp, part):
                ftp.mkd(part)
                ftp.storbinary(f'STOR {part}/.id', io.BytesIO(ident))
            for f, s in files:
                before = status.data['bytes_done']
                send_file(ftp, os.path.join(local_dir, f), f'{part}/{f}', s, status, name)
                # a file already there counts as sent
                status.set(bytes_done=max(status.data['bytes_done'], before + s))
            status.set(state='finishing', title=name, force=True)
            ftp.delete(f'{part}/.id')
            ftp.rename(part, final)
            status.set(titles_done=status.data['titles_done'] + 1, force=True)
    finally:
        try:
            ftp.quit()
        except Exception:
            pass


def send(args):
    titles = plan(args.folder)
    total = sum(s for files in titles.values() for _, s in files)
    status = Status(args.status, len(titles), total)
    delay, attempt = 5, 0
    while True:
        try:
            # progress counters restart on each pass: what is already on the Wii U is counted again as it is skipped
            status.data.update(bytes_done=0, titles_done=0)
            status.set(state='connecting', force=True)
            run_once(args.host, args.folder, args.dest.rstrip('/'), titles, status)
            status.set(state='done', title='', file='', force=True)
            print('done')
            return 0
        except KeyboardInterrupt:
            status.set(state='stopped', force=True)
            return 130
        except (OSError, EOFError, ftplib.Error) as error:
            attempt += 1
            status.data['retries'] += 1
            wait = min(60, delay * 2 ** min(attempt - 1, 4))
            status.set(state='waiting', last_error=f'{type(error).__name__}: {error}'[:200], wait_seconds=wait, force=True)
            time.sleep(wait)


def human(seconds):
    seconds = int(seconds)
    return f'{seconds // 3600}h{seconds % 3600 // 60:02d}m' if seconds >= 3600 else f'{seconds // 60}m{seconds % 60:02d}s'


def notify(text):
    subprocess.run(['osascript', '-e', f'display notification "{text}" with title "Wii U FTP"'], check=False)


def monitor(args):
    warned = False
    while True:
        try:
            with open(args.status) as fh:
                d = json.load(fh)
        except (OSError, ValueError):
            print('\rwaiting for the status file...', end='', flush=True)
            time.sleep(2)
            continue
        age = time.time() - d['updated']
        done, total = d['bytes_done'], max(d['bytes_total'], 1)
        rate = d['rate_kbps']
        eta = human((total - done) / (rate * 1000)) if rate > 0 and d['state'] == 'uploading' else '--'
        bar = '#' * int(30 * done / total) + '.' * (30 - int(30 * done / total))
        stalled = age > STALL_SECONDS and d['state'] not in ('done', 'stopped')
        line = (f"[{bar}] {done / 1e6:.0f}/{total / 1e6:.0f} MB  titles {d['titles_done']}/{d['titles_total']}  "
                f"{rate:.0f} KB/s  left {eta}  retries {d['retries']}  {d['state']}")
        if d['state'] == 'waiting':
            line += f" (again in {d['wait_seconds']}s: {d['last_error']})"
        elif d['title'] and d['state'] in ('uploading', 'finishing'):
            line += f"  {d['title']}"
        if stalled:
            line += f'  STALLED {human(age)}'
        print('\r\033[K' + line, end='', flush=True)
        if d['state'] == 'done':
            print()
            if args.notify:
                notify('All titles were sent.')
            return 0
        if stalled and args.notify and not warned:
            notify('Nothing has moved for 90 seconds.')
            warned = True
        if not stalled:
            warned = False
        time.sleep(2)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest='command', required=True)
    s = sub.add_parser('send')
    s.add_argument('host')
    s.add_argument('folder')
    s.add_argument('--dest', default='/fs/vol/external01/install')
    s.add_argument('--status', default=DEFAULT_STATUS)
    m = sub.add_parser('monitor')
    m.add_argument('--status', default=DEFAULT_STATUS)
    m.add_argument('--notify', action='store_true')
    args = parser.parse_args()
    return send(args) if args.command == 'send' else monitor(args)


if __name__ == '__main__':
    sys.exit(main())
