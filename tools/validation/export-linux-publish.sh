#!/usr/bin/env bash
# Copy one Linux acceptance publish out of the guest into the rehearsal's delivery folder (design 1.5, linux-export).
#
#   export-linux-publish.sh <label> <application label> <Windows target folder>
#
# Source: $HOME/.cache/multitool-modernization-20260909/<label>/publish/<application label>, the folder
# linux-acceptance.sh published and ran. Writes <target>/ (the files), <target>.executables.txt (the files the guest
# marks executable, relative paths) and <target>.sha256.txt (sha256sum of every file as the guest sees it).
# Builds nothing, runs nothing it copies, deletes nothing; refuses a non-empty target or an existing list.
# rehearsal_delivery.py verify-export then checks the copy on Windows against these lists.
set -euo pipefail

label=${1:?validation label required}
app=${2:?application label required: awt, otv, nmt or bmt}
target_windows=${3:?Windows target folder required}
case "$label" in *[!A-Za-z0-9_-]*|'') echo 'Invalid validation label' >&2; exit 2;; esac
case "$app" in awt|otv|nmt|bmt) ;; *) echo 'Invalid application label' >&2; exit 2;; esac

# The same cache root linux-acceptance.sh uses, so the export reads the folder the acceptance published.
cache_root=${MULTITOOL_ACCEPTANCE_CACHE_ROOT:-$HOME/.cache/multitool-modernization-20260909}
source_folder="$cache_root/$label/publish/$app"
test -d "$source_folder" || { echo "No guest publish at $source_folder" >&2; exit 1; }
target=$(wslpath -u "$target_windows")

if [ -e "$target" ] && [ -n "$(ls -A "$target")" ]; then
    echo "Refusing a non-empty target: $target" >&2; exit 1
fi
for list in "$target.executables.txt" "$target.sha256.txt" "$target.executables.txt.part" "$target.sha256.txt.part"; do
    if [ -e "$list" ]; then echo "Refusing to replace $list" >&2; exit 1; fi
done
mkdir -p "$target"

cd "$source_folder"
if find . ! -type f ! -type d | grep -q .; then
    echo 'The guest publish holds links or special files; nothing was copied.' >&2; exit 1
fi
LC_ALL=C find . -type f -perm -u+x -printf '%P\n' | LC_ALL=C sort > "$target.executables.txt.part"
LC_ALL=C find . -type f -printf '%P\0' | LC_ALL=C sort -z | xargs -0 -r sha256sum -- > "$target.sha256.txt.part"
# DrvFs can refuse mode changes even with cp --no-preserve=all. The two guest
# inventories carry metadata across the mount. Write only the file contents here.
python3 - "$target" <<'PY'
import os
import shutil
import sys
from pathlib import Path

target = Path(sys.argv[1])
for folder, _, files in os.walk("."):
    destination = target / folder
    destination.mkdir(parents=True, exist_ok=True)
    for name in files:
        shutil.copyfile(Path(folder) / name, destination / name)
PY
mv "$target.executables.txt.part" "$target.executables.txt"
mv "$target.sha256.txt.part" "$target.sha256.txt"

files=$(wc -l < "$target.sha256.txt")
executables=$(wc -l < "$target.executables.txt")
echo "EXPORT: copied $files files ($executables executable) from $source_folder to $target_windows"
