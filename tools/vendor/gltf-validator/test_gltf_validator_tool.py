"""Exercise the glTF Validator restore, locate and verify tool without network access or the real per-user cache."""
from __future__ import annotations

import contextlib
import hashlib
import importlib.util
import io
import json
import os
import signal
import stat
import sys
import tarfile
import tempfile
import time
import unittest
import warnings
import zipfile
from pathlib import Path
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location("gltf_validator_tool", Path(__file__).with_name("gltf_validator_tool.py"))
tool = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = tool
SPEC.loader.exec_module(tool)

VERSION = "9.8.7-test"
WINDOWS_FILES = {"gltf_validator.exe": b"MZ synthetic windows validator\n" * 7, "LICENSE": b"synthetic license\n",
                 "NOTICES": b"synthetic notices\n", "docs/config-example.yaml": b"max-issues: 1\n"}
UNIX_FILES = {"gltf_validator": b"\x7fELF synthetic unix validator\n" * 5, "LICENSE": b"synthetic license\n",
              "NOTICES": b"synthetic notices\n", "docs/validation.schema.json": b"{}\n"}
BANNER = f"glTF 2.0 Validator, version {VERSION}\n"


def sha256(data: bytes) -> str:
    """Return a lowercase SHA-256 digest."""
    return hashlib.sha256(data).hexdigest()


def zip_archive(entries) -> bytes:
    """Build a zip from (name, bytes-or-None-for-a-directory) pairs, keeping names verbatim."""
    buffer = io.BytesIO()
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as archive:
            for name, data in entries:
                info = zipfile.ZipInfo("placeholder")
                info.filename = name
                info.orig_filename = name
                info.external_attr = ((stat.S_IFDIR | 0o755) if data is None else (stat.S_IFREG | 0o644)) << 16
                archive.writestr(info, b"" if data is None else data)
    return buffer.getvalue()


def tar_archive(entries) -> bytes:
    """Build a tar.xz from (name, bytes, kind) triples where kind is file, dir or symlink."""
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w:xz") as archive:
        for name, data, kind in entries:
            info = tarfile.TarInfo(name)
            if kind == "dir":
                info.type, info.mode = tarfile.DIRTYPE, 0o755
                archive.addfile(info)
            elif kind == "symlink":
                info.type, info.linkname = tarfile.SYMTYPE, "/etc/passwd"
                archive.addfile(info)
            else:
                info.size, info.mode = len(data), 0o755 if name == "gltf_validator" else 0o644
                archive.addfile(info, io.BytesIO(data))
    return buffer.getvalue()


def members(files: dict[str, bytes], executable: str) -> dict:
    """Return a pin member table for a set of files."""
    return {path: {"bytes": len(data), "sha256": sha256(data), "executable": path == executable}
            for path, data in files.items()}


def platform_entry(archive_name: str, archive: bytes, files: dict[str, bytes], executable: str) -> dict:
    """Return one pin platform entry whose archive digest matches the supplied bytes."""
    return {"archive": archive_name, "url": f"https://github.com/example/tool/releases/download/{VERSION}/{archive_name}",
            "bytes": len(archive), "sha256": sha256(archive), "members": members(files, executable)}


def good_zip() -> bytes:
    """Return a well-formed Windows archive with a directory entry, like upstream's."""
    return zip_archive([("docs/", None), *WINDOWS_FILES.items()])


def good_tar() -> bytes:
    """Return a well-formed Unix archive with a directory entry, like upstream's."""
    return tar_archive([("gltf_validator", UNIX_FILES["gltf_validator"], "file"), ("LICENSE", UNIX_FILES["LICENSE"], "file"),
                        ("NOTICES", UNIX_FILES["NOTICES"], "file"), ("docs", b"", "dir"),
                        ("docs/validation.schema.json", UNIX_FILES["docs/validation.schema.json"], "file")])


def make_pin(zip_bytes: bytes | None = None, tar_bytes: bytes | None = None):
    """Return a synthetic pin for win-x64 (zip), linux-x64 and osx-x64 (tar.xz)."""
    zip_bytes = good_zip() if zip_bytes is None else zip_bytes
    tar_bytes = good_tar() if tar_bytes is None else tar_bytes
    document = {"schemaVersion": 1, "tool": "gltf-validator", "version": VERSION, "tag": VERSION,
                "commit": "0" * 40, "platforms": {
                    "win-x64": platform_entry("validator-win64.zip", zip_bytes, WINDOWS_FILES, "gltf_validator.exe"),
                    "linux-x64": platform_entry("validator-linux64.tar.xz", tar_bytes, UNIX_FILES, "gltf_validator"),
                    "osx-x64": platform_entry("validator-macos64.tar.xz", tar_bytes, UNIX_FILES, "gltf_validator")}}
    return tool.parse_pin(document)


class FakeResponse(io.BytesIO):
    """A downloaded body that reports its final URL."""

    def __init__(self, data: bytes, url: str) -> None:
        """Retain the body and the URL urllib would report after redirects."""
        super().__init__(data)
        self._url = url

    def geturl(self) -> str:
        """Return the final URL."""
        return self._url


