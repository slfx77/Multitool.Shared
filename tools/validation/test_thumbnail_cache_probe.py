"""Test acceptance-oracle failures and owned process supervision; these are not production-cache acceptance."""
from __future__ import annotations

import hashlib
import importlib.util
import io
import json
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

from thumbnail_cache_probe_support import Worker, audit, expected_hits, key_for, pattern_for, shard_keys
import thumbnail_cache_probe_support as support


class AuditTests(unittest.TestCase):
    """Exercise the independent artifact oracle with deliberate, discriminating file-format faults."""

    def setUp(self) -> None:
        """Create a small owned cache-format fixture, without calling or copying the production cache algorithm."""
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.identity = shard_keys("audit-fixture", 1, 0)[0]
        self.expected = {self.identity: (8, 8)}
        (self.root / ".configuration").write_bytes(b"MTCFG001" + struct.pack("<qiii", 32768, 32, 16, 16 * 1024 * 1024))
        shard = self.root / "00"
        shard.mkdir()
        (shard / ".lease").touch()
        (shard / ".state").write_bytes(b"MTSTATE1" + bytes(range(16)) + b"\0")
        self.entry = shard / (key_for(self.identity) + ".thumb")
        header = b"MTCACHE1" + bytes.fromhex(key_for(self.identity)) + struct.pack("<ii", 8, 8)
        pixels = pattern_for(self.identity) * 8
        self.entry.write_bytes(header + hashlib.sha256(header + pixels).digest() + pixels)

    def test_known_entry_counts_its_real_file_bytes(self) -> None:
        """A valid independent fixture has one 336-byte entry and fixed configuration/state metadata."""
        result = audit(self.root, 32768, 32, self.expected)
        self.assertEqual([self.identity], result["identities"])
        self.assertEqual(336 + 28 + 25, result["logical_bytes"])

    def test_all_miss_reader_cannot_pass(self) -> None:
        """A process returning success with zero hits cannot satisfy a known surviving entry."""
        with self.assertRaisesRegex(RuntimeError, "Reader hits differ"):
            expected_hits({"status": "ok", "hits": []}, [self.identity])

    def test_duplicate_hit_cannot_inflate_success(self) -> None:
        """Duplicated identities cannot substitute for distinct verified reads."""
        with self.assertRaises(RuntimeError):
            expected_hits({"status": "ok", "hits": [self.identity, self.identity]}, [self.identity])

    def test_same_length_wrong_pixels_are_rejected(self) -> None:
        """A header-valid entry with a checksum recomputed for someone else's pixels still fails the source oracle."""
        original = self.entry.read_bytes()
        pixels = bytes(256)
        self.entry.write_bytes(original[:48] + hashlib.sha256(original[:48] + pixels).digest() + pixels)
        with self.assertRaisesRegex(RuntimeError, "pixels belong"):
            audit(self.root, 32768, 32, self.expected)

    def test_same_product_wrong_dimensions_are_rejected(self) -> None:
        """A different shape with the same pixel count and a recomputed checksum is not the expected image."""
        original = self.entry.read_bytes()
        header = original[:40] + struct.pack("<ii", 4, 16)
        self.entry.write_bytes(header + hashlib.sha256(header + original[80:]).digest() + original[80:])
        with self.assertRaisesRegex(RuntimeError, "dimensions differ"):
            audit(self.root, 32768, 32, self.expected)

    def test_pending_artifact_cannot_pass(self) -> None:
        """Recovery must remove a cache-owned partial publication, not merely leave valid entries readable."""
        (self.root / "00/.pending-00000000000000000000000000000001.tmp").write_bytes(b"partial")
        with self.assertRaisesRegex(RuntimeError, "temporary"):
            audit(self.root, 32768, 32, self.expected)

    def test_dirty_state_cannot_pass(self) -> None:
        """A successful request must leave a committed clean mutation marker."""
        (self.root / "00/.state").write_bytes(b"MTSTATE1" + bytes(range(16)) + b"\1")
        with self.assertRaisesRegex(RuntimeError, "dirty"):
            audit(self.root, 32768, 32, self.expected)

    def test_missing_state_cannot_pass(self) -> None:
        """A populated shard without a durable state token is not a completed mutation."""
        (self.root / "00/.state").unlink()
        with self.assertRaisesRegex(RuntimeError, "no committed"):
            audit(self.root, 32768, 32, self.expected)

    def test_off_record_passes_only_when_declared(self) -> None:
        """A canceled Off leaves survivors under an Off record; the oracle accepts that record only when told to expect it."""
        (self.root / ".configuration").write_bytes(b"MTCFG001" + struct.pack("<qiii", 0, 0, 16, 16 * 1024 * 1024))
        result = audit(self.root, 32768, 32, self.expected, recorded=(0, 0))
        self.assertEqual([self.identity], result["identities"])
        with self.assertRaisesRegex(RuntimeError, "Recorded cache defaults"):
            audit(self.root, 32768, 32, self.expected)

    def test_lowered_record_must_match_the_declared_limit(self) -> None:
        """A record left at the old limit after a lowering cannot pass for the lowered one."""
        with self.assertRaisesRegex(RuntimeError, "Recorded cache defaults"):
            audit(self.root, 1024 + 16 * 500, 16, self.expected)

    def test_wrong_embedded_key_cannot_pass(self) -> None:
        """A digest-bearing filename does not authorize a different embedded source identity."""
        original = bytearray(self.entry.read_bytes())
        original[8] ^= 1
        self.entry.write_bytes(original)
        with self.assertRaisesRegex(RuntimeError, "embedded identity"):
            audit(self.root, 32768, 32, self.expected)


