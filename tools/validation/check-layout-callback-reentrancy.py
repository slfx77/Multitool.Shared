"""Report static paths from platform layout callbacks to fallible native or XAML-mutating calls.

WinUI terminates the process with a fail-fast, bypassing both Application.UnhandledException
and AppDomain.UnhandledException, when pointer capture is mutated while a layout or input pass
is on the stack. Swap-chain reallocation and blocking fence waits inside that pass are equally
unsafe on the ASTA thread. This check reads an existing `multitool-dev inventory` artifact and
reports every callable below that reaches a forbidden sink through resolved static call edges.

Scope and honest limits. Static reachability cannot observe a runtime guard, and the source
analyzer folds anonymous functions into their authored enclosing callable, so a dispatcher post
is not a traversal boundary. A route that is correct only because it is dynamically guarded
therefore still appears here. Such routes are recorded in an explicit baseline naming the guard
that makes them safe; every other route fails. The baseline is a reviewed suppression, not
evidence that a route is safe, and it never substitutes for the native gate.

The inventory must come from a restored workspace. Without restored assets the WinUI and Vortice
symbols stay unresolved, the forbidden sinks are invisible, and the check would pass vacuously;
`--require-sinks` rejects that case explicitly.
"""
from __future__ import annotations

import argparse
import collections
import json
import sys
from pathlib import Path

# Callables the platform invokes during a layout, composition or lifecycle pass.
CALLBACKS = (
    "NativeViewport.OnPanelSizeChanged",
    "NativeViewport.OnPanelCompositionScaleChanged",
    "NativeSceneCameraInput.OnSizeChanged",
    "NativeSceneCameraInput.OnScaleChanged",
    "NativeSceneCameraInput.OnSuspended",
    "NativeSceneCameraInput.OnViewStateChanged",
)

# Calls that must never run while one of those callbacks is on the stack.
SINKS = (
    "UIElement.ReleasePointerCapture",
    "UIElement.CapturePointer",
    "IDXGISwapChain.ResizeBuffers",
    "ISwapChainPanelNative.SetSwapChain",
)


def load_calls(inventory: Path) -> dict[str, list[str]]:
    """Read resolved static call edges as an adjacency map keyed by caller identity."""
    document = json.loads(inventory.read_text(encoding="utf-8"))
    if not document.get("complete", document.get("Complete")):
        raise ValueError("The inventory is incomplete; resolve its diagnostics before checking.")
    edges = document.get("edges", document.get("Edges")) or []
    calls: dict[str, list[str]] = collections.defaultdict(list)
    for edge in edges:
        if edge.get("kind") == "call":
            calls[edge["from"]].append(edge["to"])
    return calls


def trace(calls: dict[str, list[str]], start: str) -> list[list[str]]:
    """Return one shortest call path to every forbidden sink reachable from this callable."""
    previous: dict[str, str | None] = {start: None}
    queue = collections.deque([start])
    paths: list[list[str]] = []
    while queue:
        current = queue.popleft()
        for target in calls.get(current, []):
            if target in previous:
                continue
            previous[target] = current
            if any(sink in target for sink in SINKS):
                path, node = [], target
                while node is not None:
                    path.append(node)
                    node = previous[node]
                paths.append(list(reversed(path)))
            queue.append(target)
    return paths


def route(path: list[str]) -> str:
    """Name one route by its callable identities, independently of project or framework prefixes."""
    return " -> ".join(step.split("::")[-1].split("(")[0] for step in path)


def load_baseline(path: Path | None) -> dict[str, str]:
    """Read reviewed dynamically-guarded routes as a route-to-justification map."""
    if path is None:
        return {}
    document = json.loads(path.read_text(encoding="utf-8"))
    entries = document.get("guardedRoutes") or []
    if any(not entry.get("route") or not entry.get("guard") for entry in entries):
        raise ValueError("Every baseline route requires an explicit guard justification.")
    return {entry["route"]: entry["guard"] for entry in entries}


def check(inventory: Path, require_sinks: bool, baseline: Path | None) -> dict:
    """Report every forbidden reachable path, separating reviewed guarded routes from new ones."""
    calls = load_calls(inventory)
    allowed = load_baseline(baseline)
    reachable = {target for targets in calls.values() for target in targets}
    present = sorted(sink for sink in SINKS if any(sink in node for node in reachable))
    if require_sinks and not present:
        raise ValueError(
            "No forbidden sink appears in the inventory; the workspace is unrestored, so this check is vacuous."
        )
    findings: list[dict] = []
    guarded: list[dict] = []
    for callback in CALLBACKS:
        for start in sorted(node for node in calls if callback in node):
            for path in trace(calls, start):
                record = {"callback": callback, "from": start, "sink": path[-1],
                          "path": path, "route": route(path)}
                if record["route"] in allowed:
                    guarded.append(record | {"guard": allowed[record["route"]]})
                else:
                    findings.append(record)
    stale = sorted(set(allowed) - {record["route"] for record in guarded})
    return {
        "inventory": str(inventory),
        "observedSinks": present,
        "checkedCallbacks": list(CALLBACKS),
        "forbiddenSinks": list(SINKS),
        "guardedRoutes": guarded,
        "staleBaselineRoutes": stale,
        "findings": findings,
    }


def main() -> int:
    """Return 0 when every reachable path is reviewed, 1 for unguarded paths, 2 for bad input."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inventory", required=True, type=Path, help="inventory.json from multitool-dev inventory")
    parser.add_argument("--out", type=Path, help="optional receipt path")
    parser.add_argument("--require-sinks", action="store_true", help="fail when the inventory resolves no sink at all")
    parser.add_argument("--baseline", type=Path, help="reviewed dynamically-guarded routes to accept")
    arguments = parser.parse_args()
    try:
        report = check(arguments.inventory, arguments.require_sinks, arguments.baseline)
    except (OSError, ValueError, json.JSONDecodeError) as failure:
        print(f"error: {failure}", file=sys.stderr)
        return 2
    if arguments.out:
        arguments.out.parent.mkdir(parents=True, exist_ok=True)
        arguments.out.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    for record in report["guardedRoutes"]:
        print(f"guarded: {record['route']}")
        print(f"    guard: {record['guard']}")
    for stale in report["staleBaselineRoutes"]:
        print(f"stale baseline route no longer present: {stale}")
    for finding in report["findings"]:
        print(f"forbidden: {finding['callback']} reaches {finding['sink'].split('::')[-1]}")
        for step in finding["path"][1:]:
            print(f"    {step.split('::')[-1]}")
    print(f"{len(report['findings'])} unguarded path(s), {len(report['guardedRoutes'])} reviewed; "
          f"sinks observed: {len(report['observedSinks'])}/{len(SINKS)}")
    return 1 if report["findings"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