class ToolTestCase(unittest.TestCase):
    """Isolate every test in a temporary tree, forbid the real cache and forbid the network."""

    def setUp(self) -> None:
        """Create the temporary tree and install the guards."""
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.cache = self.root / "cache"
        self.pin = make_pin()
        self.network_calls = []
        guards = [patch.object(tool, "default_tool_cache_directory", side_effect=AssertionError("real cache used")),
                  patch.object(tool, "_open_url", side_effect=self.refuse_network)]
        for guard in guards:
            guard.start()
            self.addCleanup(guard.stop)
        tool.clear_probe_cache()
        self.addCleanup(tool.clear_probe_cache)

    def refuse_network(self, request, timeout):
        """Record and refuse any attempted download."""
        self.network_calls.append(request.full_url)
        raise AssertionError("network access attempted")

    def write(self, name: str, data: bytes) -> Path:
        """Write bytes to a file under the temporary tree."""
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return path

    def restore_windows(self, **options):
        """Restore the synthetic win-x64 payload from its archive."""
        archive = self.write("validator-win64.zip", good_zip())
        return tool.restore(self.pin, "win-x64", archive=archive, cache_root=self.cache, **options)

    def paths(self, rid: str = "win-x64"):
        """Return the synthetic layout under the temporary cache root."""
        return tool.layout(self.pin, rid, self.cache)

    def assert_nothing_left(self) -> None:
        """Assert a refused restore left no directory, staging tree, payload or receipt behind."""
        leftovers = sorted(str(path) for path in self.cache.rglob("*")) if self.cache.exists() else []
        self.assertFalse(self.cache.exists(), leftovers)


