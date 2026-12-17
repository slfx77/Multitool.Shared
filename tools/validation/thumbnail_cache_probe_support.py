"""Bounded process supervision and an independent on-disk thumbnail artifact audit."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import queue
import struct
import subprocess
import threading
import time


def require(condition: bool, message: str) -> None:
    """Reject failed acceptance even when Python assertions are disabled."""
    if not condition:
        raise RuntimeError(message)


def digest(path: Path) -> str:
    """Hash artifacts in bounded chunks, including larger runtime assemblies."""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def key_for(identity: str) -> str:
    """Independently derive the documented fixture identity; do not call production key code."""
    return hashlib.sha256(("worker-v2|" + identity).encode()).hexdigest()


def pattern_for(identity: str) -> bytes:
    """Bind expected pixels to the complete identity so another entry cannot substitute its pixels."""
    return hashlib.sha256(("pixels-v2|" + identity).encode()).digest()


def shard_keys(label: str, count: int, shard: int) -> list[str]:
    """Choose bounded deterministic source identities that exercise a particular quota shard."""
    found = []
    for index in range(100000):
        identity = f"{label}-{index}"
        if int(key_for(identity)[:2], 16) & 15 == shard:
            found.append(identity)
            if len(found) == count:
                return found
    raise RuntimeError("Fixture identity search exceeded its bound.")


def expected_hits(result: dict, identities: list[str] | set[str]) -> None:
    """Require exact hit identity and uniqueness, rather than accepting an all-miss reader."""
    actual = result.get("hits")
    require(result.get("status") == "ok" and isinstance(actual, list), "A reader did not succeed.")
    require(len(actual) == len(set(actual)) and set(actual) == set(identities),
            f"Reader hits differ: expected {len(identities)}, observed {len(actual)}.")


def audit(root: Path, maximum_bytes: int, maximum_entries: int,
          expected: dict[str, tuple[int, int]], exact_per_shard: int | None = None,
          recorded: tuple[int, int] | None = None) -> dict:
    """Stream every surviving entry and verify quotas, identity, revision, state and independent expected pixels.

    ``recorded`` is the (bytes, entries) the root record must hold when it differs from the quotas the survivors are
    checked against, for example (0, 0) after a canceled Off left files that nothing may serve.
    """
    recorded_bytes, recorded_entries = recorded if recorded is not None else (maximum_bytes, maximum_entries)
    by_digest = {key_for(identity): (identity, size) for identity, size in expected.items()}
    count = [0] * 16
    used = [0] * 16
    hits = []
    logical_bytes = 0
    for path in sorted(root.rglob("*")):
        require(not path.is_symlink() and not getattr(path, "is_junction", lambda: False)(),
                f"Cache artifact is a filesystem link: {path}")
        relative = path.relative_to(root)
        if path.is_dir():
            require(len(relative.parts) == 1 and path.name in {f"{i:02x}" for i in range(16)},
                    "Unexpected cache directory.")
            continue
        size = path.stat().st_size
        logical_bytes += size
        if relative.as_posix() == ".configuration":
            require(path.read_bytes() == b"MTCFG001" + struct.pack("<qiii", recorded_bytes, recorded_entries, 16, 16 * 1024 * 1024),
                    "Recorded cache defaults or quota identity differ.")
            continue
        if path.name == ".lease":
            require(size == 0, "Lease metadata is not empty.")
            continue
        require(len(relative.parts) == 2 and relative.parts[0] in {f"{i:02x}" for i in range(16)},
                "Unexpected cache-owned artifact.")
        shard = int(relative.parts[0], 16)
        if path.name == ".state":
            state = path.read_bytes()
            require(len(state) == 25 and state[:8] == b"MTSTATE1" and state[24] == 0 and any(state[8:24]),
                    "A completed operation left dirty or malformed state.")
            continue
        require(path.suffix == ".thumb" and path.stem in by_digest,
                "Unexpected entry or an unrecovered temporary file.")
        require(int(path.stem[:2], 16) & 15 == shard, "Entry is in the wrong digest shard.")
        identity, (width, height) = by_digest[path.stem]
        require(size == 80 + width * height * 4, "Entry size differs from its independently expected image.")
        with path.open("rb") as stream:
            header = stream.read(80)
            require(header[:8] == b"MTCACHE1" and header[8:40].hex() == path.stem,
                    "Entry revision or embedded identity differs from its filename.")
            require(struct.unpack("<ii", header[40:48]) == (width, height), "Image dimensions differ.")
            checksum = hashlib.sha256(header[:48])
            pattern = pattern_for(identity)
            offset = 0
            while block := stream.read(65536):
                checksum.update(block)
                repeated = (pattern * ((len(block) + 63) // 32))[offset % 32:offset % 32 + len(block)]
                require(block == repeated, "Entry pixels belong to another identity or are corrupt.")
                offset += len(block)
            require(checksum.digest() == header[48:80], "Entry checksum failed.")
        hits.append(identity)
        count[shard] += 1
        used[shard] += size
    require((root / ".configuration").is_file(), "Cache configuration is absent.")
    require(logical_bytes <= maximum_bytes, "The logical cache file-byte budget was exceeded.")
    require(sum(count) <= maximum_entries, "The entry catalog bound was exceeded.")
    require(all(value <= maximum_entries // 16 for value in count), "A shard exceeded its entry share.")
    require(all(value <= (maximum_bytes - 1024) // 16 for value in used), "A shard exceeded its byte share.")
    require(all(value == 0 or (root / f"{index:02x}/.state").is_file() for index, value in enumerate(count)),
            "A populated shard has no committed mutation state.")
    if exact_per_shard is not None:
        require(count == [exact_per_shard] * 16, "The full cache did not retain the expected number in every shard.")
    return {"entries": sum(count), "logical_bytes": logical_bytes, "shard_entries": count,
            "shard_bytes": used, "identities": sorted(hits)}


class Worker:
    """Own one child, its bounded protocol queue, exact logs and termination; never find or kill foreign PIDs."""

    def __init__(self, command: list[str], output: Path, label: str) -> None:
        """Start a hidden child with two drained pipes and retain every bounded output event."""
        self.label = label
        self.events: queue.Queue[dict | BaseException] = queue.Queue(maxsize=256)
        self.stream_errors: list[BaseException] = []
        self._error_lock = threading.Lock()
        self.next_id = 0
        self.terminated_by_harness = False
        self.threads: list[threading.Thread] = []
        self.process = subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                        stderr=subprocess.PIPE, text=True, encoding="utf-8", bufsize=1,
                                        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        try:
            for stream, path, protocol in ((self.process.stdout, output / f"{label}.stdout.ndjson", True),
                                           (self.process.stderr, output / f"{label}.stderr.txt", False)):
                thread = threading.Thread(target=self._drain, args=(stream, path, protocol), daemon=True)
                self.threads.append(thread)
                thread.start()
        except BaseException as error:
            cleanup_error = None
            try:
                self.kill_owned()
            except BaseException as failure:
                cleanup_error = str(failure)
            finally:
                for stream in (self.process.stdout, self.process.stderr):
                    if not stream.closed:
                        stream.close()
            detail = {**self.receipt(), "error": str(error), "cleanup_error": cleanup_error}
            (output / f"{label}.startup-failure.json").write_text(json.dumps(detail, indent=2), encoding="utf-8")
            raise RuntimeError(f"Owned worker {self.process.pid} reader startup failed; exit {self.process.poll()}: {error}") from error

    def _drain(self, stream, path: Path, protocol: bool) -> None:
        """Persist at most 1 MiB per stream, rejecting oversized or malformed protocol frames."""
        total = 0
        try:
            with path.open("w", encoding="utf-8") as log:
                while line := stream.readline(65537):
                    total += len(line)
                    log.write(line)
                    log.flush()
                    require(total <= 1024 * 1024 and len(line) <= 65536, "Worker output exceeded its bound.")
                    if protocol:
                        value = json.loads(line)
                        require(isinstance(value, dict), "Worker frame is not an object.")
                        self.events.put_nowait(value)
            if protocol:
                self.events.put_nowait(EOFError("Worker stdout closed."))
        except BaseException as error:
            with self._error_lock:
                self.stream_errors.append(error)
            try:
                self.events.put_nowait(error)
            except queue.Full:
                pass
        finally:
            stream.close()

    def event(self, kind: str, request: int | None = None, timeout: float = 45) -> dict:
        """Require the exact next event within a deadline; process failure cannot masquerade as a cache miss."""
        try:
            result = self.events.get(timeout=timeout)
        except queue.Empty as error:
            raise TimeoutError(f"{self.label} did not report {kind}.") from error
        if isinstance(result, BaseException):
            raise RuntimeError(f"{self.label} output failed: {result}") from result
        require(result.get("kind") == kind and (request is None or result.get("id") == request),
                f"{self.label}: expected {kind}/{request}, got {result}.")
        return result

    def send(self, op: str, keys: list[str] | None = None, **options) -> int:
        """Send one bounded command, retaining its exact request identifier for matching acknowledgments."""
        self.next_id += 1
        command = json.dumps({"id": self.next_id, "op": op, "keys": keys or [], **options}) + "\n"
        require(len(command) <= 65536, "Harness command exceeded its frame bound.")
        self.process.stdin.write(command)
        self.process.stdin.flush()
        return self.next_id

    def run(self, op: str, keys: list[str] | None = None, **options) -> dict:
        """Execute one ordinary command with ordered readiness and completion observations."""
        request = self.send(op, keys, **options)
        self.event("armed", request)
        self.event("started", request)
        return self.event("result", request)

    def kill_owned(self) -> None:
        """Terminate only this retained child handle, then bound pipe draining and process reaping."""
        if self.process.poll() is None:
            self.terminated_by_harness = True
            self.process.kill()
        self.process.wait(timeout=5)
        self._close_input()
        self._join()

    def close(self) -> None:
        """Require a clean acknowledged exit, preserving abnormal exit codes as acceptance failures."""
        request = self.send("exit")
        self.event("bye", request, timeout=5)
        self._close_input()
        require(self.process.wait(timeout=5) == 0, "Worker exited unsuccessfully.")
        self._join()

    def _join(self) -> None:
        """Wait briefly for owned stream readers after process exit."""
        for thread in self.threads:
            if thread.ident is not None:
                thread.join(timeout=3)
                require(not thread.is_alive(), "An owned output reader did not stop.")
        with self._error_lock:
            require(not self.stream_errors, f"{self.label} stream failure: {[str(error) for error in self.stream_errors]}")

    def _close_input(self) -> None:
        """Close only the owned input pipe, tolerating a child that already exited while a write failed."""
        if not self.process.stdin.closed:
            try:
                self.process.stdin.close()
            except BrokenPipeError:
                pass

    def receipt(self) -> dict:
        """Describe the actual owned PID and observed exit without querying other processes."""
        return {"label": self.label, "pid": self.process.pid, "exit_code": self.process.poll(),
                "terminated_by_harness": self.terminated_by_harness,
                "stream_errors": [str(error) for error in self.stream_errors]}
