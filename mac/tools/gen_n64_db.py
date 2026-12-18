"""Generate n64-games.tsv from mupen64plus.ini (GPL game database, data only).

Usage: python3 -I gen_n64_db.py mupen64plus.ini out.tsv
Columns: crc1, crc2, name, savetype, players, rumble, mempak
An entry with RefMD5 gets the fields it does not define from the entry it references. Such entries are hacks, bad dumps and
translations, but also real revisions with their own CRC (Banjo-Kazooie (U) V1.1), so they are kept when they are verified
dumps ([!]). The others are skipped; one row per CRC, preferring the verified name.
"""
import re
import sys


def _rank(entry: dict) -> tuple:
    """Prefer verified dumps ([!]), then entries that carry real metadata."""
    return ("[!]" in entry["GoodName"], "SaveType" in entry, "Players" in entry)


def main(src: str, dst: str) -> None:
    rows = {}
    cur = None
    for line in open(src, encoding="utf-8", errors="replace"):
        line = line.strip()
        if line.startswith("["):
            cur = {"md5": line.strip("[]")}
            continue
        if cur is None or "=" not in line:
            continue
        key, _, val = line.partition("=")
        cur[key.strip()] = val.strip()
        # Entries are finalized lazily below.
        if "GoodName" in cur and "CRC" in cur:
            rows[id(cur)] = cur
    by_md5 = {e["md5"]: e for e in rows.values()}

    def get(entry: dict, key: str, default: str) -> str:
        """The value of a key, taken from the referenced entry when this one does not set it."""
        seen_md5 = set()
        while entry is not None and entry["md5"] not in seen_md5:
            if key in entry:
                return entry[key]
            seen_md5.add(entry["md5"])
            entry = by_md5.get(entry.get("RefMD5", ""))
        return default

    seen = {}
    for entry in rows.values():
        if "RefMD5" in entry and "[!]" not in entry["GoodName"]:
            continue
        m = re.fullmatch(r"([0-9A-Fa-f]{1,8})\s+([0-9A-Fa-f]{1,8})", entry["CRC"])
        if not m:
            continue
        key = (m.group(1).upper().zfill(8), m.group(2).upper().zfill(8))
        prev = seen.get(key)
        if prev is None or _rank(entry) > _rank(prev):
            seen[key] = entry
    with open(dst, "w", encoding="utf-8", newline="\n") as out:
        for (c1, c2), e in sorted(seen.items()):
            name = e["GoodName"].replace("\t", " ")
            out.write("\t".join([
                c1, c2, name, get(e, "SaveType", "None"), get(e, "Players", "0"),
                get(e, "Rumble", "No"), get(e, "Mempak", "No"),
            ]) + "\n")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