class RestoreTests(ToolTestCase):
    """Restoration from an archive, an adopted directory, the archive cache and a (faked) download."""

    def test_zip_restore_writes_payload_and_receipt_beside_the_rid_directory(self):
        result = self.restore_windows()
        paths = self.paths()
        self.assertEqual((result.action, result.source), ("restored", "archive"))
        self.assertEqual(result.payload, self.cache / "gltf-validator" / VERSION / "win-x64")
        for name, data in WINDOWS_FILES.items():
            self.assertEqual(result.payload.joinpath(*name.split("/")).read_bytes(), data)
        self.assertEqual(result.receipt, self.cache / "gltf-validator" / VERSION / "win-x64.restore-receipt.json")
        self.assertEqual(result.receipt.parent, result.payload.parent)
        self.assertFalse(any(path.name.endswith(".json") for path in result.payload.rglob("*")))
        receipt = json.loads(result.receipt.read_text(encoding="utf-8"))
        self.assertEqual((receipt["source"], receipt["platform"], receipt["version"]), ("archive", "win-x64", VERSION))
        self.assertEqual(receipt["members"], {name: sha256(data) for name, data in WINDOWS_FILES.items()})
        self.assertEqual(receipt["archiveSha256"], self.pin.platforms["win-x64"].sha256)
        self.assertEqual(paths.archive.read_bytes(), good_zip())
        self.assertEqual(sorted(path.name for path in paths.version_directory.iterdir()),
                         ["win-x64", "win-x64.restore-receipt.json"])
        self.assertTrue(tool.verify(self.pin, "win-x64", cache_root=self.cache).ok)
        self.assertEqual(self.network_calls, [])

    def test_tar_xz_restore_sets_the_unix_executable_bit(self):
        archive = self.write("validator-linux64.tar.xz", good_tar())
        result = tool.restore(self.pin, "linux-x64", archive=archive, cache_root=self.cache)
        executable = result.payload / "gltf_validator"
        self.assertEqual(executable.read_bytes(), UNIX_FILES["gltf_validator"])
        if os.name == "posix":
            self.assertEqual(stat.S_IMODE(executable.stat().st_mode), 0o755)
        self.assertTrue(tool.verify(self.pin, "linux-x64", cache_root=self.cache).ok)

    def test_tampered_archive_is_refused_before_extraction_leaving_nothing(self):
        original = good_zip()
        flipped = bytearray(original)
        flipped[len(flipped) // 2] ^= 0x01
        for label, data in (("flipped byte", bytes(flipped)), ("appended byte", original + b"\0"),
                            ("truncated", original[:-1])):
            with self.subTest(label), patch.object(tool, "_extract_zip", side_effect=AssertionError("extracted")):
                archive = self.write(f"{label}.zip", data)
                with self.assertRaises(tool.IntegrityError):
                    tool.restore(self.pin, "win-x64", archive=archive, cache_root=self.cache)
                self.assert_nothing_left()

    def test_unsafe_extra_missing_and_mismatched_zip_members_are_refused(self):
        good = list(WINDOWS_FILES.items())
        cases = {
            "parent traversal": [*good, ("../escape.txt", b"x")],
            "nested traversal": [*good, ("docs/../../escape.txt", b"x")],
            "absolute path": [*good, ("/escape.txt", b"x")],
            "drive path": [*good, ("C:/escape.txt", b"x")],
            "backslash path": [*good, ("docs\\escape.txt", b"x")],
            "extra member": [*good, ("README.md", b"readme")],
            "unpinned directory": [*good, ("extra/", None)],
            "missing member": good[1:],
            "duplicate member": [*good, ("LICENSE", WINDOWS_FILES["LICENSE"])],
            "wrong content": [(name, data[:-1] + b"!" if name == "NOTICES" else data) for name, data in good],
            "wrong size": [(name, data + b"!" if name == "NOTICES" else data) for name, data in good],
        }
        for label, entries in cases.items():
            with self.subTest(label):
                data = zip_archive(entries)
                pin = make_pin(zip_bytes=data)
                archive = self.write(f"{label}.zip", data)
                with self.assertRaises(tool.IntegrityError):
                    tool.restore(pin, "win-x64", archive=archive, cache_root=self.cache)
                self.assert_nothing_left()
                self.assertFalse((self.root / "escape.txt").exists())

    def test_unsafe_extra_and_missing_tar_members_are_refused(self):
        good = [(name, data, "file") for name, data in UNIX_FILES.items()]
        cases = {
            "parent traversal": [*good, ("../escape.txt", b"x", "file")],
            "absolute path": [*good, ("/tmp/escape.txt", b"x", "file")],
            "symbolic link": [*good, ("link", b"", "symlink")],
            "linked member": [entry for entry in good if entry[0] != "LICENSE"] + [("LICENSE", b"", "symlink")],
            "extra member": [*good, ("README.md", b"readme", "file")],
            "missing member": good[1:],
        }
        for label, entries in cases.items():
            with self.subTest(label):
                data = tar_archive(entries)
                pin = make_pin(tar_bytes=data)
                archive = self.write(f"{label}.tar.xz", data)
                with self.assertRaises(tool.IntegrityError):
                    tool.restore(pin, "linux-x64", archive=archive, cache_root=self.cache)
                self.assert_nothing_left()
                self.assertFalse((self.root / "escape.txt").exists())

    def test_adopt_ignores_a_readme_and_copies_exactly_the_verified_members(self):
        source = self.root / "legacy"
        for name, data in WINDOWS_FILES.items():
            self.write(f"legacy/{name}", data)
        self.write("legacy/README.md", b"tracked acquisition record\n")
        self.write("legacy/notes/extra.txt", b"not a member\n")
        result = tool.restore(self.pin, "win-x64", adopt=source, cache_root=self.cache)
        self.assertEqual((result.action, result.source), ("restored", "adopt"))
        self.assertEqual(result.ignored, ("README.md", "notes/"))
        self.assertFalse((result.payload / "README.md").exists())
        self.assertFalse((result.payload / "notes").exists())
        self.assertTrue(tool.verify(self.pin, "win-x64", cache_root=self.cache).ok)
        receipt = json.loads(result.receipt.read_text(encoding="utf-8"))
        self.assertEqual((receipt["source"], receipt["ignored"], receipt["archiveSha256"]),
                         ("adopt", ["README.md", "notes/"], None))
        self.assertFalse(self.paths().archive.exists())
        self.assertTrue((source / "README.md").exists())

    def test_adopt_refuses_a_modified_or_missing_member(self):
        for label in ("modified", "missing"):
            with self.subTest(label):
                source = self.root / f"adopt-{label}"
                for name, data in WINDOWS_FILES.items():
                    if label == "missing" and name == "NOTICES":
                        continue
                    self.write(f"adopt-{label}/{name}", data[:-1] + b"?" if name == "LICENSE" and label == "modified"
                               else data)
                with self.assertRaises(tool.IntegrityError):
                    tool.restore(self.pin, "win-x64", adopt=source, cache_root=self.cache)
                self.assert_nothing_left()

    def test_a_verified_payload_is_left_unchanged(self):
        first = self.restore_windows()
        executable = first.payload / "gltf_validator.exe"
        before = (executable.stat().st_mtime_ns, first.receipt.read_bytes())
        second = tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache)
        self.assertEqual((second.action, second.source), ("unchanged", "existing"))
        self.assertEqual((executable.stat().st_mtime_ns, first.receipt.read_bytes()), before)

    def test_a_corrupted_payload_is_replaced_from_the_cached_archive(self):
        first = self.restore_windows()
        notices = first.payload / "NOTICES"
        notices.write_bytes(b"X" + notices.read_bytes()[1:])
        (first.payload / "stray.txt").write_bytes(b"stray")
        self.assertFalse(tool.verify(self.pin, "win-x64", cache_root=self.cache).ok)
        second = tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache)
        self.assertEqual((second.action, second.source), ("replaced", "cache"))
        self.assertTrue(tool.verify(self.pin, "win-x64", cache_root=self.cache).ok)
        self.assertEqual(sorted(path.name for path in self.paths().version_directory.iterdir()),
                         ["win-x64", "win-x64.restore-receipt.json"])
        self.assertEqual(self.network_calls, [])

    @unittest.skipUnless(sys.platform == "win32", "only Windows refuses to move a directory holding an open file")
    def test_a_held_invalid_payload_is_reported_and_kept(self):
        payload = self.restore_windows().payload
        notices = payload / "NOTICES"
        notices.write_bytes(b"X" + notices.read_bytes()[1:])
        with open(payload / "gltf_validator.exe", "rb"):
            with self.assertRaises(tool.ToolError) as raised:
                tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache)
        self.assertIn("A running gltf_validator may hold it open", str(raised.exception))
        self.assertEqual(sorted(path.name for path in self.paths().version_directory.iterdir()),
                         ["win-x64", "win-x64.restore-receipt.json"])
        self.assertEqual(tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache).action, "replaced")

    def test_offline_restore_without_an_archive_fails_without_network(self):
        with self.assertRaises(tool.ToolError):
            tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache)
        self.assertEqual(self.network_calls, [])
        self.assert_nothing_left()

    def test_offline_restore_refuses_a_corrupt_cached_archive(self):
        cached = self.paths().archive
        cached.parent.mkdir(parents=True)
        cached.write_bytes(good_zip()[:-1] + b"?")
        with self.assertRaises(tool.ToolError):
            tool.restore(self.pin, "win-x64", offline=True, cache_root=self.cache)
        self.assertEqual(self.network_calls, [])
        self.assertFalse(self.paths().payload.exists())

    def test_downloads_are_verified_before_use_and_then_cached(self):
        platform = self.pin.platforms["win-x64"]
        responses = {"good": FakeResponse(good_zip(), platform.url),
                     "tampered": FakeResponse(good_zip()[:-1] + b"?", platform.url),
                     "insecure redirect": FakeResponse(good_zip(), "http://example.invalid/validator.zip")}
        for label in ("tampered", "insecure redirect", "good"):
            with self.subTest(label), patch.object(tool, "_open_url", return_value=responses[label]):
                if label != "good":
                    with self.assertRaises(tool.IntegrityError):
                        tool.restore(self.pin, "win-x64", cache_root=self.cache)
                    self.assert_nothing_left()
                    continue
                result = tool.restore(self.pin, "win-x64", cache_root=self.cache)
                self.assertEqual((result.action, result.source), ("restored", "download"))
                self.assertEqual(self.paths().archive.read_bytes(), good_zip())

    def test_competing_sources_and_work_tree_destinations_are_refused(self):
        with self.assertRaises(tool.ToolError):
            tool.restore(self.pin, "win-x64", archive=self.root / "a.zip", adopt=self.root, cache_root=self.cache)
        script_directory = Path(tool.__file__).resolve().parent
        if not tool._enclosing_work_trees(script_directory):
            self.skipTest("the tool is not inside a Git work tree")
        inside = script_directory / "must-not-be-created"
        with self.assertRaises(tool.ToolError):
            tool.restore(self.pin, "win-x64", archive=self.write("w.zip", good_zip()), cache_root=inside)
        self.assertFalse(inside.exists())

    def test_command_line_failures_return_one_without_network(self):
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()) as errors:
            self.assertEqual(tool.main(["restore", "--offline", "--platform", "linux-x64",
                                        "--cache-root", str(self.cache)]), 1)
        self.assertIn("--offline forbids a download", errors.getvalue())
        with contextlib.redirect_stdout(io.StringIO()) as output:
            self.assertEqual(tool.main(["verify", "--platform", "win-x64", "--cache-root", str(self.cache)]), 1)
        self.assertIn("payload directory is missing", output.getvalue())
        self.assertEqual(self.network_calls, [])
        self.assert_nothing_left()


