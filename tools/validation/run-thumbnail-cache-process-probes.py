"""Exercise a freshly built real thumbnail-cache worker in bounded, observable independent processes."""
from __future__ import annotations

import argparse
import datetime
import json
from pathlib import Path
import shutil
import struct
import sys
import time
import traceback

from thumbnail_cache_probe_support import Worker, audit, digest, expected_hits, key_for, require, shard_keys


class Acceptance:
    """Run real-cache scenarios while retaining all owned workers for bounded failure cleanup."""

    def __init__(self, worker: Path, output: Path) -> None:
        """Bind the harness to actual managed binaries before launching any process."""
        self.worker = worker
        self.output = output
        self.children: list[Worker] = []
        self.results: list[dict] = []
        self.command = ["dotnet", str(worker)] if worker.suffix.lower() == ".dll" else [str(worker)]
        names = {worker.name, "ThumbnailCacheWorker.dll", "ThumbnailCacheWorker.deps.json",
                 "ThumbnailCacheWorker.runtimeconfig.json", "Slfx77.Multitool.Core.dll"}
        self.binaries = {name: digest(worker.parent / name) for name in sorted(names)}

    def start(self, label: str, root: Path, budget: int | str = 32768, entries: int | str = 32) -> Worker:
        """Require the loaded Core/worker hashes, PID and effective quotas to match this run."""
        child = Worker(self.command + ["session", str(root), str(budget), str(entries)], self.output, label)
        self.children.append(child)
        ready = child.event("ready", timeout=10)
        require(ready.get("protocol") == 2 and ready.get("pid") == child.process.pid, "Worker protocol/PID mismatch.")
        for field, name in (("worker", "ThumbnailCacheWorker.dll"), ("core", "Slfx77.Multitool.Core.dll")):
            require(ready.get(field) == {"name": name, "sha256": self.binaries[name]}, "Loaded assembly identity differs.")
        require(ready["maximumBytes"] == (512 * 1024 * 1024 if budget == "default" else budget), "Byte quota differs.")
        require(ready["maximumEntries"] == (16384 if entries == "default" else entries), "Entry quota differs.")
        return child

    def quotas(self, label: str, budget: int | str, entries: int | str, width: int, per_writer: int,
               retained: int, racing_reader: bool) -> None:
        """Interleave writers and an optional reader, then require exact audited survivors in a fresh process."""
        root = self.output / label
        barrier = self.output / f"{label}.barrier"
        keys = [[identity for shard in range(16) for identity in shard_keys(f"{label}-{writer}", per_writer, shard)]
                for writer in range(2)]
        all_keys = keys[0] + keys[1]
        expected = {identity: (width, width) for identity in all_keys}
        writers = [self.start(f"{label}-writer-{i}", root, budget, entries) for i in range(2)]
        reader = self.start(f"{label}-racing-reader", root, budget, entries) if racing_reader else None
        requests = [child.send("write", group, width=width, height=width, barrier=str(barrier))
                    for child, group in zip(writers, keys)]
        reader_request = reader.send("read", all_keys, width=width, height=width,
                                     rounds=8, delayMs=20, barrier=str(barrier)) if reader else None
        for child, request in zip(writers, requests):
            child.event("armed", request)
        if reader:
            reader.event("armed", reader_request)
        barrier.touch()
        for child, request in zip(writers, requests):
            child.event("started", request)
        if reader:
            reader.event("started", reader_request)
        reports = [child.event("result", request) for child, request in zip(writers, requests)]
        for result, group in zip(reports, keys):
            require(result.get("status") == "ok" and result.get("writes") == len(group), "Writer omitted requests.")
        # Stopwatch timestamps share the OS monotonic clock; require overlapping active workload intervals.
        require(max(result["started"] for result in reports) < min(result["completed"] for result in reports),
                "The writer workloads did not overlap; this is not concurrency evidence.")
        if reader:
            observed = reader.event("result", reader_request)
            require(observed.get("status") == "ok" and observed.get("hits"), "The concurrent reader observed no valid hits.")
            require(any(max(observed["started"], result["started"]) < min(observed["completed"], result["completed"])
                        for result in reports), "Reader/writer workload intervals did not overlap.")
            reports.append(observed)
            reader.close()
        for child in writers:
            child.close()
        actual_budget = 512 * 1024 * 1024 if budget == "default" else budget
        actual_entries = 16384 if entries == "default" else entries
        scanned = audit(root, actual_budget, actual_entries, expected, exact_per_shard=retained)
        fresh = self.start(f"{label}-fresh-reader", root, budget, entries)
        observed = fresh.run("read", all_keys, width=width, height=width)
        expected_hits(observed, scanned["identities"])
        fresh.close()
        final = audit(root, actual_budget, actual_entries, expected, exact_per_shard=retained)
        require(final["identities"] == scanned["identities"], "Fresh reads changed committed image membership.")
        self.results.append({"scenario": label, "workers": reports, "fresh_reader": observed, "audit": final})

    def foreign_catalog(self) -> None:
        """Use one long-lived cache across foreign eviction/clear, then prove local hits do not repeatedly scan."""
        root = self.output / "foreign-catalog"
        first, second = shard_keys("foreign", 2, 0)
        owner = self.start("catalog-owner", root, entries=16)
        other = self.start("catalog-other", root, entries=16)
        owner.run("write", [first])
        expected_hits(owner.run("read", [first]), [first])
        other.run("write", [second])
        foreign = owner.run("read", [first, second])
        expected_hits(foreign, [second])
        require(foreign["recoveryScanDelta"] == 1, "The long-lived catalog did not recover a foreign mutation.")
        local = owner.run("read", [second], rounds=10)
        expected_hits(local, [second])
        require(local["recoveryScanDelta"] == 0, "Ordinary local hits repeatedly scanned the shard.")
        other.run("clear")
        expected_hits(owner.run("read", [second]), [])
        owner.close()
        other.close()
        scanned = audit(root, 32768, 16, {first: (8, 8), second: (8, 8)}, exact_per_shard=0)
        self.results.append({"scenario": "foreign-catalog", "foreign": foreign, "local": local, "audit": scanned})

    def abandoned_and_canceled(self, dirty: bool) -> None:
        """Observe the real shard lease before terminating its owner or canceling a blocked cache operation."""
        label = "abandoned-dirty-owner" if dirty else "canceled-waiter"
        root = self.output / label
        identity = shard_keys(label, 1, 0)[0]
        seeded = self.start(label + "-seed", root)
        seeded.run("write", [identity])
        seeded.close()
        owner = self.start(label + "-holder", root)
        waiting = self.start(label + "-waiter", root)
        hold = owner.send("hold", [identity], dirty=dirty)
        owner.event("armed", hold)
        owner.event("started", hold)
        owner.event("held", hold)
        before = {path.name: digest(path) for path in (root / "00").iterdir() if path.is_file() and path.name != ".lease"}
        if dirty:
            state = (root / "00/.state").read_bytes()
            require(state[:8] == b"MTSTATE1" and state[24] == 1, "The interrupted state was not actually injected.")
            require(any(name.startswith(".pending-") for name in before) and ".state.new" in before,
                    "The interrupted mutation did not leave its pending artifacts.")
        request = waiting.send("read", [identity], cancelAfterMs=0 if dirty else 200)
        waiting.event("armed", request)
        waiting.event("started", request)
        if dirty:
            time.sleep(0.1)
            require(waiting.process.poll() is None and waiting.events.empty(), "Reader bypassed the confirmed held lease.")
            owner.kill_owned()
            result = waiting.event("result", request)
            expected_hits(result, [identity])
            require(result["recoveryScanDelta"] == 1, "The interrupted catalog was not recovered.")
        else:
            result = waiting.event("result", request, timeout=5)
            require(result.get("status") == "canceled" and 100 <= result["milliseconds"] < 1500,
                    "Lease cancellation did not complete before the storage timeout.")
            after = {path.name: digest(path) for path in (root / "00").iterdir() if path.is_file() and path.name != ".lease"}
            require(before == after, "A canceled waiter mutated committed state or pixels.")
            owner.kill_owned()
            expected_hits(waiting.run("read", [identity]), [identity])
        waiting.close()
        scanned = audit(root, 32768, 32, {identity: (8, 8)})
        require(scanned["identities"] == [identity], "Recovery lost a valid prior result.")
        self.results.append({"scenario": label, "waiter": result, "audit": scanned,
                             "fault_injection": "dirty marker and partial files under the real OS lease" if dirty else None})

    def corrupt_entries(self) -> None:
        """Damage published entries between processes and require exact misses, removal, then successful repair."""
        root = self.output / "corrupt-entries"
        keys = [shard_keys("corrupt", 1, shard)[0] for shard in range(3)]
        writer = self.start("corrupt-seed", root)
        writer.run("write", keys)
        writer.close()
        for index, identity in enumerate(keys):
            path = root / f"{index:02x}" / f"{key_for(identity)}.thumb"
            data = bytearray(path.read_bytes())
            if index == 0:
                data[80] ^= 0x80  # Same identity and length; a reader must verify the actual pixel checksum.
            elif index == 1:
                data[8] ^= 0x80  # Same file name; the embedded key must still match it.
            else:
                data[40:48] = struct.pack("<ii", 2147483647, 2147483647)  # Reject before allocation.
            path.write_bytes(data)
        reader = self.start("corrupt-reader", root)
        misses = reader.run("read", keys)
        expected_hits(misses, [])
        require(not list(root.rglob("*.thumb")), "A corrupt entry was retained after being requested.")
        reader.run("write", keys)
        expected_hits(reader.run("read", keys), keys)
        reader.close()
        scanned = audit(root, 32768, 32, {identity: (8, 8) for identity in keys})
        require(scanned["entries"] == 3, "Valid repairs were not published.")
        self.results.append({"scenario": "corrupt-entries", "initial_misses": misses, "audit": scanned})


