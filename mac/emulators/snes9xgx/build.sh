#!/usr/bin/env bash
# build.sh <new work dir> [output .rpx]: builds Snes9x GX 5.1.0 for Wii U with patches/ applied, in the container and with the
# libraries of the project's own CI (.github/workflows/build.yml), pinned to the commits the committed binary was built from.
# Needs Docker. Without an output path the committed snes9xgx-wiiu.rpx is replaced.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$1" out="${2:-$here/snes9xgx-wiiu.rpx}"
# Snes9x GX 5.1.0 and the build image, by hash: a moved tag cannot change what goes into the app.
commit=2a2191767da1d20a0f14acf243acbf7540071be5
image=ghcr.io/extremscorner/libogc2@sha256:bd932fefde13640c5f79e957f2c48106d45978e4e2b02148d9b4b3f322390abb
git init --quiet "$work"
git -C "$work" fetch --quiet --depth 1 https://github.com/dborth/snes9xgx.git "$commit"
git -C "$work" checkout --quiet FETCH_HEAD
for p in "$here"/patches/*.patch; do git -C "$work" apply "$p"; done
# The crop measured while the game plays, used by video-auto-crop.patch (tested alone by ../autocrop_test.cpp).
cp "$here/../autocrop.h" "$work/source/"
docker run --rm -v "$(cd "$work" && pwd):/src" "$image" bash -c '
  set -e
  { apt-get update && apt-get install -y gettext git; } >/dev/null
  fetch() { git init --quiet "$2" && git -C "$2" fetch --quiet --depth 1 "https://github.com/dborth/$1.git" "$3" && git -C "$2" checkout --quiet FETCH_HEAD; }
  fetch libmocha /tmp/libmocha 1a7d6034fcfd40468fcda5908ae32d019c7e7224
  fetch libdvm /tmp/libdvm 0b1430ab32fe18617db93c9b9d3045282c67c531
  git -C /tmp/libdvm submodule --quiet update --init --recursive --depth 1
  fetch libsmb2 /tmp/libsmb2 30b3f7b852f530082ad5675c65e7e0401d6db2d9
  make -C /tmp/libmocha install >/dev/null
  make -C /tmp/libdvm install >/dev/null
  (cd /tmp/libsmb2 && make -f Makefile.platform wiiu_install >/dev/null)
  cd /src && make -f Makefile.wiiu -j8'
cp "$work/executables/snes9xgx-wiiu.rpx" "$out"