class VerifyTests(ToolTestCase):
    """Re-hashing detects any difference from the pin."""

    def test_verify_detects_a_flipped_byte_an_extra_file_and_a_missing_member(self):
        payload = self.restore_windows().payload
        schema = payload / "docs" / "config-example.yaml"
        data = bytearray(schema.read_bytes())
        data[0] ^= 0x20
        schema.write_bytes(bytes(data))
        problems = tool.verify(self.pin, "win-x64", cache_root=self.cache).problems
        self.assertEqual(problems, (f"SHA-256 mismatch: docs/config-example.yaml is {sha256(bytes(data))}, "
                                    f"pinned {sha256(WINDOWS_FILES['docs/config-example.yaml'])}",))
        (payload / "README.md").write_bytes(b"not a member")
        (payload / "LICENSE").unlink()
        problems = tool.verify(self.pin, "win-x64", cache_root=self.cache).problems
        self.assertIn("unexpected file: README.md", problems)
        self.assertIn("missing member: LICENSE", problems)


class LocateTests(ToolTestCase):
    """The search order and statuses shared with the C# locator."""

    def setUp(self) -> None:
        """Create fake validators, a PATH directory and an empty environment."""
        super().setUp()
        self.environment: dict[str, str] = {}
        self.banners: dict[str, tuple[str, str]] = {}
        self.probes: list[str] = []
        self.explicit = self.fake("explicit/validator")
        self.first = self.fake("first/validator")
        self.second = self.fake("second/validator")
        self.legacy = self.fake("legacy/validator")
        executable_name = "gltf_validator.exe" if sys.platform == "win32" else "gltf_validator"
        self.on_path = self.fake(f"on-path/{executable_name}")
        self.path_variable = os.pathsep.join([str(self.root / "empty"), str(self.on_path.parent)])

    def fake(self, name: str, stderr: str = BANNER, stdout: str = "") -> Path:
        """Create a fake validator file and register the banner the injected probe reports for it."""
        path = self.write(name, b"fake validator " + name.encode("ascii"))
        self.banners[str(path)] = (stdout, stderr)
        return path

    def run_probe(self, path: str, timeout: float):
        """Report the registered banner for a fake validator, as `--version` would."""
        self.probes.append(path)
        return self.banners[path]

    def locate(self, **options):
        """Run a lookup with every seam pointed at the temporary tree."""
        options.setdefault("read_environment", self.environment.get)
        options.setdefault("path_variable", self.path_variable)
        options.setdefault("rid", "win-x64")
        return tool.locate(pin=self.pin, cache_root=self.cache, run_probe=self.run_probe, **options)

    def assert_found(self, lookup, source: str, path: Path) -> None:
        """Assert a successful lookup from one source at one path."""
        self.assertEqual(lookup.status, tool.STATUS_FOUND, lookup)
        self.assertEqual((lookup.location.source, lookup.location.executable_path), (source, str(path)))

    def test_explicit_beats_environment_and_the_first_environment_name_beats_the_second(self):
        self.environment.update(FIRST=str(self.first), SECOND=str(self.second))
        self.assert_found(self.locate(explicit_path=str(self.explicit), environment_variables=("FIRST",)),
                          tool.SOURCE_EXPLICIT, self.explicit)
        self.assert_found(self.locate(environment_variables=("FIRST", "SECOND")), tool.SOURCE_ENVIRONMENT, self.first)
        self.assert_found(self.locate(environment_variables=("SECOND", "FIRST")), tool.SOURCE_ENVIRONMENT, self.second)
        self.environment["FIRST"] = "   "
        lookup = self.locate(environment_variables=("FIRST", "SECOND"))
        self.assert_found(lookup, tool.SOURCE_ENVIRONMENT, self.second)
        self.assertIn("Environment FIRST: unset", lookup.probed)

    def test_environment_beats_the_payload_and_the_payload_beats_legacy(self):
        self.restore_windows()
        self.environment["OVERRIDE"] = str(self.first)
        self.assert_found(self.locate(environment_variables=("OVERRIDE",), legacy_candidates=[str(self.legacy)]),
                          tool.SOURCE_ENVIRONMENT, self.first)
        self.probes.clear()
        lookup = self.locate(environment_variables=("UNSET",), legacy_candidates=[str(self.legacy)])
        self.assert_found(lookup, tool.SOURCE_USER_PAYLOAD, self.paths().executable)
        self.assertEqual((lookup.location.version, lookup.location.matches_pin, lookup.location.sha256),
                         (VERSION, True, sha256(WINDOWS_FILES["gltf_validator.exe"])))
        self.assertEqual(self.probes, [])

    def test_invalid_overrides_do_not_fall_through(self):
        self.restore_windows()
        for label, value in (("relative", "validator.exe"), ("missing", str(self.root / "absent" / "validator")),
                             ("directory", str(self.root))):
            with self.subTest(label):
                self.environment["OVERRIDE"] = value
                lookup = self.locate(environment_variables=("OVERRIDE",), legacy_candidates=[str(self.legacy)])
                self.assertEqual(lookup.status, tool.STATUS_OVERRIDE_INVALID)
                self.assertIsNone(lookup.location)
        lookup = self.locate(explicit_path="relative/validator")
        self.assertEqual(lookup.status, tool.STATUS_OVERRIDE_INVALID)
        self.assertEqual(self.probes, [])

    def test_an_invalid_payload_does_not_fall_through(self):
        payload = self.restore_windows().payload
        executable = payload / "gltf_validator.exe"
        executable.write_bytes(b"Z" + executable.read_bytes()[1:])
        lookup = self.locate(legacy_candidates=[str(self.legacy)])
        self.assertEqual(lookup.status, tool.STATUS_PAYLOAD_INVALID)
        self.assertIn(tool.RESTORE_COMMAND, lookup.problem)
        executable.unlink()
        self.assertEqual(self.locate(legacy_candidates=[str(self.legacy)]).status, tool.STATUS_PAYLOAD_INVALID)
        self.assertEqual(self.probes, [])

    def test_an_absent_payload_continues_to_legacy_and_legacy_beats_path(self):
        lookup = self.locate(legacy_candidates=["relative/validator", str(self.root / "gone"), str(self.legacy)])
        self.assert_found(lookup, tool.SOURCE_LEGACY, self.legacy)
        self.assertIn(f"UserPayload {self.paths().payload}: absent", lookup.probed)
        self.assertIn("Legacy relative/validator: not fully qualified", lookup.probed)
        self.assertIn(f"Legacy {self.root / 'gone'}: missing", lookup.probed)
        self.assertEqual(self.probes, [str(self.legacy)])

    def test_path_is_searched_last_and_can_be_disabled(self):
        self.assert_found(self.locate(), tool.SOURCE_SEARCH_PATH, self.on_path)
        lookup = self.locate(search_path=False)
        self.assertEqual(lookup.status, tool.STATUS_NOT_FOUND)
        self.assertIn(tool.RESTORE_COMMAND, lookup.problem)
        self.assertEqual(lookup.probed[:2], (f"Environment {tool.DEFAULT_ENVIRONMENT_VARIABLE}: unset",
                                             f"UserPayload {self.paths().payload}: absent"))

    def test_not_found_lists_every_probe_and_the_restore_command(self):
        lookup = self.locate(path_variable=str(self.root / "empty"), legacy_candidates=[str(self.root / "gone")])
        self.assertEqual(lookup.status, tool.STATUS_NOT_FOUND)
        self.assertIsNone(lookup.location)
        self.assertIn(tool.RESTORE_COMMAND, lookup.problem)
        self.assertEqual(len(lookup.probed), 4)
        self.assertTrue(lookup.probed[-1].startswith("SearchPath "))

    def test_version_mismatch_and_probe_failures(self):
        self.banners[str(self.first)] = ("", "glTF 2.0 Validator, version 1.0.0\n")
        self.banners[str(self.second)] = ("usage: something else\n", "")
        self.environment.update(FIRST=str(self.first), SECOND=str(self.second))
        mismatch = self.locate(environment_variables=("FIRST",))
        self.assertEqual((mismatch.status, mismatch.location.version, mismatch.location.matches_pin),
                         (tool.STATUS_VERSION_MISMATCH, "1.0.0", False))
        tolerated = self.locate(environment_variables=("FIRST",), require_pinned_version=False)
        self.assertEqual((tolerated.status, tolerated.location.matches_pin), (tool.STATUS_FOUND, False))
        self.assertEqual(self.locate(environment_variables=("SECOND",)).status, tool.STATUS_PROBE_FAILED)

        def failing_probe(path, timeout):
            raise tool.ProbeFailure("did not exit within 10 s")

        lookup = tool.locate(pin=self.pin, cache_root=self.cache, rid="win-x64", run_probe=failing_probe,
                             read_environment=self.environment.get, environment_variables=("FIRST",))
        self.assertEqual(lookup.status, tool.STATUS_PROBE_FAILED)

    def test_a_banner_on_stdout_is_accepted(self):
        self.banners[str(self.first)] = (BANNER, "")
        self.environment["FIRST"] = str(self.first)
        self.assert_found(self.locate(environment_variables=("FIRST",)), tool.SOURCE_ENVIRONMENT, self.first)

    def test_an_unsupported_platform_still_honors_overrides_and_legacy_but_not_path(self):
        lookup = self.locate(rid=None)
        self.assertEqual(lookup.status, tool.STATUS_UNSUPPORTED_PLATFORM)
        self.assertEqual(self.probes, [])
        self.assert_found(self.locate(rid=None, legacy_candidates=[str(self.legacy)]), tool.SOURCE_LEGACY, self.legacy)
        self.environment["FIRST"] = str(self.first)
        self.assert_found(self.locate(rid=None, environment_variables=("FIRST",)), tool.SOURCE_ENVIRONMENT, self.first)

    def test_the_default_probe_runs_the_process_reads_stderr_and_ignores_the_exit_code(self):
        if sys.platform == "win32":
            script = self.write("process/fake.cmd", b"@>&2 echo glTF 2.0 Validator, version 9.9.9\r\n@exit /b 1\r\n")
        else:
            script = self.write("process/fake", b"#!/bin/sh\necho 'glTF 2.0 Validator, version 9.9.9' >&2\nexit 1\n")
            script.chmod(0o755)
        stdout, stderr = tool.run_version_probe(str(script), 30)
        self.assertEqual(tool.parse_version_banner(stderr, stdout), "9.9.9")
        lookup = tool.locate(pin=self.pin, explicit_path=str(script), cache_root=self.cache, rid="win-x64")
        self.assertEqual((lookup.status, lookup.location.version), (tool.STATUS_VERSION_MISMATCH, "9.9.9"))

    def test_json_rendering_uses_the_csharp_names(self):
        self.environment["FIRST"] = str(self.first)
        document = self.locate(environment_variables=("FIRST",)).to_json_dict()
        self.assertEqual(sorted(document), ["location", "probed", "problem", "status"])
        self.assertEqual(sorted(document["location"]), ["executablePath", "matchesPin", "sha256", "source", "version"])


