#!/bin/sh
# Makes a throwaway copy of the project for automatic tests, so the real one is never touched.
# Usage: sh make_test_copy.sh <folder for the copy>   (outside the repo, never inside Assets)
set -e
repo="$(cd "$(dirname "$0")/../.." && pwd)"
mkdir -p "$1/shots"
for d in Assets Packages ProjectSettings; do rm -rf "$1/$d"; cp -r "$repo/$d" "$1/$d"; done
# Library is optional; copying it skips a long first import.
[ -d "$repo/Library" ] && [ ! -d "$1/Library" ] && cp -r "$repo/Library" "$1/Library" 2>/dev/null || true
cp "$(dirname "$0")/TestRun.cs.txt" "$1/Assets/Editor/TestRun.cs"
echo "Ready: $1"
