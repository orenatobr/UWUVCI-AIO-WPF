#!/usr/bin/env bash
# build.sh <new work dir> [output .rpx]: builds Genesis Plus GX ULTIMATE for Wii U wiiu-v1.4.0 with patches/ applied.
# Needs Docker. Without an output path the committed genplusgx-wiiu.rpx is replaced.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$1" out="${2:-$here/genplusgx-wiiu.rpx}"
# The emulator and the build image, by hash: a moved tag cannot change what goes into the app.
commit=a2e2da2632cc77fc880a3d3eb90c8a07802e4644
image=devkitpro/devkitppc@sha256:04bab308c032848c1ca5a09c02b4aaa4d505efd7996aab05b9a4eb15231b2868
git init --quiet "$work"
git -C "$work" config core.autocrlf false
git -C "$work" fetch --quiet --depth 1 https://github.com/cassiojsl/Genesis-Plus-GX-ULTIMATE-for-Wii-U.git "$commit"
git -C "$work" checkout --quiet FETCH_HEAD
for p in "$here"/patches/*.patch; do git -C "$work" apply "$p"; done
# The crop measured while the game plays, used by video-auto-crop.patch (gx/utils already has an autocrop.h of its own).
cp "$here/../autocrop.h" "$work/wiiu/blackcrop.h"
docker run --rm -v "$(cd "$work" && pwd):/src" -w /src "$image" make -f Makefile.wiiu -j8
cp "$work/genplus_wiiu.rpx" "$out"
