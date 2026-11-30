#!/bin/bash
# Packages the app and publishes a GitHub release with every file the installer needs.
# Usage: mac/scripts/release-macos.sh <version> <notes-file>
#
# A release made by hand once carried only the versioned zip, and install.sh (which downloads
# releases/latest/download/UWUVCI-macOS-arm64.zip) got a 404. This script uploads the versioned and the
# stable names together, targets main, marks the release as the latest and checks that the installer's URL answers.
set -euo pipefail

version="${1:?version, for example 1.5.12}"
notes="${2:?notes file}"
here="$(cd "$(dirname "$0")" && pwd)"
repo="${UWUVCI_REPO:-orenatobr/UWUVCI-AIO-WPF}"

[ -f "$notes" ] || { echo "notes file not found: $notes" >&2; exit 2; }
"$here/package-macos.sh" "$version"
dist="$here/../dist"
(cd "$dist" && shasum -a 256 "UWUVCI-macOS-arm64-$version.zip" > "UWUVCI-macOS-arm64-$version.zip.sha256")

gh release create "v$version" --repo "$repo" --target main --latest --title "UWUVCI for macOS $version" --notes-file "$notes" \
  "$dist/UWUVCI-macOS-arm64-$version.zip" "$dist/UWUVCI-macOS-arm64-$version.zip.sha256" \
  "$dist/UWUVCI-macOS-arm64.zip" "$dist/UWUVCI-macOS-arm64.zip.sha256"

url="https://github.com/$repo/releases/latest/download/UWUVCI-macOS-arm64.zip"
code=$(curl -sIL -o /dev/null -w '%{http_code}' "$url")
[ "$code" = 200 ] || { echo "the installer URL answers $code: $url" >&2; exit 1; }
echo "Published v$version, installer URL answers 200."