class SupervisionTests(unittest.TestCase):
    """Run tiny owned Python children to test process supervision, never to simulate cache behavior."""

    def child(self, script: str) -> Worker:
        """Start only the requested temporary script and register unconditional owned-child cleanup."""
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        source = root / "owned.py"
        source.write_text(script, encoding="utf-8")
        child = Worker([sys.executable, str(source)], root, "owned")
        self.addCleanup(self.reap, child)
        return child

    def reap(self, child: Worker) -> None:
        """Reap the owned fixture, tolerating only a stream failure already retained for the test's assertions."""
        try:
            child.kill_owned()
        except RuntimeError:
            if child.process.poll() is None or not child.stream_errors:
                raise

    def test_missing_event_times_out_and_owned_child_is_reaped(self) -> None:
        """A live but silent child cannot block the harness indefinitely."""
        child = self.child("import sys\nprint('{\"kind\":\"ready\"}', flush=True)\nsys.stdin.read()\n")
        child.event("ready", timeout=3)
        with self.assertRaises(TimeoutError):
            child.event("result", timeout=0.05)
        child.kill_owned()
        self.assertIsNotNone(child.process.poll())
        self.assertTrue(child.terminated_by_harness)

    def test_nonzero_eof_cannot_pass_as_an_empty_read(self) -> None:
        """A failed process is distinguished from a successful cache miss."""
        child = self.child("import sys\nprint('{\"kind\":\"ready\"}', flush=True)\nsys.exit(7)\n")
        child.event("ready", timeout=3)
        with self.assertRaisesRegex(RuntimeError, "output failed"):
            child.event("result", timeout=3)
        child.process.wait(timeout=3)
        self.assertEqual(7, child.process.returncode)

    def test_stderr_overflow_after_bye_cannot_pass(self) -> None:
        """A zero-exit child cannot hide a late stream failure behind its acknowledged terminal event."""
        child = self.child(
            "import json,os,sys\nprint('{\"kind\":\"ready\"}', flush=True)\n"
            "request=json.loads(sys.stdin.readline())\nprint(json.dumps({'kind':'bye','id':request['id']}),flush=True)\n"
            "try:\n sys.stderr.write('x'*(1024*1024+1)); sys.stderr.flush()\n"
            "except BrokenPipeError:\n pass\n"
            "os._exit(0)\n")
        child.event("ready", timeout=3)
        with self.assertRaisesRegex(RuntimeError, "stream failure"):
            child.close()
        self.assertEqual(0, child.process.returncode)
        self.assertTrue(child.stream_errors)
        self.assertTrue(all(not thread.is_alive() for thread in child.threads))

    def test_reader_startup_failure_reaps_the_unregistered_child(self) -> None:
        """Thread startup failure cannot leak a child before the acceptance owner receives its Worker object."""
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "owned.py"
            source.write_text("import sys\nsys.stdin.read()\n", encoding="utf-8")
            created = []
            original = subprocess.Popen

            def capture(*args, **kwargs):
                """Retain exactly the child created by the constructor under test."""
                process = original(*args, **kwargs)
                created.append(process)
                return process

            with patch.object(support.subprocess, "Popen", side_effect=capture), \
                    patch.object(support.threading.Thread, "start", side_effect=RuntimeError("thread-start fixture")):
                with self.assertRaisesRegex(RuntimeError, "reader startup failed"):
                    Worker([sys.executable, str(source)], root, "startup")
            self.assertEqual(1, len(created))
            self.assertIsNotNone(created[0].poll())
            receipt = json.loads((root / "startup.startup-failure.json").read_text())
            self.assertEqual(created[0].pid, receipt["pid"])
            self.assertTrue(receipt["terminated_by_harness"])


class ReceiptTests(unittest.TestCase):
    """Ensure pre-launch failures still retain an explicit failed execution receipt."""

    def test_missing_binary_writes_failed_receipt(self) -> None:
        """An absent worker cannot disappear into an exception without an artifact explaining the failure."""
        spec = importlib.util.spec_from_file_location("cache_probe_runner", Path(__file__).with_name("run-thumbnail-cache-process-probes.py"))
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            with patch.object(sys, "argv", ["probe", "--worker", str(root / "missing.dll"),
                                           "--output", str(root / "output"), "--profile", "quick"]), patch("sys.stdout", io.StringIO()):
                self.assertEqual(1, module.main())
            receipt = json.loads((root / "output/acceptance.json").read_text())
            self.assertEqual("failed", receipt["status"])
            self.assertEqual("FileNotFoundError", receipt["failure"]["type"])


if __name__ == "__main__":
    unittest.main()
