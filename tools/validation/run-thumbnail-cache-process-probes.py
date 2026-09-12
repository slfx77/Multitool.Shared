"""Exercise an already-built thumbnail-cache worker without invoking the SDK."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import time


def require(condition: bool, message: str) -> None:
    """Reject a failed validation even when Python assertions are disabled."""
    if not condition:
        raise RuntimeError(message)


def digest(path: Path) -> str:
    """Hash one bounded worker binary or metadata artifact."""
    return hashlib.sha256(path.read_bytes()).hexdigest()


def key_for(identity: str, index: int) -> str:
    """Independently reproduce the worker's invariant source-identity encoding."""
    return hashlib.sha256(f"worker-v1|{identity}|{index}".encode()).hexdigest()


def audit(root: Path, maximum_bytes: int, maximum_entries: int,
          expected: dict[str, int]) -> dict[str, int]:
    """Verify every surviving header and pixel buffer independently of the cache reader."""
    files = [path for path in root.rglob("*") if path.is_file()]
    entries = [path for path in files if path.suffix == ".thumb"]
    logical_bytes = sum(path.stat().st_size for path in files)
    require(logical_bytes <= maximum_bytes, "Cache file-byte quota was exceeded.")
    require(0 < len(entries) <= maximum_entries, "Unexpected cache entry count.")
    require(not any(path.suffix in (".tmp", ".new") for path in files),
            "A completed operation left a temporary entry.")
    for path in entries:
        data = path.read_bytes()
        require(len(data) == 336 and data[:8] == b"MTCACHE1", "Invalid entry length or revision.")
        require(data[8:40].hex() == path.stem, "Entry identity differs from its filename.")
        require(struct.unpack("<ii", data[40:48]) == (8, 8), "Invalid image dimensions.")
        require(hashlib.sha256(data[:48] + data[80:]).digest() == data[48:80], "Invalid entry checksum.")
        require(path.stem in expected, "Unexpected source identity was published.")
        require(data[80:] == bytes([expected[path.stem]]) * 256, "Wrong pixels were published.")
    return {"entries": len(entries), "logical_bytes": logical_bytes}


def main() -> None:
    """Run bounded process concurrency and abandoned-owner probes in a newly created artifact directory."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--worker", required=True, type=Path, help="Already-built worker executable or DLL.")
    parser.add_argument("--output", required=True, type=Path, help="New directory retained with evidence and caches.")
    options = parser.parse_args()
    worker = options.worker.resolve(strict=True)
    output = options.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    command = ["dotnet", str(worker)] if worker.suffix.lower() == ".dll" else [str(worker)]
    children: list[subprocess.Popen[str]] = []
    results: list[dict[str, object]] = []

    def start(arguments: list[str]) -> subprocess.Popen[str]:
        """Start and retain ownership of one worker with captured streams and no visible console."""
        child = subprocess.Popen(command + arguments, stdout=subprocess.PIPE,
                                 stderr=subprocess.PIPE, text=True,
                                 creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        children.append(child)
        return child

    def finish(child: subprocess.Popen[str], label: str) -> dict[str, object]:
        """Bound one worker lifetime, retain its exact output, and require its JSON success report."""
        stdout, stderr = child.communicate(timeout=60)
        (output / f"{label}.stdout.txt").write_text(stdout, encoding="utf-8")
        (output / f"{label}.stderr.txt").write_text(stderr, encoding="utf-8")
        require(child.returncode == 0, f"Worker {label} failed with exit {child.returncode}.")
        return json.loads(stdout)

    try:
        for scenario, budget, entry_limit in (("entry-quota", 32768, 32),
                                               ("byte-quota", 1024 + 16 * 500, 128)):
            root = output / scenario
            barrier = output / f"{scenario}.barrier"
            identities = ("writer-a", "writer-b")
            expected = {key_for(identity, index): hashlib.sha256(identity.encode()).digest()[0]
                        for identity in identities for index in range(96)}
            writers = [start(["write", str(root), identity, "96", str(budget),
                              str(entry_limit), str(barrier)]) for identity in identities]
            barrier.touch()
            for index, child in enumerate(writers):
                results.append({"scenario": scenario, "writer": index,
                                **finish(child, f"{scenario}-write-{index}")})
            results.append({"scenario": scenario, "audit": audit(root, budget, entry_limit, expected)})
            for index, identity in enumerate(identities):
                child = start(["read", str(root), identity, "96", str(budget), str(entry_limit)])
                results.append({"scenario": scenario, "reader": index,
                                **finish(child, f"{scenario}-read-{index}")})

        root = output / "abandoned-owner"
        identity = next(f"lease-{value}" for value in range(10000)
                        if int(key_for(f"lease-{value}", 0)[:2], 16) & 15 == 0)
        held = start(["hold", str(root)])
        # A bounded background read avoids blocking forever if the worker fails before READY.
        import concurrent.futures
        with concurrent.futures.ThreadPoolExecutor(max_workers=1) as executor:
            ready = executor.submit(held.stdout.readline)
            try:
                require(ready.result(timeout=10).strip() == "READY", "Lease owner did not become ready.")
            except BaseException:
                held.kill()
                held.wait(timeout=10)
                raise
        request = start(["write", str(root), identity, "1", "32768", "32"])
        time.sleep(0.15)
        require(request.poll() is None, "Worker bypassed an exclusively held shard lease.")
        held.kill()  # Only this harness-owned probe is terminated; OS handle release is the behavior under test.
        held.communicate(timeout=10)
        results.append({"scenario": "abandoned-owner", **finish(request, "abandoned-owner-write")})
        expected = {key_for(identity, 0): hashlib.sha256(identity.encode()).digest()[0]}
        results.append({"scenario": "abandoned-owner", "audit": audit(root, 32768, 32, expected)})
        binaries = {worker.name: digest(worker)}
        core = worker.parent / "Slfx77.Multitool.Core.dll"
        if core.is_file():
            binaries[core.name] = digest(core)
        (output / "acceptance.json").write_text(json.dumps({"status": "passed", "binaries": binaries,
                                                            "results": results}, indent=2), encoding="utf-8")
    finally:
        for child in children:
            if child.poll() is None:
                child.kill()
                child.communicate(timeout=10)


if __name__ == "__main__":
    main()