def process_is_running(pid: int) -> bool:
    """Whether a process is still running; an exited POSIX process awaiting its reaper counts as ended."""
    if sys.platform == "win32":
        import ctypes
        from ctypes import wintypes
        kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel32.OpenProcess.restype = wintypes.HANDLE
        kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        kernel32.WaitForSingleObject.restype = wintypes.DWORD
        kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
        kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
        synchronize, wait_timeout = 0x00100000, 0x00000102
        handle = kernel32.OpenProcess(synchronize, False, pid)
        if not handle:
            return False
        try:
            return kernel32.WaitForSingleObject(handle, 0) == wait_timeout
        finally:
            kernel32.CloseHandle(handle)
    status = Path(f"/proc/{pid}/stat")
    if status.parent.parent.is_dir() and Path("/proc/self").exists():
        try:
            return status.read_text(encoding="ascii").rsplit(")", 1)[1].split()[0] != "Z"
        except FileNotFoundError:
            return False
    try:
        os.kill(pid, 0)
    except ProcessLookupError:
        return False
    return True


def sleeper_source(pid_file: Path) -> str:
    """A child program that publishes its PID atomically and then holds its inherited pipes for a minute."""
    return ("import os, pathlib, time\n"
            f"target = pathlib.Path({str(pid_file)!r})\n"
            "staging = target.with_suffix('.tmp')\n"
            "staging.write_text(str(os.getpid()))\n"
            "os.replace(staging, target)\n"
            "time.sleep(60)\n")