def main() -> int:
    """Retain a passed or failed receipt and reap only workers created by this invocation."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--worker", required=True, type=Path, help="Freshly built worker DLL or apphost; no SDK build is invoked.")
    parser.add_argument("--output", required=True, type=Path, help="New artifact/cache directory; it is never deleted by the harness.")
    parser.add_argument("--profile", choices=("quick", "full"), default="full", help="Full also fills and evicts under the actual 512 MiB defaults.")
    parser.add_argument("--build-receipt", type=Path, help="Optional coordinated build/source receipt retained for external provenance review.")
    options = parser.parse_args()
    output = options.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    acceptance = None
    status = "failed"
    failure = None
    started = time.monotonic()
    receipt = {"started_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(), "profile": options.profile,
               "source_binding": "Loaded artifact hashes are verified; correspondence to source requires the coordinated build receipt."}
    try:
        if options.build_receipt:
            receipt["build_receipt"] = {"path": str(options.build_receipt.resolve(strict=True)), "sha256": digest(options.build_receipt)}
            shutil.copyfile(options.build_receipt, output / "coordinated-build-receipt.json")
        if options.profile == "full":
            require(shutil.disk_usage(output).free >= 1024 * 1024 * 1024, "Full probe requires 1 GiB of free artifact disk space.")
        acceptance = Acceptance(options.worker.resolve(strict=True), output)
        acceptance.quotas("entry-quota", 32768, 32, 8, 3, 2, True)
        acceptance.quotas("byte-quota", 1024 + 16 * 500, 128, 8, 3, 1, True)
        acceptance.foreign_catalog()
        acceptance.abandoned_and_canceled(dirty=True)
        acceptance.abandoned_and_canceled(dirty=False)
        acceptance.corrupt_entries()
        if options.profile == "full":
            acceptance.quotas("default-512mib", "default", "default", 1024, 4, 7, False)
        require(acceptance.binaries == {name: digest(acceptance.worker.parent / name) for name in acceptance.binaries},
                "Worker/runtime artifacts changed during execution.")
        status = "passed"
    except BaseException as error:
        failure = {"type": type(error).__name__, "message": str(error), "traceback": traceback.format_exc()}
    finally:
        if acceptance:
            cleanup_errors = []
            if status == "passed" and any(child.process.poll() is None for child in acceptance.children):
                status = "failed"
                receipt["unexpected_live_workers"] = [child.label for child in acceptance.children if child.process.poll() is None]
            for child in acceptance.children:
                try:
                    child.kill_owned()
                except BaseException as error:
                    cleanup_errors.append(str(error))
            if cleanup_errors:
                status = "failed"
                receipt["cleanup_errors"] = cleanup_errors
            receipt.update({"binaries": acceptance.binaries, "results": acceptance.results,
                            "processes": [child.receipt() for child in acceptance.children]})
        receipt.update({"status": status, "failure": failure, "seconds": time.monotonic() - started,
                        "default_budget_executed": options.profile == "full" and status == "passed",
                        "scripts": {path.name: digest(path) for path in (Path(__file__), Path(__file__).with_name("thumbnail_cache_probe_support.py"))}})
        (output / "acceptance.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"status": status, "receipt": str(output / "acceptance.json"), "failure": failure and failure["message"]}))
    return 0 if status == "passed" else 1


if __name__ == "__main__":
    sys.exit(main())
