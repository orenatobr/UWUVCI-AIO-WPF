#!/bin/bash
# Publishes one GitHub release with the macOS app and the Windows app under the same version.
# Usage: mac/scripts/release-macos.sh <version> <notes-file>
#
# The version is the Windows app's (AssemblyInfo.cs), which follows the original project's numbering.
# The Windows build comes from the Windows workflow run of this commit, because the WPF app does not build on a Mac.
# A release made by hand once missed a file that install.sh downloads. This script uploads them all, targets main,
# marks the release as the latest and then runs the installer against it, into a temporary folder.
set -euo pipefail

version="${1:?version, the one in AssemblyInfo.cs}"
notes="${2:?notes file}"
here="$(cd "$(dirname "$0")" && pwd)"
root="$here/../.."
repo="${UWUVCI_REPO:-orenatobr/UWUVCI-AIO-WPF}"
head=$(git -C "$root" rev-parse HEAD)

[ -f "$notes" ] || { echo "notes file not found: $notes" >&2; exit 2; }
grep -qF "AssemblyFileVersion(\"$version\")" "$root/UWUVCI AIO WPF/Properties/AssemblyInfo.cs" ||
  { echo "the Windows app is not at $version: bump AssemblyInfo.cs first" >&2; exit 2; }
[ "$head" = "$(gh api "repos/$repo/commits/main" --jq .sha)" ] || { echo "HEAD is not main on $repo" >&2; exit 2; }
# Only a build made by main itself: a pull request run of the same commit does not count.
run=$(gh run list --repo "$repo" --workflow Windows --commit "$head" --branch main --status success --limit 20 --json databaseId,event \
  --jq '[.[] | select(.event == "push" or .event == "workflow_dispatch")][0].databaseId // empty')
[ -n "$run" ] || { echo "no Windows build of this commit: run 'gh workflow run Windows' and wait for it" >&2; exit 2; }

"$here/package-macos.sh" "$version"
dist="$here/../dist"
mac="UWUVCI-macOS-arm64-$version.zip"
win="UWUVCI-Windows-$version.zip"
gh run download "$run" --repo "$repo" -n UWUVCI-Windows -D "$dist/windows"
(cd "$dist/windows" && zip -q -r "../$win" . -x '*.xml')
(cd "$dist" && shasum -a 256 "$mac" > "$mac.sha256" && shasum -a 256 "$win" > "$win.sha256")

gh release create "v$version" --repo "$repo" --target main --latest --title "UWUVCI $version" --notes-file "$notes" \
  "$dist/$mac" "$dist/$mac.sha256" "$dist/$win" "$dist/$win.sha256"

check=$(mktemp -d)
trap 'rm -rf "$check"' EXIT
UWUVCI_DEST="$check" bash "$here/../install.sh"
installed=$(defaults read "$check/UWUVCI.app/Contents/Info" CFBundleShortVersionString)
[ "$installed" = "$version" ] || { echo "the installer got $installed, not $version" >&2; exit 1; }
echo "Published v$version, the installer works."