class VersionProbeProcessTests(ToolTestCase):
    """Run the real probe against fake validators that start a Python child, so the probe owns a grandchild."""

    def fake_validator(self, name: str, child_source: str, *, background: bool = False) -> Path:
        """Write a fake validator that runs child_source in a child interpreter and waits for it unless background."""
        child = self.write(f"process/{name}.py", child_source.encode("utf-8"))
        python = sys.executable
        if sys.platform == "win32":
            launch = f'@start "" /b "{python}" "{child}"' if background else f'@"{python}" "{child}"'
            if not launch.isascii():
                self.skipTest("the batch-file fake needs ASCII interpreter and temporary paths")
            return self.write(f"process/{name}.cmd", f"{launch}\r\n@exit /b 1\r\n".encode("ascii"))
        suffix = " &" if background else ""
        script = self.write(f"process/{name}", f'#!/bin/sh\n"{python}" "{child}"{suffix}\nexit 1\n'.encode("utf-8"))
        script.chmod(0o755)
        return script

    def kill_unless_seen_ended(self, pid_file: Path, seen_ended: list[bool]) -> None:
        """Cleanup: end a grandchild this test did not already see end, so a failed test leaves nothing running.

        A PID already seen ended is never signalled, because it may since belong to an unrelated process.
        """
        if seen_ended or not pid_file.exists():
            return
        pid = int(pid_file.read_text())
        if process_is_running(pid):
            with contextlib.suppress(OSError):
                os.kill(pid, getattr(signal, "SIGKILL", signal.SIGTERM))

    def assert_retired(self, pid_file: Path, seen_ended: list[bool]) -> None:
        """Assert the grandchild published its PID and stopped running within five seconds."""
        self.assertTrue(pid_file.exists(), "the grandchild never started")
        pid = int(pid_file.read_text())
        end = time.monotonic() + 5
        while process_is_running(pid) and time.monotonic() < end:
            time.sleep(0.05)
        running = process_is_running(pid)
        if not running:
            seen_ended.append(True)
        self.assertFalse(running, "the probe left a process it started running")

    def assert_times_out_and_retires(self, name: str, *, background: bool) -> None:
        """A grandchild holding both pipes for 60 s is retired at a 3 s deadline, well before it would exit."""
        if os.name == "posix" and not tool._WAIT_WITHOUT_REAPING:
            self.skipTest("this platform has no way to observe an exit without reaping, so only the leader is killed")
        pid_file = self.root / "process" / f"{name}.pid"
        validator = self.fake_validator(name, sleeper_source(pid_file), background=background)
        seen_ended: list[bool] = []
        self.addCleanup(self.kill_unless_seen_ended, pid_file, seen_ended)
        started = time.monotonic()
        with self.assertRaises(tool.ProbeFailure) as raised:
            tool.run_version_probe(str(validator), 3)
        elapsed = time.monotonic() - started
        self.assertEqual(str(raised.exception), "did not exit within 3 s")
        # Waiting on the pipes instead of retiring the holder would take the grandchild's full 60 s.
        self.assertLess(elapsed, 3 + tool.PROBE_CLEANUP_GRACE + 5)
        self.assert_retired(pid_file, seen_ended)

    def test_a_deadline_retires_the_probe_and_the_process_it_is_waiting_for(self):
        self.assert_times_out_and_retires("waited", background=False)

    def test_a_deadline_retires_a_descendant_that_outlived_the_probe_while_holding_its_pipes(self):
        self.assert_times_out_and_retires("orphaned", background=True)

    def test_stdout_up_to_the_limit_is_captured(self):
        limit = tool.MAXIMUM_PROBE_STDOUT_BYTES
        validator = self.fake_validator("stdout-limit", f"import sys\nsys.stdout.buffer.write(b'v' * {limit})\n")
        stdout, _ = tool.run_version_probe(str(validator), 30)
        self.assertEqual(stdout, "v" * limit)

    def test_one_byte_of_stdout_past_the_limit_fails_the_probe(self):
        limit = tool.MAXIMUM_PROBE_STDOUT_BYTES
        validator = self.fake_validator("stdout-over", f"import sys\nsys.stdout.buffer.write(b'v' * {limit + 1})\n")
        with self.assertRaises(tool.ProbeFailure) as raised:
            tool.run_version_probe(str(validator), 30)
        self.assertEqual(str(raised.exception), f"printed more than {limit} bytes to stdout")

    def test_stderr_keeps_a_bounded_prefix_and_suffix_and_the_banner_still_parses(self):
        banner = b"glTF 2.0 Validator, version 9.9.9\n"
        filler = 3 * 1024 * 1024
        source = f"import sys\nsys.stderr.buffer.write({banner!r} + b'e' * {filler} + b'TAIL')\n"
        validator = self.fake_validator("stderr-bounded", source)
        stdout, stderr = tool.run_version_probe(str(validator), 30)
        half = tool.MAXIMUM_RETAINED_STDERR_BYTES // 2
        omitted = len(banner) + filler + 4 - 2 * half
        expected = (banner.decode("ascii") + "e" * (half - len(banner))
                    + f"\n[stderr truncated; {omitted} bytes omitted]\n" + "e" * (half - 4) + "TAIL")
        self.assertEqual(stderr, expected)
        self.assertEqual(tool.parse_version_banner(stderr, stdout), "9.9.9")

    def test_a_missing_executable_cannot_start(self):
        with self.assertRaises(tool.ProbeFailure) as raised:
            tool.run_version_probe(str(self.root / "missing" / "gltf_validator.exe"), 5)
        self.assertTrue(str(raised.exception).startswith("could not start: "), raised.exception)

    def test_the_diagnostic_buffer_keeps_its_halves_and_counts_what_it_drops(self):
        dropped = tool._DiagnosticBuffer(8)
        for piece in (b"ab", b"cdef", b"ghijk"):
            dropped.append(piece)
        self.assertEqual(dropped.text(), "abcd\n[stderr truncated; 3 bytes omitted]\nhijk")
        kept = tool._DiagnosticBuffer(8)
        kept.append(b"abcdef")
        self.assertEqual(kept.text(), "abcdef")


