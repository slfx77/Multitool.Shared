"""Count MSBuild warnings per rule from restore, build and publish logs; reads text only, starts nothing.

An MSBuild file log at normal verbosity prints every warning twice: once where it happens and once
in the summary after "Build succeeded." or "Build FAILED.". Only the first occurrence is an event.
The counter stops at the summary and compares its own count with the log's "N Warning(s)" line.

Per rule it reports events as emitted, distinct sites (file, line, column; a multi-target project
reports one line once per framework) and the scope of each event: the tree's own projects, the
pinned Shared submodule, or external (SDK and package files). rehearsal_chain.py runs it on every
restore, build and publish log and on the logs a guest phase copies back; docs/chain-rehearsal.md
(section 1.8) describes the record it feeds. Standard library only.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

# "origin : [subcategory] category [code] : text" with an optional node prefix such as "  12>" or "3:2>".
DIAGNOSTIC = re.compile(
    r"^\s*(?:\d+(?::\d+)?>)?\s*(?P<origin>.*?)\s*:\s*(?:(?P<subcategory>[A-Za-z][A-Za-z ]*?)\s+)?"
    r"(?P<category>warning|error)(?:\s+(?P<code>[A-Za-z_][A-Za-z0-9_]*\d))?\s*:\s*(?P<message>.*)$")
LOCATION = re.compile(r"^(?P<file>.*?)\((?P<line>\d+)(?:,(?P<column>\d+))?(?:,\d+,\d+)?\)$")
PROJECT = re.compile(r"\s\[(?P<project>[^\[\]]+)\]\s*$")
PREFIX = re.compile(r"^\s*(?:\d+(?::\d+)?>)?\s*")
COUNT = re.compile(r"^(\d+) (Warning|Error)\(s\)$")
TERMINAL = re.compile(r"^Build (succeeded|failed) with (\d+) warning\(s\)")
NO_CODE = "(no code)"
SHARED_PREFIX = "shared/Multitool.Shared"


def parse_build_log(text: str) -> dict:
    """Return the warning events of one log, its own summary counts and whether the two agree."""
    events, in_summary = [], False
    summary = {"warnings": None, "errors": None, "result": None, "builds": 0}
    for raw in text.splitlines():
        bare = PREFIX.sub("", raw, count=1).rstrip()
        if bare.startswith("Build started"):
            in_summary = False
            continue
        if bare in ("Build succeeded.", "Build FAILED."):
            in_summary = True
            summary["builds"] += 1
            failed = bare == "Build FAILED." or summary["result"] == "failed"
            summary["result"] = "failed" if failed else "succeeded"
            continue
        terminal = TERMINAL.match(bare)
        if terminal:
            summary["builds"] += 1
            summary["result"] = "failed" if terminal.group(1) == "failed" or summary["result"] == "failed" else "succeeded"
            summary["warnings"] = (summary["warnings"] or 0) + int(terminal.group(2))
            continue
        count = COUNT.match(bare)
        if count:
            key = "warnings" if count.group(2) == "Warning" else "errors"
            summary[key] = (summary[key] or 0) + int(count.group(1))
            continue
        if bare.startswith("Time Elapsed"):
            in_summary = False
            continue
        if in_summary:
            continue
        match = DIAGNOSTIC.match(raw)
        if not match or match.group("category") != "warning":
            continue
        message = match.group("message")
        project = PROJECT.search(message)
        if project:
            message = message[:project.start()]
        origin = match.group("origin").strip()
        location = LOCATION.match(origin)
        events.append({
            "code": match.group("code") or NO_CODE,
            "file": (location.group("file") if location else origin).strip(),
            "line": int(location.group("line")) if location else None,
            "column": int(location.group("column")) if location and location.group("column") else None,
            "subcategory": match.group("subcategory"),
            "project": project.group("project") if project else None,
            "message": message.strip(),
        })
    consistent = None if summary["warnings"] is None else summary["warnings"] == len(events)
    return {"events": events, "summary": summary, "consistent": consistent}


def _normal(path: str | None) -> str:
    return (path or "").replace("\\", "/").lower()


def scope_of(event: dict, repo_root: str, shared_prefix: str | None = SHARED_PREFIX) -> str:
    """Classify one event as own, shared (the pinned submodule), external (SDK, package cache) or none."""
    root = _normal(repo_root).rstrip("/") + "/"
    shared = root + _normal(shared_prefix).strip("/") + "/" if shared_prefix else None
    project = _normal(event.get("project")).split("::", 1)[0]
    file = _normal(event.get("file"))
    for candidate in (file if ("/" in file) else "", project):
        if not candidate:
            continue
        if shared and candidate.startswith(shared):
            return "shared"
        if candidate.startswith(root):
            return "own"
        if candidate == file and project:
            continue  # an SDK or package file reported for a project: let the project decide
        return "external"
    return "none"


def count_by_rule(events: list[dict], repo_root: str, shared_prefix: str | None = SHARED_PREFIX) -> dict:
    """Per rule: events as emitted, distinct source sites, and events per scope; rules sorted by events."""
    emitted, sites, scopes = Counter(), {}, {}
    for event in events:
        code = event["code"]
        emitted[code] += 1
        sites.setdefault(code, set()).add((_normal(event["file"]), event["line"], event["column"],
                                           event["message"] if event["line"] is None else ""))
        scopes.setdefault(code, Counter())[scope_of(event, repo_root, shared_prefix)] += 1
    rules = {code: {"events": emitted[code], "sites": len(sites[code]), "scopes": dict(sorted(scopes[code].items()))}
             for code in sorted(emitted, key=lambda name: (-emitted[name], name))}
    totals = Counter()
    for code in scopes:
        totals.update(scopes[code])
    return {"events": len(events), "sites": sum(len(group) for group in sites.values()),
            "scopes": dict(sorted(totals.items())), "rules": rules}


def guest_root(events: list[dict], label: str, application: str) -> str | None:
    """The guest's checkout root for one label, found in the paths the guest build reported.

    The guest extracts each label to <cache>/<label>/<application>/; the cache folder itself
    is the guest user's home and is not known on Windows.
    """
    marker = f"/{label}/{application}/".lower()
    for event in events:
        for value in (event.get("file"), event.get("project")):
            path = (value or "").replace("\\", "/")
            index = path.lower().find(marker)
            if index >= 0:
                return path[:index + len(marker) - 1]
    return None


def combine(parsed_logs: list[dict]) -> dict:
    """Join several parsed logs of one link (for example a guest phase's build and publish logs)."""
    events, warnings, errors, builds, consistent, failed = [], 0, 0, 0, True, False
    known = False
    for parsed in parsed_logs:
        events += parsed["events"]
        summary = parsed["summary"]
        builds += summary["builds"]
        failed = failed or summary["result"] == "failed"
        if summary["warnings"] is not None:
            known = True
            warnings += summary["warnings"]
        errors += summary["errors"] or 0
        if parsed["consistent"] is False:
            consistent = False
    return {"events": events,
            "summary": {"warnings": warnings if known else None, "errors": errors, "builds": builds,
                        "result": None if not builds else ("failed" if failed else "succeeded")},
            "consistent": consistent if known else None}


def top_rules(counts: dict, limit: int = 10) -> list[tuple[str, int]]:
    """The largest rules for the record's one-line summary."""
    return [(code, rule["events"]) for code, rule in list(counts["rules"].items())[:limit]]


def report(parsed: dict, repo_root: str, shared_prefix: str | None = SHARED_PREFIX) -> dict:
    """The JSON a link keeps: the log's own summary, whether the count agrees, and the table per rule."""
    counts = count_by_rule(parsed["events"], repo_root, shared_prefix)
    return {"summary": parsed["summary"], "consistent": parsed["consistent"], "root": repo_root, **counts}


def read_text(path: Path) -> str:
    """MSBuild writes UTF-8 when asked (-flp ...;Encoding=UTF-8); undecodable bytes are replaced, not fatal."""
    return path.read_bytes().decode("utf-8-sig", errors="replace")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--log", type=Path, action="append", required=True, help="An MSBuild or console log; repeat to join several.")
    parser.add_argument("--root", required=True, help="The tree's root as the build saw it (Windows path, or the guest path).")
    parser.add_argument("--no-shared", action="store_true", help="The tree is Shared itself: no submodule scope.")
    parser.add_argument("--out", type=Path, help="Write the JSON here; the folder must exist. Never overwrites.")
    arguments = parser.parse_args()
    parsed = combine([parse_build_log(read_text(path)) for path in arguments.log])
    result = report(parsed, arguments.root, None if arguments.no_shared else SHARED_PREFIX)
    text = json.dumps(result, indent=2) + "\n"
    if arguments.out:
        with arguments.out.open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(text)
    print(json.dumps({"events": result["events"], "sites": result["sites"], "consistent": result["consistent"],
                      "top": top_rules(result)}))
    return 0


if __name__ == "__main__":
    sys.exit(main())
