# SPDX-License-Identifier: 0BSD
"""Read the actual importer definitions without importing bpy or executing its facade."""

import ast
from functools import lru_cache
from pathlib import Path


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"


def source_paths(entry=IMPORTER):
    """Discover only the selected entry point and its ordinary importer implementation modules."""
    entry = Path(entry).resolve()
    paths = [entry]
    if entry == IMPORTER.resolve():
        modules = entry.parent / "blender_import"
        if modules.is_dir():
            paths.extend(sorted(modules.glob("*.py")))
    return paths


def _order_constants(body):
    """Preserve real assignments while placing shared constant dependencies before their consumers."""
    assignments = [node for node in body if isinstance(node, ast.Assign)]
    all_names = {target.id for node in assignments for target in node.targets if isinstance(target, ast.Name)}
    pending, ordered, ready = list(assignments), [], set()
    while pending:
        for index, node in enumerate(pending):
            names = {target.id for target in node.targets if isinstance(target, ast.Name)}
            dependencies = {child.id for child in ast.walk(node.value)
                            if isinstance(child, ast.Name) and isinstance(child.ctx, ast.Load)} & all_names
            if dependencies - names <= ready:
                ordered.append(pending.pop(index))
                ready.update(names)
                break
        else:
            raise AssertionError("Importer constants contain a cyclic or unresolved shared definition.")
    replacements = iter(ordered)
    return [next(replacements) if isinstance(node, ast.Assign) else node for node in body]


@lru_cache(maxsize=4)
def _parse_files(identities):
    body = []
    for name, _modified, _length in identities:
        path = Path(name)
        parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
        body.extend(parsed.body)
    if len(identities) > 1:
        body = _order_constants(body)
    return ast.Module(body=body, type_ignores=[])


def parse_source(entry=IMPORTER):
    """Retain original bodies; cache only unchanged source bytes for repeated narrow fixture loads."""
    identities = []
    for path in source_paths(entry):
        status = path.stat()
        identities.append((str(path), status.st_mtime_ns, status.st_size))
    return _parse_files(tuple(identities))
