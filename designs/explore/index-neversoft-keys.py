# SPDX-License-Identifier: 0BSD
"""Build the review membership index from the resources selected by NeversoftMultitool.csproj."""

import argparse
from pathlib import Path
import re
from struct import pack
from xml.etree import ElementTree


def known_keys(project: Path) -> set[int]:
    resources = ElementTree.parse(project).iter("EmbeddedResource")
    paths = [project.parent / item.attrib["Include"].replace("\\", "/")
             for item in resources if item.get("LogicalName", "").startswith("QbKeyNames")]
    if not paths:
        raise ValueError("The project has no embedded QbKeyNames resources.")
    keys = set()
    for path in paths:
        for line in path.read_text(encoding="utf-8-sig").splitlines():
            name, _, value = line.partition("=")
            # Mirror Core/QbKey/QbKey.cs. Only membership travels with the sample.
            digits = value[2:].strip()
            if name and re.fullmatch("[a-fA-F0-9]+", digits):
                key = int(digits, 16)
                if key <= 0xffffffff:
                    keys.add(key)
    return keys


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("public", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    keys = known_keys(args.project)
    payload = pack(f"<{len(keys)}I", *sorted(keys))
    output = args.public / "demo/models/neversoft-files/known-keys.bin"
    if args.check:
        if output.read_bytes() != payload:
            raise ValueError("The review index differs from this Neversoft build.")
    else:
        output.write_bytes(payload)
    print(f"{len(keys):,} known keys, {len(payload):,} bytes")
