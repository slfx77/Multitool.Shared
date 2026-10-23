"""Map literal managed ProjectReference declarations without evaluating or executing MSBuild."""
from __future__ import annotations

import argparse
from collections import deque
import hashlib
import json
import os
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET


PROJECT_SUFFIXES = {".csproj", ".fsproj", ".vbproj"}
EXCLUDED = {".git", ".worktrees", "bin", "obj", "TestOutput", "Sample"}


def catalog(root: Path) -> list[Path]:
    """Read the existing index and nonignored file names without walking build or corpus trees."""
    raw = subprocess.check_output(["git", "--no-optional-locks", "-C", str(root), "ls-files",
                                   "--cached", "--others", "--exclude-standard", "-z"])
    return sorted({root / name.decode("utf-8") for name in raw.split(b"\0") if name})


def owner(path: Path, roots: dict[str, Path]) -> tuple[str, Path] | None:
    """Admit only resolved paths inside the named roots and outside excluded generated directories."""
    for name, root in sorted(roots.items(), key=lambda item: -len(item[1].parts)):
        if path.is_relative_to(root):
            relative = path.relative_to(root)
            if any(part in EXCLUDED for part in relative.parts):
                return None
            return name, relative
    return None


def declarations(element: ET.Element, conditions: tuple[str, ...] = (), branches: tuple[str, ...] = ()) -> list[dict]:
    """Preserve ancestor/item conditions, metadata edits and imports instead of pretending to evaluate them."""
    condition = element.get("Condition")
    active = conditions + ((condition,) if condition else ())
    tag = element.tag.rsplit("}", 1)[-1]
    contexts = branches + ((tag,) if tag in {"When", "Otherwise"} else ())
    result = []
    if tag in {"ProjectReference", "Import"}:
        result.append({"kind": tag, "attributes": dict(element.attrib), "conditions": list(active), "branches": list(contexts),
                       "metadata": [{"name": child.tag.rsplit("}", 1)[-1],
                                     "text": child.text or "", "attributes": dict(child.attrib)}
                                    for child in element]})
    for child in element:
        result.extend(declarations(child, active, contexts))
    return result


def inventory(roots: dict[str, Path]) -> dict:
    """Follow literal includes within allowed roots, retaining unresolved declarations and exact source hashes."""
    roots = {name: path.resolve(strict=True) for name, path in roots.items()}
    queue = deque(path.resolve() for root in roots.values() for path in catalog(root)
                  if path.suffix.lower() in PROJECT_SUFFIXES and path.is_file())
    projects = {}
    references = []
    imports = []
    seen = set()
    while queue:
        path = queue.popleft()
        key = os.path.normcase(str(path))
        if key in seen:
            continue
        seen.add(key)
        location = owner(path, roots)
        if location is None:
            continue
        root_name, relative = location
        identity = root_name + "/" + relative.as_posix()
        data = path.read_bytes()
        project = {"id": identity, "root": root_name, "path": relative.as_posix(),
                   "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}
        projects[key] = project
        for declaration in declarations(ET.fromstring(data)):
            row = {"from": identity, **declaration}
            if row["kind"] == "Import":
                imports.append(row)
                continue
            include = row["attributes"].get("Include")
            if include is None:
                references.append({**row, "status": "metadata-edit-not-an-include"})
                continue
            if any(token in include for token in ("$(", "@(", "%", "*", "?")):
                references.append({**row, "include": include, "status": "unevaluated-expression"})
                continue
            for item in include.split(";"):
                row = {"from": identity, **declaration, "include": item.strip()}
                if not row["include"] or any(token in row["include"] for token in ("$(", "@(", "%(", "*", "?")):
                    references.append({**row, "status": "unevaluated-expression"})
                    continue
                target = (path.parent / row["include"].replace("\\", os.sep)).resolve()
                target_owner = owner(target, roots)
                if target_owner is None:
                    references.append({**row, "status": "outside-allowed-source-roots"})
                elif not target.is_file():
                    references.append({**row, "status": "missing-literal-target"})
                elif target.suffix.lower() not in PROJECT_SUFFIXES:
                    references.append({**row, "status": "other-project-kind"})
                else:
                    name, target_relative = target_owner
                    references.append({**row, "status": "literal-target", "to": name + "/" + target_relative.as_posix()})
                    queue.append(target)
    ordered = sorted(projects.values(), key=lambda row: row["id"])
    for row in ordered:
        path = roots[row["root"]] / row["path"]
        if hashlib.sha256(path.read_bytes()).hexdigest() != row["sha256"]:
            raise RuntimeError("Project changed during graph capture: " + row["id"])
    return {"schemaVersion": 1, "scope": "Working-file managed ProjectReference include declarations only.",
            "limits": ["Conditions, imports, Remove/Update edits, generated items and property/item expressions are not evaluated.",
                       "Literal-target edges are declarations, not proof of an active framework-specific build dependency.",
                       "NuGet dependency resolution, source ownership, callable graphs and runtime behavior remain separate."],
            "roots": list(sorted(roots)), "projects": ordered,
            "references": sorted(references, key=lambda row: json.dumps(row, sort_keys=True)),
            "imports": sorted(imports, key=lambda row: json.dumps(row, sort_keys=True))}


def dot(document: dict) -> str:
    """Render literal include edges as an offline Graphviz graph, preserving conditional edge labels."""
    rows = ['digraph ProjectReferenceDeclarations {', '  rankdir=LR;',
            '  node [shape=box];']
    for project in document["projects"]:
        value = json.dumps(project["id"])
        rows.append(f"  {value};")
    for reference in document["references"]:
        if reference["status"] != "literal-target":
            continue
        attributes = ' [style=dashed,label="conditional"]' if reference["conditions"] or reference["branches"] else ""
        rows.append(f"  {json.dumps(reference['from'])} -> {json.dumps(reference['to'])}{attributes};")
    return "\n".join(rows + ["}", ""])


def main() -> int:
    """Write one new declaration report and DOT graph; never modify source repositories or restore packages."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", action="append", required=True, help="NAME=canonical checkout path")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--dot", type=Path, required=True)
    args = parser.parse_args()
    roots = {}
    for value in args.root:
        name, separator, path = value.partition("=")
        if not separator or not name or name in roots:
            parser.error("Each root needs a unique NAME=path.")
        roots[name] = Path(path)
    if args.output.exists() or args.dot.exists() or args.output.resolve() == args.dot.resolve():
        parser.error("Output paths must be distinct and new.")
    result = inventory(roots)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.dot.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
    with args.dot.open("x", encoding="utf-8") as output:
        output.write(dot(result))
    print(json.dumps({"projects": len(result["projects"]), "references": len(result["references"]),
                      "literalTargets": sum(row["status"] == "literal-target" for row in result["references"])}))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