class CacheLocationTests(unittest.TestCase):
    """The Python cache path mirrors ApplicationCacheLocation on every platform."""

    def test_identifier_validation_matches_the_csharp_rules(self):
        for valid in ("Multitool", "tool-cache", "a", "x_", "9lives", "COM0", "LPT", "COM10", "CONSOLE", "A" * 64):
            tool.validate_application_id(valid)
        for invalid in ("", " ", "-a", "_a", "a b", "a.b", "a/b", "a\\b", "\u00e9", "CON", "con", "Nul", "aux", "PRN",
                        "COM1", "lpt9", "A" * 65):
            with self.subTest(invalid), self.assertRaises(ValueError):
                tool.validate_application_id(invalid)
        with self.assertRaises(ValueError):
            tool.application_cache_directory("Multitool", "..", system="linux", environ={}, user_profile="/home/u")

    def test_windows_uses_local_application_data(self):
        self.assertEqual(tool.application_cache_directory("Multitool", "tool-cache", system="win32",
                                                          local_application_data="C:\\Users\\u\\AppData\\Local"),
                         "C:\\Users\\u\\AppData\\Local\\Slfx77\\Multitool\\tool-cache")
        for unusable in ("", "relative", "C:relative"):
            with self.subTest(unusable), self.assertRaises(tool.ToolError):
                tool.application_cache_directory("Multitool", "tool-cache", system="win32",
                                                 local_application_data=unusable)

    def test_macos_uses_library_caches_and_ignores_xdg(self):
        self.assertEqual(tool.application_cache_directory("Multitool", "tool-cache", system="darwin",
                                                          environ={"XDG_CACHE_HOME": "/xdg"}, user_profile="/Users/u"),
                         "/Users/u/Library/Caches/Slfx77/Multitool/tool-cache")
        with self.assertRaises(tool.ToolError):
            tool.application_cache_directory("Multitool", "tool-cache", system="darwin", environ={}, user_profile="")

    def test_linux_uses_an_absolute_xdg_cache_home_or_dot_cache(self):
        expected = {"/xdg/cache": "/xdg/cache/Slfx77/Multitool/tool-cache",
                    "relative/cache": "/home/u/.cache/Slfx77/Multitool/tool-cache",
                    "   ": "/home/u/.cache/Slfx77/Multitool/tool-cache",
                    None: "/home/u/.cache/Slfx77/Multitool/tool-cache"}
        for configured, path in expected.items():
            environ = {} if configured is None else {"XDG_CACHE_HOME": configured}
            with self.subTest(configured):
                self.assertEqual(tool.application_cache_directory("Multitool", "tool-cache", system="linux",
                                                                  environ=environ, user_profile="/home/u"), path)
        with self.assertRaises(tool.ToolError):
            tool.application_cache_directory("Multitool", "tool-cache", system="linux", environ={}, user_profile="")

    def test_the_host_directory_ends_with_the_slfx77_segment(self):
        path = tool.application_cache_directory("Multitool", "tool-cache")
        self.assertTrue(tool.is_path_fully_qualified(path))
        self.assertTrue(path.endswith(os.path.join("Slfx77", "Multitool", "tool-cache")))

    def test_fully_qualified_paths_follow_dotnet(self):
        windows = {"C:\\x": True, "c:/x": True, "C:x": False, "\\x": False, "/x": False, "\\\\server\\share": True,
                   "//server/share": True, "\\\\?\\C:\\x": True, "C": False, "": False, "1:\\x": False}
        for path, expected in windows.items():
            with self.subTest(path):
                self.assertEqual(tool.is_path_fully_qualified(path, "win32"), expected)
        for path, expected in {"/x": True, "x": False, "~/x": False, "C:\\x": False}.items():
            with self.subTest(path):
                self.assertEqual(tool.is_path_fully_qualified(path, "linux"), expected)

    def test_runtime_identifiers_follow_the_csharp_table(self):
        expected = {("win32", "x64"): "win-x64", ("win32", "arm64"): "win-x64", ("win32", "x86"): None,
                    ("darwin", "x64"): "osx-x64", ("darwin", "arm64"): "osx-x64", ("linux", "x64"): "linux-x64",
                    ("linux", "arm64"): None, ("freebsd14", "x64"): None}
        for (system, architecture), rid in expected.items():
            with self.subTest(system=system, architecture=architecture):
                self.assertEqual(tool.current_rid(system=system, architecture=architecture), rid)


