#!/usr/bin/env bash
# build.sh <new work dir> [output .rpx]: builds Our64 1.4.0 with patches/ applied, in devkitPro's container. Needs Docker.
# Without an output path the committed our64.rpx is replaced.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$1" out="${2:-$here/our64.rpx}"
# Our64 and the build image by hash: a moved tag cannot change what goes into the app. CafeGLSL is pinned by Our64's own script.
commit=a1d9cc4ca9f06127baf4697d7e60d4cd642b5bef
image=devkitpro/devkitppc@sha256:04bab308c032848c1ca5a09c02b4aaa4d505efd7996aab05b9a4eb15231b2868
git init --quiet "$work"
git -C "$work" fetch --quiet --depth 1 https://github.com/Ch0nbo/Our64.git "$commit"
git -C "$work" checkout --quiet FETCH_HEAD
git -C "$work" apply "$here"/patches/our64-dedicated.patch
git -C "$work" apply "$here"/patches/video-auto-crop.patch
# The crop measured while the game plays, used by video-auto-crop.patch.
cp "$here/../autocrop.h" "$work/player/source/"
"$work/tools/fetch-cafeglsl.sh"
docker run --rm -v "$(cd "$work" && pwd):/src" -w /src "$image" make -C player RELEASE=1 -j8
cp "$work/player/release/our64.rpx" "$out"