class PinTests(unittest.TestCase):
    """The committed pin carries the independently measured release identity."""

    ARCHIVES = {"win-x64": ("gltf_validator-2.0.0-dev.3.10-win64.zip", 2320898,
                            "c5068f51205deedc28acc3529ee7e11ee60e853454f673093398eba80142202c",
                            "gltf_validator.exe", "4388a152ff90b68c6430ae03862e05e257a9d50a500ed7d0eb1cd420dc75ff96"),
                "linux-x64": ("gltf_validator-2.0.0-dev.3.10-linux64.tar.xz", 2082740,
                              "168eba887964125abe17ae97899b38d0b3cfd73c266c78424c194929ddcbc522",
                              "gltf_validator", "5cba1e097935c9efd929d24a49610824259b030f0ae45672273bfbcbb5b87a62"),
                "osx-x64": ("gltf_validator-2.0.0-dev.3.10-macos64.tar.xz", 1824740,
                            "bce89ceea00b4d3191a8779018f41744b84a4539b127465d63ba83ad0f243fef",
                            "gltf_validator", "4751098c84469231c4e06e2ba0f2fe472f3143a35725c7a168b595d2110d7eef")}

    def test_the_committed_pin_matches_the_measured_release(self):
        pin = tool.load_pin()
        self.assertEqual((pin.version, pin.tag, pin.commit),
                         ("2.0.0-dev.3.10", "2.0.0-dev.3.10", "bcd52cc4ba5f333b2999a58f67cc05ddf28b4fb1"))
        self.assertEqual(sorted(pin.platforms), sorted(self.ARCHIVES))
        for rid, (archive, size, digest, executable, executable_digest) in self.ARCHIVES.items():
            with self.subTest(rid):
                platform = pin.platforms[rid]
                self.assertEqual((platform.archive, platform.bytes, platform.sha256), (archive, size, digest))
                self.assertEqual(platform.url, "https://github.com/KhronosGroup/glTF-Validator/releases/download/"
                                               f"2.0.0-dev.3.10/{archive}")
                self.assertEqual((platform.executable.path, platform.executable.sha256), (executable, executable_digest))
                paths = {member.path for member in platform.members}
                self.assertLessEqual({"LICENSE", "NOTICES", "docs/config-example.yaml", "docs/validation.schema.json"},
                                     paths)
                self.assertEqual(len(paths), 5)
        document = json.loads(tool.PIN_PATH.read_text(encoding="utf-8"))
        self.assertEqual((document["redistribution"], document["embeddedNoticesIncomplete"], document["license"]),
                         ("forbidden pending notice review", True, "Apache-2.0"))
        self.assertEqual((document["releaseId"], document["tagKind"], document["prerelease"]),
                         (181161523, "lightweight", True))
        self.assertNotIn(b"\r", tool.PIN_PATH.read_bytes())

    def test_malformed_pins_are_refused(self):
        document = json.loads(tool.PIN_PATH.read_text(encoding="utf-8"))
        win = ("platforms", "win-x64")

        def mutate(path, key, value):
            copy = json.loads(json.dumps(document))
            target = copy
            for part in path:
                target = target[part]
            if value is None:
                del target[key]
            else:
                target[key] = value
            return copy

        cases = {
            "schema": mutate((), "schemaVersion", 2),
            "tool": mutate((), "tool", "other"),
            "unsafe version": mutate((), "version", "../x"),
            "unknown platform": mutate(("platforms",), "win-arm64", document["platforms"]["win-x64"]),
            "http url": mutate(win, "url", document["platforms"]["win-x64"]["url"].replace("https", "http")),
            "uppercase digest": mutate(win, "sha256", document["platforms"]["win-x64"]["sha256"].upper()),
            "boolean size": mutate(win, "bytes", True),
            "traversal member": mutate(win + ("members",), "../LICENSE",
                                       document["platforms"]["win-x64"]["members"]["LICENSE"]),
            "second executable": mutate(win + ("members", "LICENSE"), "executable", True),
            "no executable": mutate(win + ("members", "gltf_validator.exe"), "executable", False),
            "case collision": mutate(win + ("members",), "license",
                                     document["platforms"]["win-x64"]["members"]["LICENSE"]),
            "missing members": mutate(win, "members", None),
        }
        for label, candidate in cases.items():
            with self.subTest(label), self.assertRaises(tool.PinError):
                tool.parse_pin(candidate)
        with tempfile.TemporaryDirectory() as directory:
            duplicate = Path(directory) / "pin.json"
            duplicate.write_bytes(b'{"schemaVersion": 1, "schemaVersion": 1}')
            with self.assertRaises(tool.PinError):
                tool.load_pin(duplicate)


if __name__ == "__main__":
    unittest.main()
