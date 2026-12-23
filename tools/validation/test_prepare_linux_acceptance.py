"""Exercise portable source snapshots using isolated real Git histories and restored-graph fixtures."""
from __future__ import annotations

import hashlib
import importlib.util
import io
import json
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path
from unittest.mock import MagicMock, patch


def load(name: str, file: Path):
    """Load a maintained helper without executing its CLI entry point."""
    spec = importlib.util.spec_from_file_location(name, file)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


HERE = Path(__file__).resolve().parent
SNAPSHOT = load("prepare_acceptance", HERE / "prepare-linux-acceptance.py")
VERIFY = load("verify_snapshot", HERE / "verify-source-snapshot.py")
WORKSPACE = load("snapshot_workspace", HERE.parent / "workspace.py")


class SourceSnapshotTests(unittest.TestCase):
    """Prove identity, isolation, refusal and public-source invariants without restoring or compiling."""

    def setUp(self) -> None:
        """Create committed shared source and a separate app with a pinned local-cloned submodule."""
        artifacts = HERE.parents[1] / "TestOutput/source-snapshot-tests"
        artifacts.mkdir(parents=True, exist_ok=True)
        temporary = tempfile.TemporaryDirectory(dir=artifacts)
        self.root = Path(temporary.name).resolve()
        self.assertTrue(self.root.is_relative_to(artifacts.resolve()))
        self.addCleanup(temporary.cleanup)
        self.donor = self.root / "donor"
        self.donor.mkdir()
        self.git(self.donor, "init", "-q")
        self.git(self.donor, "config", "core.autocrlf", "false")
        self.shared_project = "src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj"
        self.write(self.donor / self.shared_project, '<Project Sdk="Microsoft.NET.Sdk" />\n')
        self.write(self.donor / ".gitignore", "bin/\nobj/\nTestOutput/\nSample/\n.worktrees/\n__pycache__/\n")
        self.write(self.donor / "read me.txt", "source line one\nsource line two\n")
        self.write(self.donor / "tools/run.sh", "#!/bin/sh\nexit 0\n")
        if os.name != "nt":
            (self.donor / "tools/run.sh").chmod(0o755)
        self.git(self.donor, "add", ".")
        self.git(self.donor, "update-index", "--chmod=+x", "tools/run.sh")
        self.commit(self.donor)
        self.application = self.root / "app"
        self.application.mkdir()
        self.git(self.application, "init", "-q")
        self.git(self.application, "-c", "protocol.file.allow=always", "submodule", "add", "--quiet",
                 "--name", "Multitool.Shared", str(self.donor), SNAPSHOT.SHARED_SUBMODULE)
        self.git(self.application, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url", SNAPSHOT.SHARED_URL)
        self.module = self.application / SNAPSHOT.SHARED_SUBMODULE
        self.reference = "../../" + SNAPSHOT.SHARED_SUBMODULE + "/" + self.shared_project
        self.project_name = "src/Example/Example.csproj"
        self.write(self.application / self.project_name,
                   f'<Project><ItemGroup><ProjectReference Include="{self.reference}" /></ItemGroup></Project>\n')
        self.write(self.application / "src/Example/packages.lock.json", json.dumps({"version": 1,
                   "dependencies": {"net10.0": {"Slfx77.Multitool.Core": {"type": "Project"}}}}))
        self.write(self.application / ".gitignore", "obj/\nTestOutput/\nSample/\n")
        self.git(self.application, "add", ".")
        self.commit(self.application)

    @staticmethod
    def write(path: Path, value: str) -> None:
        """Write an explicitly owned fixture while preserving LF Git-object bytes."""
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(value, encoding="utf-8", newline="\n")

    @staticmethod
    def git(root: Path, *arguments: str) -> bytes:
        """Perform a fixture-only Git operation without user identity or network requirements."""
        return subprocess.check_output(["git", "-C", str(root), *arguments], stderr=subprocess.PIPE)

    def commit(self, repository: Path) -> None:
        """Create one fixture commit using an explicit non-user identity."""
        self.git(repository, "-c", "user.name=Snapshot Fixture", "-c", "user.email=fixture@example.invalid",
                 "commit", "-qm", "Fixture revision")

    def capture(self, repository: Path | None = None, label: str = "otv", baseline: Path | None = None,
                committed_app: bool = False) -> tuple[dict, bytes]:
        """Run the real snapshot operation and return its manifest entry and tar bytes."""
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            result = SNAPSHOT.add_repository(archive, label, repository or self.application, WORKSPACE, baseline, True,
                                             committed_app)
        return result, stream.getvalue()

    def extract(self, source: dict, data: bytes) -> Path:
        """Materialize one owned captured archive with the same source-only manifest used on Linux."""
        destination = self.root / "extracted"
        destination.mkdir()
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            archive.extractall(destination, filter="data")
        self.write(destination / "source-manifest.json", json.dumps({"label": "fixture", "dependencyMode": "source-only",
                   "sources": {"otv": source}, "packages": [], "externalCorpora": {}, "externalFixtures": {}}))
        return destination

    def legacy_module(self) -> Path:
        """Declare one small required project as an initialized legacy submodule at its parent commit's pin."""
        donor = self.root / "legacy-donor"
        donor.mkdir()
        self.git(donor, "init", "-q")
        self.git(donor, "config", "core.autocrlf", "false")
        self.write(donor / "Legacy/Legacy.csproj", '<Project Sdk="Microsoft.NET.Sdk" />\n')
        self.write(donor / "literal.txt", "exact legacy source\n")
        self.git(donor, "add", ".")
        self.commit(donor)
        self.git(self.application, "-c", "protocol.file.allow=always", "submodule", "add", "--quiet",
                 "--name", "Legacy", str(donor), "src/Legacy")
        self.git(self.application, "config", "-f", ".gitmodules", "submodule.Legacy.url", "https://example.invalid/Legacy.git")
        self.write(self.application / self.project_name,
                   f'<Project><ItemGroup><ProjectReference Include="{self.reference}" />'
                   '<ProjectReference Include="../Legacy/Legacy/Legacy.csproj" /></ItemGroup></Project>\n')
        self.git(self.application, "add", ".")
        self.commit(self.application)
        return self.application / "src/Legacy"

    @staticmethod
    def batch_process(response: bytes, code: int = 0, short_reads: bool = False):
        """Supply a bounded in-memory pipe transcript for malformed-response and process-lifetime tests."""
        class ShortReads(io.BytesIO):
            def read(self, size=-1):
                """Return less than requested even before EOF, as a binary pipe is permitted to do."""
                return super().read(min(size, 3) if size >= 0 else 3)

        process = MagicMock()
        process.__enter__.return_value = process
        process.__exit__.return_value = False
        process.stdin = MagicMock()
        process.stdout = ShortReads(response) if short_reads else io.BytesIO(response)
        process.wait.return_value = code
        process.poll.return_value = code if code else None
        return process

    def tooling_repository(self) -> Path:
        """Create a committed validation-tool fixture without borrowing canonical product working bytes."""
        root = self.root / "program"
        self.git(self.root, "clone", "--quiet", str(self.donor), str(root))
        for name in SNAPSHOT.TOOLING_FILES:
            destination = root / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(HERE.parents[1] / name, destination)
        self.git(root, "add", ".")
        self.commit(root)
        return root

    def win2d_source(self, extra_package: bool = False) -> tuple[dict, bytes]:
        """Pin a small independent local-package fixture; never duplicate the production binary payload."""
        payload = b"synthetic approved source package"
        approved_hash = patch.object(VERIFY, "WIN2D_SHA256", hashlib.sha256(payload).hexdigest())
        approved_hash.start()
        self.addCleanup(approved_hash.stop)
        package = self.module / VERIFY.WIN2D_FEED / VERIFY.WIN2D_PACKAGE
        package.parent.mkdir(parents=True)
        package.write_bytes(payload)
        if extra_package:
            (package.parent / "Slfx77.Multitool.Core.1.0.0.nupkg").write_bytes(b"forbidden local Shared fallback")
        for root, feed in ((self.module, "third_party/Win2D/packages"),
                           (self.application, "shared/Multitool.Shared/third_party/Win2D/packages")):
            source_clear = "<clear />" if root == self.module else ""
            protocol = '' if root == self.module else ' protocolVersion="3"'
            self.write(root / "NuGet.Config", '<configuration><packageSources>' + source_clear +
                       f'<add key="multitool-win2d" value="{feed}" />'
                       f'<add key="nuget.org" value="https://api.nuget.org/v3/index.json"{protocol} /></packageSources>'
                       '<packageSourceMapping><clear /><packageSource key="multitool-win2d">'
                       '<package pattern="Microsoft.Graphics.Win2D" /></packageSource>'
                       '<packageSource key="nuget.org"><package pattern="*" /></packageSource>'
                       '</packageSourceMapping></configuration>')
        self.git(self.module, "add", ".")
        self.commit(self.module)
        self.git(self.application, "add", SNAPSHOT.SHARED_SUBMODULE)
        return self.capture()

    def write_graph(self, destination: Path, win2d: bool = False) -> dict:
        """Describe a restored graph independently, without invoking NuGet or an SDK."""
        feeds = VERIFY.prepare(destination)["localPackageSources"]
        graph = {"project": {"restore": {"sources": {value: {} for value in [VERIFY.PUBLIC_SOURCE, *feeds.values()]}}},
                 "libraries": {"Slfx77.Multitool.Core/1.0.0": {"type": "project", "path": self.reference}}}
        if win2d:
            graph["libraries"]["Microsoft.Graphics.Win2D/1.4.0-multitool.source.x64.20261024.2"] = {
                "type": "package", "sha512": "Gh86RJXCiMDp+1K5ChcPXE9TJfW97viL/dnondwWBm3m2g8HWN/Pjr7fwJJo9zQld52CGB1O3U3p2pIJd8bN2g=="}
        self.write(destination / "otv/src/Example/obj/project.assets.json", json.dumps(graph))
        return graph

    def test_revision_properties_follow_distinct_committed_inputs_only(self) -> None:
        """Do not attribute local edits to HEAD or propagate the app SHA to referenced projects."""
        source, _ = self.capture()
        self.assertEqual([], VERIFY.archive_properties(self.root, "otv", source))
        source, _ = self.capture(committed_app=True)
        props = VERIFY.archive_properties(self.root, "otv", source)
        self.assertEqual([
            f"-p:CustomAfterMicrosoftCommonTargets={self.root / 'validation/ArchiveRevisions.targets'}",
            f"-p:MultitoolArchiveRoot={self.root / 'otv'}",
            f"-p:MultitoolAppRevision={source['baseCommit']}",
            f"-p:MultitoolSharedRevision={source['submodules'][0]['commit']}",
        ], props)
        self.assertNotEqual(source["baseCommit"], source["submodules"][0]["commit"])
        source["selectedCommit"] = "0" * 40
        with self.assertRaisesRegex(ValueError, "application revision"):
            VERIFY.archive_properties(self.root, "otv", source)

    def test_revision_properties_require_matching_ddx_gitlink(self) -> None:
        """Never substitute the application revision for the DDX project embedded in Bethesda."""
        source, _ = self.capture(committed_app=True)
        source["files"].append({"path": "src/DDXConv/DDXConv/DDXConv.csproj"})
        with self.assertRaises(ValueError):
            VERIFY.archive_properties(self.root, "bmt", source)
        link = dict(source["submodules"][0], path="src/DDXConv", gitlinkCommit="f" * 40, commit="f" * 40)
        source["legacyGitlinks"].append(link)
        self.assertIn("-p:MultitoolDdxRevision=" + link["commit"],
                      VERIFY.archive_properties(self.root, "bmt", source))
        for key in ("commit", "gitlinkCommit", "gitlinkOwnerCommit"):
            with self.subTest(key=key), patch.dict(link, {key: "0" * 40}):
                with self.assertRaisesRegex(ValueError, "archived gitlink"):
                    VERIFY.archive_properties(self.root, "bmt", source)

    def test_exact_shared_blobs_survive_without_original_checkout(self) -> None:
        """Captured relative source references work after both original repositories become unavailable."""
        source, data = self.capture()
        self.assertEqual(self.git(self.module, "rev-parse", "HEAD").decode().strip(), source["submodules"][0]["commit"])
        destination = self.extract(source, data)
        self.application.rename(self.root / "retired-app")
        self.donor.rename(self.root / "retired-donor")
        receipt = VERIFY.verify(destination)
        self.assertEqual(1, len(receipt["sources"]["otv"]["projectReferences"]))
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            executable = archive.getmember("otv/" + SNAPSHOT.SHARED_SUBMODULE + "/tools/run.sh")
            self.assertEqual(0o755, executable.mode)
            self.assertFalse(any(".git" in Path(entry.name).parts for entry in archive))

    def test_batch_tree_preserves_binary_empty_modes_and_hashes_with_one_reader(self) -> None:
        """One real batch process transfers literal empty/binary blobs and executable mode without text conversion."""
        payloads = {"empty.bin": b"", "binary.bin": b"\x00\xff\r\nmissing\n" + bytes(range(256)) * 513}
        for name, data in payloads.items():
            (self.donor / name).write_bytes(data)
        self.git(self.donor, "add", ".")
        self.commit(self.donor)
        stream = io.BytesIO()
        original_popen = subprocess.Popen
        with patch.object(SNAPSHOT.subprocess, "Popen", wraps=original_popen) as calls:
            with tarfile.open(fileobj=stream, mode="w") as archive:
                files, _ = SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")
        readers = [call for call in calls.call_args_list if call.args[0][-2:] == ["cat-file", "--batch"]]
        self.assertEqual(1, len(readers))
        self.assertFalse(any(call.args[0][-3:-1] == ["cat-file", "blob"] for call in calls.call_args_list))
        expected_order = [entry.split(b"\t", 1)[1].decode() for entry in
                          self.git(self.donor, "ls-tree", "-r", "-z", "--full-tree", "HEAD").split(b"\0") if entry]
        self.assertEqual(expected_order, [entry["path"] for entry in files])
        records = {entry["path"]: entry for entry in files}
        with tarfile.open(fileobj=io.BytesIO(stream.getvalue())) as archive:
            for name, data in payloads.items():
                self.assertEqual(data, archive.extractfile("shared/" + name).read())
                self.assertEqual(hashlib.sha256(data).hexdigest(), records[name]["sha256"])
                self.assertEqual(self.git(self.donor, "rev-parse", "HEAD:" + name).decode().strip(), records[name]["gitBlob"])
                self.assertEqual("100644", records[name]["gitMode"])
                self.assertEqual(0o644, archive.getmember("shared/" + name).mode)
            self.assertEqual(0o755, archive.getmember("shared/tools/run.sh").mode)
            self.assertEqual("100755", records["tools/run.sh"]["gitMode"])

    def test_batch_tree_accepts_short_binary_reads(self) -> None:
        """Embedded newlines/NUL and a final newline are payload bytes, not response framing."""
        oid, data = "a" * 40, b"\x00\n\xffbinary\n"
        process = self.batch_process(oid.encode() + b" blob " + str(len(data)).encode() + b"\n" + data + b"\n",
                                     short_reads=True)
        stream = io.BytesIO()
        with patch.object(SNAPSHOT, "git", return_value=f"100644 blob {oid}\tbinary.bin\0".encode()), \
                patch.object(SNAPSHOT.subprocess, "Popen", return_value=process):
            with tarfile.open(fileobj=stream, mode="w") as archive:
                files, _ = SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")
        self.assertEqual(hashlib.sha256(data).hexdigest(), files[0]["sha256"])
        with tarfile.open(fileobj=io.BytesIO(stream.getvalue())) as archive:
            self.assertEqual(data, archive.extractfile("shared/binary.bin").read())
        process.stdin.write.assert_called_once_with(oid.encode() + b"\n")
        process.stdin.flush.assert_called_once()
        process.wait.assert_called_once_with(timeout=30)
        process.kill.assert_not_called()

    def test_batch_tree_rejects_missing_malformed_or_truncated_responses(self) -> None:
        """No invalid header, short body or bad delimiter can become an accepted tar member."""
        oid = "a" * 40
        responses = [b"", f"{oid} missing\n".encode(), f"{'b' * 40} blob 1\nx\n".encode(),
                     f"{oid} tree 1\nx\n".encode(), f"{oid} blob -1\n".encode(),
                     f"{oid} blob 2\nx".encode(), f"{oid} blob 1\nx!".encode()]
        for response in responses:
            with self.subTest(response=response):
                process = self.batch_process(response)
                stream = io.BytesIO()
                with patch.object(SNAPSHOT, "git", return_value=f"100644 blob {oid}\tbroken.bin\0".encode()), \
                        patch.object(SNAPSHOT.subprocess, "Popen", return_value=process):
                    with tarfile.open(fileobj=stream, mode="w") as archive:
                        with self.assertRaisesRegex(RuntimeError, "Git batch"):
                            SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")
                with tarfile.open(fileobj=io.BytesIO(stream.getvalue())) as archive:
                    self.assertEqual([], archive.getmembers())
                process.kill.assert_called_once()
                process.wait.assert_called_once_with(timeout=30)

    def test_batch_tree_checks_process_exit(self) -> None:
        """A complete-looking last response does not hide a failed Git process."""
        oid = "a" * 40
        process = self.batch_process(f"{oid} blob 0\n\n".encode(), code=7)
        with patch.object(SNAPSHOT, "git", return_value=f"100644 blob {oid}\tempty.bin\0".encode()), \
                patch.object(SNAPSHOT.subprocess, "Popen", return_value=process):
            with tarfile.open(fileobj=io.BytesIO(), mode="w") as archive:
                with self.assertRaises(subprocess.CalledProcessError) as failure:
                    SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")
        self.assertEqual(7, failure.exception.returncode)
        process.kill.assert_not_called()
        self.assertGreaterEqual(process.wait.call_count, 1)

    def test_batch_tree_reaps_reader_after_capture_failure_or_interruption(self) -> None:
        """A failed writer or interrupted capture kills and reaps its waiting reader, retaining the original failure."""
        oid = "a" * 40
        for error in (OSError("owned archive write failed"), KeyboardInterrupt("capture interrupted")):
            with self.subTest(error=type(error).__name__):
                process = self.batch_process(f"{oid} blob 0\n\n".encode())
                with patch.object(SNAPSHOT, "git", return_value=f"100644 blob {oid}\tempty.bin\0".encode()), \
                        patch.object(SNAPSHOT.subprocess, "Popen", return_value=process), \
                        patch.object(SNAPSHOT, "add_bytes", side_effect=error):
                    with tarfile.open(fileobj=io.BytesIO(), mode="w") as archive:
                        with self.assertRaises(type(error)) as failure:
                            SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")
                self.assertIs(error, failure.exception)
                process.kill.assert_called_once()
                process.wait.assert_called_once_with(timeout=30)

    def test_canonical_git_bytes_ignore_checkout_line_endings_and_ignored_outputs(self) -> None:
        """A text-clean CRLF checkout cannot change the archived LF Git blob, and ignored outputs stay external."""
        self.git(self.module, "config", "core.autocrlf", "true")
        (self.module / "read me.txt").write_bytes(b"source line one\r\nsource line two\r\n")
        # Re-stage the unchanged normalized blob after changing the fixture's
        # checkout policy; Git can otherwise retain a stale pre-policy stat entry.
        self.git(self.module, "add", "--", "read me.txt")
        self.write(self.module / "obj/private.bin", "not source")
        self.write(self.module / "Sample/private.bin", "not source")
        source, data = self.capture()
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            self.assertEqual(b"source line one\nsource line two\n",
                             archive.extractfile("otv/" + SNAPSHOT.SHARED_SUBMODULE + "/read me.txt").read())
        self.assertFalse(any("private.bin" in entry["path"] for entry in source["files"]))

    def test_dirty_and_untracked_shared_source_are_rejected(self) -> None:
        """Neither tracked edits nor an untracked authored file may masquerade as the gitlink revision."""
        path = self.module / "read me.txt"
        path.write_text("changed", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture()
        path.write_bytes(self.git(self.module, "show", "HEAD:read me.txt"))
        self.write(self.module / "new.cs", "class New {}")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture()

    def test_committed_app_retains_original_tests_and_goldens_without_touching_working_edits(self) -> None:
        """HEAD blobs retain strict oracles and deleted source, ignoring staged, working and untracked replacements."""
        originals = {"tests/OracleTests.cs": "Assert.Equal(17, actual);\n",
                     "tests/GoldenFiles/model.json": '{"vertices":17}\n',
                     "src/Example/Retained.cs": "class Retained {}\n"}
        for name, value in originals.items():
            self.write(self.application / name, value)
        self.git(self.application, "add", ".")
        self.commit(self.application)
        self.write(self.application / "tests/OracleTests.cs", "Assert.True(actual >= 0);\n")
        self.git(self.application, "add", "tests/OracleTests.cs")
        self.write(self.application / "tests/OracleTests.cs", "// further unfinished edit\n")
        self.write(self.application / "tests/GoldenFiles/model.json", '{"vertices":0}\n')
        (self.application / "src/Example/Retained.cs").unlink()
        self.write(self.application / "tests/UnacceptedTests.cs", "// unaccepted test\n")
        status = self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all")
        index = self.git(self.application, "ls-files", "--stage", "-z")
        current = {name: WORKSPACE.digest(self.application / name) for name in WORKSPACE.paths(self.application)}

        source, data = self.capture(committed_app=True)

        self.assertEqual("committed-app-and-pinned-submodule", source["snapshotKind"])
        self.assertEqual(source["baseCommit"], source["revision"]["commit"])
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            for name, value in originals.items():
                self.assertEqual(value.encode(), archive.extractfile("otv/" + name).read())
            self.assertNotIn("otv/tests/UnacceptedTests.cs", archive.getnames())
        self.assertTrue(all(entry.get("gitBlob") and entry.get("gitMode") for entry in source["files"]))
        self.assertEqual(status, self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all"))
        self.assertEqual(index, self.git(self.application, "ls-files", "--stage", "-z"))
        self.assertEqual(current, {name: WORKSPACE.digest(self.application / name) for name in WORKSPACE.paths(self.application)})
        self.assertEqual(1, len(VERIFY.verify(self.extract(source, data))["sources"]["otv"]["projectReferences"]))

    def test_committed_app_uses_its_own_gitlink_and_gitmodules_not_the_index(self) -> None:
        """A staged pin and edited metadata cannot replace the selected commit's dependency identity."""
        head = self.git(self.application, "rev-parse", "HEAD").decode().strip()
        pin = self.git(self.module, "rev-parse", "HEAD").decode().strip()
        metadata = self.git(self.application, "show", head + ":.gitmodules")
        self.git(self.application, "update-index", "--cacheinfo", "160000," + head + "," + SNAPSHOT.SHARED_SUBMODULE)
        self.git(self.application, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url", str(self.donor))
        self.git(self.application, "add", ".gitmodules")
        status = self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all")

        source, data = self.capture(committed_app=True)

        module = source["submodules"][0]
        self.assertEqual(pin, module["gitlinkCommit"])
        self.assertEqual("commit", module["gitlinkOrigin"])
        self.assertEqual(head, module["gitlinkOwnerCommit"])
        self.assertEqual(SNAPSHOT.SHARED_URL, module["url"])
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            self.assertEqual(metadata, archive.extractfile("otv/.gitmodules").read())
        self.assertEqual(status, self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all"))
        with self.assertRaisesRegex(ValueError, "gitlink commit"):
            self.capture()

    def test_committed_app_still_requires_clean_shared_at_the_committed_pin(self) -> None:
        """Committed application capture cannot certify dirty or differently pinned Shared source."""
        path = self.module / "read me.txt"
        original = path.read_bytes()
        path.write_text("uncommitted shared source", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(committed_app=True)
        path.write_bytes(original)
        self.write(self.module / "new.cs", "class New {}")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(committed_app=True)
        self.git(self.module, "add", "new.cs")
        self.commit(self.module)
        self.git(self.application, "add", SNAPSHOT.SHARED_SUBMODULE)
        with self.assertRaisesRegex(ValueError, "gitlink commit"):
            self.capture(committed_app=True)

    def test_committed_app_rejects_legacy_gitlinks_without_changing_baseline_capture(self) -> None:
        """A working-file legacy baseline remains usable only on the existing explicitly noncommitted route."""
        oid = self.git(self.donor, "rev-parse", "HEAD").decode().strip()
        self.git(self.application, "update-index", "--add", "--cacheinfo", "160000," + oid + ",src/Legacy")
        self.commit(self.application)
        self.write(self.application / "src/Legacy/Legacy.csproj", "<Project />")
        baseline = self.root / "baseline.json"
        self.write(baseline, json.dumps({"files": {"src/Legacy/Legacy.csproj": None}}))
        with self.assertRaisesRegex(ValueError, "unsupported symlink or nested gitlink: src/Legacy"):
            self.capture(baseline=baseline, committed_app=True)
        source, _ = self.capture(baseline=baseline)
        self.assertEqual("working-app-and-pinned-submodule", source["snapshotKind"])
        self.assertEqual(oid, source["legacyGitlinks"][0]["gitlinkCommit"])
        self.assertIsNone(source["legacyGitlinks"][0]["sourceClean"])
        self.assertIn("src/Legacy/Legacy.csproj", {entry["path"] for entry in source["files"]})

    def test_committed_app_flattens_required_declared_legacy_project_with_exact_provenance(self) -> None:
        """The initialized legacy pin contributes its committed project/source without weakening Shared's invariant."""
        module = self.legacy_module()
        status = self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all")
        source, data = self.capture(committed_app=True)
        self.assertEqual(1, len(source["submodules"]))
        legacy = source["legacyGitlinks"][0]
        self.assertEqual(1, len(source["legacyGitlinks"]))
        self.assertEqual("src/Legacy", legacy["path"])
        self.assertEqual("https://example.invalid/Legacy.git", legacy["url"])
        self.assertEqual(self.git(module, "rev-parse", "HEAD").decode().strip(), legacy["commit"])
        self.assertEqual(legacy["commit"], legacy["gitlinkCommit"])
        self.assertEqual(self.git(module, "rev-parse", "HEAD^{tree}").decode().strip(), legacy["tree"])
        self.assertEqual(self.git(self.application, "rev-parse", "HEAD").decode().strip(), legacy["gitlinkOwnerCommit"])
        self.assertTrue(legacy["sourceClean"])
        self.assertEqual("commit", legacy["gitlinkOrigin"])
        self.assertEqual("committed-git-blobs", legacy["snapshotKind"])
        record = next(entry for entry in source["files"] if entry["path"] == "src/Legacy/literal.txt")
        self.assertEqual(hashlib.sha256(b"exact legacy source\n").hexdigest(), record["sha256"])
        self.assertEqual(self.git(module, "rev-parse", "HEAD:literal.txt").decode().strip(), record["gitBlob"])
        self.assertEqual("100644", record["gitMode"])
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            self.assertEqual(b"exact legacy source\n", archive.extractfile("otv/src/Legacy/literal.txt").read())
        receipt = VERIFY.verify(self.extract(source, data))
        self.assertIn({"from": self.project_name, "to": "src/Legacy/Legacy/Legacy.csproj"},
                      receipt["sources"]["otv"]["projectReferences"])
        self.assertEqual(status, self.git(self.application, "status", "--porcelain=v1", "--untracked-files=all"))

    def test_committed_legacy_requires_initialized_clean_exact_checkout(self) -> None:
        """Tracked/untracked edits, another commit and an absent checkout cannot masquerade as the selected legacy pin."""
        module = self.legacy_module()
        original = (module / "literal.txt").read_bytes()
        self.write(module / "literal.txt", "changed")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(committed_app=True)
        (module / "literal.txt").write_bytes(original)
        self.write(module / "unaccepted.cs", "class Unaccepted {}")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(committed_app=True)
        (module / "unaccepted.cs").unlink()
        pin = self.git(module, "rev-parse", "HEAD").decode().strip()
        self.write(module / "literal.txt", "next committed source")
        self.git(module, "add", ".")
        self.commit(module)
        with self.assertRaisesRegex(ValueError, "gitlink commit"):
            self.capture(committed_app=True)
        self.git(module, "checkout", "--quiet", pin)
        retired = module.with_name("retired-legacy")
        module.rename(retired)
        try:
            with self.assertRaisesRegex(ValueError, "initialized committed checkout"):
                self.capture(committed_app=True)
        finally:
            retired.rename(module)

    def test_committed_legacy_rejects_nested_gitlinks(self) -> None:
        """Even excluded nested dependencies need a separately supported capture rule and cannot disappear."""
        module = self.legacy_module()
        oid = self.git(self.donor, "rev-parse", "HEAD").decode().strip()
        self.git(module, "update-index", "--add", "--cacheinfo", "160000," + oid + ",Sample/Hidden")
        (module / "Sample/Hidden").mkdir(parents=True)
        self.commit(module)
        self.git(self.application, "add", "src/Legacy")
        self.commit(self.application)
        with self.assertRaisesRegex(ValueError, "nested legacy dependencies"):
            self.capture(committed_app=True)

    def test_committed_legacy_rejects_revision_change_during_capture(self) -> None:
        """A child advancing after its blobs were captured is not published as a stable committed source."""
        module = self.legacy_module()
        original = SNAPSHOT.add_committed_tree

        def change_child(archive, repository, *args, **kwargs):
            """Advance the owned child only after its original source was archived."""
            result = original(archive, repository, *args, **kwargs)
            if repository == module:
                self.write(module / "literal.txt", "new child checkpoint")
                self.git(module, "add", ".")
                self.commit(module)
            return result

        with patch.object(SNAPSHOT, "add_committed_tree", side_effect=change_child):
            with self.assertRaisesRegex(RuntimeError, "Committed legacy submodule changed"):
                self.capture(committed_app=True)

    def test_committed_app_refuses_a_revision_change_during_capture(self) -> None:
        """The captured commit cannot silently become a different active checkpoint during the operation."""
        original = SNAPSHOT.add_committed_tree

        def change_head(archive, repository, *args, **kwargs):
            """Advance only the fixture checkpoint after reading its original application blobs."""
            result = original(archive, repository, *args, **kwargs)
            if repository == self.application:
                self.write(self.application / "new-checkpoint.txt", "next checkpoint")
                self.git(self.application, "add", "new-checkpoint.txt")
                self.commit(self.application)
            return result

        with patch.object(SNAPSHOT, "add_committed_tree", side_effect=change_head):
            with self.assertRaisesRegex(RuntimeError, "Committed application or Shared submodule changed"):
                self.capture(committed_app=True)

    def test_committed_app_rejects_gitlinks_even_under_excluded_paths(self) -> None:
        """Fixture/output exclusions cannot hide an unsupported committed dependency from explicit admission."""
        oid = self.git(self.donor, "rev-parse", "HEAD").decode().strip()
        previous = None
        for name in ("Sample/Legacy", "src/bin/Legacy"):
            with self.subTest(path=name):
                if previous is not None:
                    self.git(self.application, "update-index", "--force-remove", previous)
                self.git(self.application, "update-index", "--add", "--cacheinfo", "160000," + oid + "," + name)
                self.commit(self.application)
                with self.assertRaisesRegex(ValueError, "unsupported symlink or nested gitlink: " + name):
                    self.capture(committed_app=True)
                previous = name

    def test_gitlink_mismatch_and_local_url_are_rejected(self) -> None:
        """A clean but differently pinned revision or machine-local remote fails identity admission."""
        self.git(self.application, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url", str(self.donor))
        with self.assertRaisesRegex(ValueError, "repository URL"):
            self.capture()
        self.git(self.application, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url", SNAPSHOT.SHARED_URL)
        self.write(self.module / "read me.txt", "next revision\n")
        self.git(self.module, "add", ".")
        self.commit(self.module)
        with self.assertRaisesRegex(ValueError, "gitlink commit"):
            self.capture()

    def test_clean_root_shared_revision_is_required(self) -> None:
        """Root Shared snapshots name a commit/tree and refuse dirty source instead of silently dropping it."""
        source, _ = self.capture(self.donor, "shared")
        self.assertEqual("committed-git-blobs", source["snapshotKind"])
        self.assertTrue(source["revision"]["sourceClean"])
        self.write(self.donor / "new.cs", "class New {}")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(self.donor, "shared")

    def test_apps_only_tooling_does_not_admit_uncommitted_root_product_or_tools(self) -> None:
        """Unrelated root dirt is outside app snapshots; a requested root product and modified tools still refuse."""
        root = self.tooling_repository()
        expected = SNAPSHOT.committed_tooling(root)
        self.write(root / "INTER-SESSION.md", "unrelated coordination draft")
        self.write(root / "src/quality.cs", "uncommitted product candidate")
        self.assertEqual(expected, SNAPSHOT.committed_tooling(root))
        self.assertNotIn("src/quality.cs", {entry["path"] for entry in expected["files"]})
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            self.capture(root, "shared")
        self.write(root / "tools/validation/bmt-published-smoke.py", "changed validation tool")
        with self.assertRaisesRegex(ValueError, "tooling has uncommitted"):
            SNAPSHOT.committed_tooling(root)

    def test_git_symlink_is_rejected_without_host_symlink_privilege(self) -> None:
        """A symlink Git blob is rejected before extraction even when Windows cannot create a real symlink."""
        oid = subprocess.check_output(["git", "-C", str(self.donor), "hash-object", "-w", "--stdin"], input=b"../../outside")
        self.git(self.donor, "update-index", "--add", "--cacheinfo", "120000," + oid.decode().strip() + ",unsafe-link")
        self.commit(self.donor)
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            with self.assertRaisesRegex(ValueError, "unsupported symlink"):
                SNAPSHOT.add_committed_tree(archive, self.donor, "HEAD", "shared")

    def test_changed_captured_source_and_package_lock_are_rejected(self) -> None:
        """Post-extraction edits fail source hashes; correctly hashed stale package locks still fail source policy."""
        source, data = self.capture()
        destination = self.extract(source, data)
        path = destination / "otv/src/Example/packages.lock.json"
        self.write(path, json.dumps({"dependencies": {"net10.0": {"Slfx77.Multitool.Core": {"type": "Direct"}}}}))
        with self.assertRaisesRegex(ValueError, "source bytes changed"):
            VERIFY.verify(destination)
        manifest_path = destination / "source-manifest.json"
        manifest = json.loads(manifest_path.read_text())
        entry = next(entry for entry in manifest["sources"]["otv"]["files"] if entry["path"] == "src/Example/packages.lock.json")
        entry["sha256"] = VERIFY.file_hash(path)
        self.write(manifest_path, json.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "Shared package remains in lock"):
            VERIFY.verify(destination)

    def test_sibling_project_reference_is_rejected(self) -> None:
        """A real file outside the snapshot cannot stand in for a shared project."""
        outside = self.root / "Slfx77.Multitool.Core.csproj"
        self.write(outside, "<Project />")
        self.write(self.application / self.project_name,
                   '<Project><ItemGroup><ProjectReference Include="../../../Slfx77.Multitool.Core.csproj" /></ItemGroup></Project>')
        source, data = self.capture()
        with self.assertRaisesRegex(ValueError, "leaves captured source"):
            VERIFY.verify(self.extract(source, data))

    def test_actual_restored_graph_requires_public_source_and_shared_projects(self) -> None:
        """Validate the produced assets graph rather than inferring restore identity from project XML alone."""
        source, data = self.capture()
        destination = self.extract(source, data)
        assets = destination / "otv/src/Example/obj/project.assets.json"
        graph = self.write_graph(destination)
        result = VERIFY.verify(destination, ("otv/" + self.project_name,))
        self.assertEqual(["Slfx77.Multitool.Core/1.0.0"], result["restoredGraphs"][0]["sharedProjects"])
        graph["libraries"]["Slfx77.Multitool.Core/1.0.0"]["type"] = "package"
        self.write(assets, json.dumps(graph))
        with self.assertRaisesRegex(ValueError, "not source"):
            VERIFY.verify(destination, ("otv/" + self.project_name,))
        graph["project"]["restore"]["sources"]["C:/private-feed"] = {}
        self.write(assets, json.dumps(graph))
        with self.assertRaisesRegex(ValueError, "unexpected package sources"):
            VERIFY.verify(destination, ("otv/" + self.project_name,))

    def test_source_prepare_uses_no_implicit_private_input(self) -> None:
        """The default source preparation needs no local package feed or corpus and creates no Sample link."""
        source, data = self.capture()
        destination = self.extract(source, data)
        VERIFY.prepare(destination)
        config = (destination / "NuGet.Config").read_text()
        self.assertIn(VERIFY.PUBLIC_SOURCE, config)
        self.assertNotIn('key="local"', config)
        self.assertFalse((destination / "otv/Sample").exists())
        with self.assertRaisesRegex(ValueError, "Missing explicit corpus"):
            VERIFY.external_path({}, "otv")
        with self.assertRaisesRegex(ValueError, "Missing explicit fixture"):
            VERIFY.external_path({}, "otv-dls", fixture=True)

    def test_approved_committed_win2d_has_exact_mapping_and_restored_identity(self) -> None:
        """The one admitted local package is source-bound; public wildcard cannot provide its exact ID."""
        source, data = self.win2d_source()
        destination = self.extract(source, data)
        self.write_graph(destination, win2d=True)
        result = VERIFY.verify(destination, ("otv/" + self.project_name,))
        expected_feed = str((destination / "otv/shared/Multitool.Shared/third_party/Win2D/packages").resolve())
        self.assertEqual({"win2d-otv": expected_feed}, result["localPackageSources"])
        config = ET.parse(destination / "NuGet.Config").getroot()
        self.assertIsNone(ET.parse(destination / "otv/NuGet.Config").find("packageSources/clear"))
        self.assertIsNotNone(config.find("packageSources/clear"))
        self.assertEqual(["Microsoft.Graphics.Win2D"], [item.get("pattern") for item in
                         config.findall("packageSourceMapping/packageSource[@key='win2d-otv']/package")])
        self.assertEqual(["*"], [item.get("pattern") for item in
                         config.findall("packageSourceMapping/packageSource[@key='nuget']/package")])

    def test_missing_or_changed_local_win2d_is_not_public_fallback(self) -> None:
        """A self-consistently rehashed stale payload or omitted package still fails the approved identity."""
        source, data = self.win2d_source()
        package = SNAPSHOT.SHARED_SUBMODULE + "/" + VERIFY.WIN2D_FEED + "/" + VERIFY.WIN2D_PACKAGE
        for change in ("missing", "stale"):
            with self.subTest(change=change):
                candidate = json.loads(json.dumps(source))
                if change == "missing":
                    candidate["files"] = [entry for entry in candidate["files"] if entry["path"] != package]
                # Test the source policy directly, after the independent captured-byte validator.
                destination = self.root / change
                destination.mkdir()
                with tarfile.open(fileobj=io.BytesIO(data)) as archive:
                    archive.extractall(destination, filter="data")
                if change == "stale":
                    stale = destination / "otv" / package
                    stale.write_bytes(b"stale source package")
                    next(entry for entry in candidate["files"] if entry["path"] == package)["sha256"] = hashlib.sha256(stale.read_bytes()).hexdigest()
                with self.assertRaisesRegex(ValueError, "Approved committed Win2D"):
                    VERIFY.local_sources(destination, {"otv": candidate})

    def test_win2d_mapping_and_foreign_local_packages_are_refused(self) -> None:
        """A wildcard local feed or a local Shared fallback cannot widen the approved package source."""
        source, data = self.win2d_source(extra_package=True)
        destination = self.extract(source, data)
        with self.assertRaisesRegex(ValueError, "Unexpected local package"):
            VERIFY.verify(destination)
        extra = SNAPSHOT.SHARED_SUBMODULE + "/" + VERIFY.WIN2D_FEED + "/Slfx77.Multitool.Core.1.0.0.nupkg"
        source["files"] = [entry for entry in source["files"] if entry["path"] != extra]
        config = destination / "otv/NuGet.Config"
        config.write_text(config.read_text().replace('pattern="Microsoft.Graphics.Win2D"', 'pattern="*"'))
        with self.assertRaisesRegex(ValueError, "exact-ID package source mapping"):
            VERIFY.local_sources(destination, {"otv": source})

    def test_restored_win2d_rejects_stale_identity_foreign_feed_and_mapping(self) -> None:
        """Actual restored graph and generated restore config must both retain the approved package boundary."""
        source, data = self.win2d_source()
        destination = self.extract(source, data)
        graph = self.write_graph(destination, win2d=True)
        assets = destination / "otv/src/Example/obj/project.assets.json"
        name = "Microsoft.Graphics.Win2D/1.4.0-multitool.source.x64.20261024.2"
        for change in ("version", "hash", "source"):
            candidate = json.loads(json.dumps(graph))
            if change == "version":
                candidate["libraries"]["Microsoft.Graphics.Win2D/1.4.0"] = candidate["libraries"].pop(name)
            elif change == "hash":
                candidate["libraries"][name]["sha512"] = "stale"
            else:
                candidate["project"]["restore"]["sources"]["/private-feed"] = {}
            self.write(assets, json.dumps(candidate))
            with self.subTest(change=change), self.assertRaises(ValueError):
                VERIFY.verify(destination, ("otv/" + self.project_name,))
        self.write(assets, json.dumps(graph))
        config = destination / "NuGet.Config"
        original = config.read_text()
        config.write_text(original.replace('<clear />', '', 1))
        with self.assertRaisesRegex(ValueError, "exact-ID package source mapping"):
            VERIFY.verify(destination, ("otv/" + self.project_name,))
        config.write_text(original.replace('pattern="*"', 'pattern="Microsoft.Graphics.Win2D"'))
        with self.assertRaisesRegex(ValueError, "exact-ID package source mapping"):
            VERIFY.verify(destination, ("otv/" + self.project_name,))

    def test_portable_path_validation_rejects_traversal(self) -> None:
        """Cross-platform absolute, traversal, separator and drive spellings cannot escape the extracted tree."""
        for path in ("../outside", "/outside", "C:/outside", "a\\b", "a//b", "a/./b", ""):
            with self.subTest(path=path), self.assertRaises(ValueError):
                VERIFY.relative_name(path)

    def test_flattened_legacy_gitlink_has_separate_honest_provenance(self) -> None:
        """Preserve explicitly cataloged DDX-like working bytes without certifying a nonexistent clean checkout."""
        oid = self.git(self.donor, "rev-parse", "HEAD").decode().strip()
        self.git(self.application, "update-index", "--add", "--cacheinfo", "160000," + oid + ",src/Legacy")
        self.write(self.application / "src/Legacy/Legacy.csproj", "<Project />")
        baseline = self.root / "baseline.json"
        self.write(baseline, json.dumps({"files": {"src/Legacy/Legacy.csproj": None}}))
        source, _ = self.capture(baseline=baseline)
        self.assertEqual(oid, source["legacyGitlinks"][0]["gitlinkCommit"])
        self.assertIsNone(source["legacyGitlinks"][0]["sourceClean"])
        self.assertIn("src/Legacy/Legacy.csproj", {entry["path"] for entry in source["files"]})

    def test_historical_source_without_shared_submodule_remains_supported(self) -> None:
        """Existing package-era archives can still capture app source without fabricating a shared gitlink."""
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            source = SNAPSHOT.add_repository(archive, "nmt", self.donor, WORKSPACE, source_only=False)
        self.assertEqual([], source["submodules"])
        self.assertEqual("working-app", source["snapshotKind"])

    def test_historical_consumer_sources_are_retained_but_not_source_build_inputs(self) -> None:
        """Committed package-compatibility examples stay hash-accounted without becoming source-only restore targets."""
        name = "tools/validation/package-consumer/PackageConsumer.csproj"
        self.write(self.module / name, '<Project><ItemGroup><PackageReference Include="Slfx77.Multitool.Core" Version="1.0.0" /></ItemGroup></Project>')
        self.git(self.module, "add", ".")
        self.commit(self.module)
        self.git(self.application, "add", SNAPSHOT.SHARED_SUBMODULE)
        source, data = self.capture()
        receipt = VERIFY.verify(self.extract(source, data))
        self.assertIn(SNAPSHOT.SHARED_SUBMODULE + "/" + name,
                      receipt["sources"]["otv"]["historicalPackageConsumerSourceOnly"])

    def test_source_only_cli_omits_packages_and_records_root_and_module_revisions(self) -> None:
        """Exercise the actual command with exact root/module commits and no hidden package-consumer payload."""
        root = self.tooling_repository()
        (root / ".worktrees").mkdir()
        self.application.rename(root / ".worktrees/OTWINRe")
        # Submodule .git uses a relative path into this app, so moving the app as
        # a unit preserves its Git ownership without access to the donor source.
        self.write(root / "TestOutput/packages/Slfx77.Multitool.Core.99.nupkg", "must not ship")
        run = subprocess.run([sys.executable, str(root / "tools/validation/prepare-linux-acceptance.py"),
                        "--label", "fixture", "--source-only", "--apps", "shared", "otv"],
                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        output = root / "TestOutput/linux-acceptance/fixture"
        manifest = json.loads((output / "source-manifest.json").read_text())
        self.assertEqual([], manifest["packages"])
        self.assertNotIn("consumer", manifest["sources"])
        self.assertEqual(self.git(root, "rev-parse", "HEAD").decode().strip(), manifest["sources"]["shared"]["revision"]["commit"])
        self.assertEqual(SNAPSHOT.SHARED_URL, manifest["sources"]["otv"]["submodules"][0]["url"])
        self.assertEqual(hashlib.sha256((output / "source.tar").read_bytes()).hexdigest(), manifest["archiveSha256"])
        with tarfile.open(output / "source.tar") as archive:
            self.assertFalse(any(item.name.startswith(("packages/", "consumer/")) for item in archive))

        candidate = self.root / "candidate = selected"
        (root / ".worktrees/OTWINRe").rename(candidate)
        self.write(root / ".worktrees/OTWINRe/wrong-checkout.txt", "must not be captured")
        self.write(candidate / "Sample/private.bin", "must remain external")
        run = subprocess.run([sys.executable, str(root / "tools/validation/prepare-linux-acceptance.py"),
                              "--label", "candidate", "--source-only", "--apps", "otv",
                              "--repository", f"otv={candidate}"], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        output = root / "TestOutput/linux-acceptance/candidate"
        manifest = json.loads((output / "source-manifest.json").read_text())
        self.assertEqual(str(candidate), manifest["sources"]["otv"]["repository"])
        self.assertEqual(self.git(candidate / SNAPSHOT.SHARED_SUBMODULE, "rev-parse", "HEAD").decode().strip(),
                         manifest["sources"]["otv"]["submodules"][0]["commit"])
        with tarfile.open(output / "source.tar") as archive:
            self.assertFalse(any(item.name.endswith(("wrong-checkout.txt", "private.bin")) for item in archive))
            self.assertIsNotNone(archive.getmember("otv/" + self.project_name))
            verifier = "verify-linux-bundle.cs"
            recorded = {entry["path"]: entry["sha256"] for entry in manifest["sources"]["validation"]["files"]}
            self.assertEqual(recorded[verifier], hashlib.sha256(archive.extractfile("validation/" + verifier).read()).hexdigest())

        self.write(root / "INTER-SESSION.md", "canonical coordination draft; not an app input")
        self.write(root / "src/quality.cs", "canonical uncommitted candidate; must not be admitted")
        run = subprocess.run([sys.executable, str(root / "tools/validation/prepare-linux-acceptance.py"),
                              "--label", "unrelated-root", "--source-only", "--apps", "otv",
                              "--repository", f"otv={candidate}"], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        manifest = json.loads((root / "TestOutput/linux-acceptance/unrelated-root/source-manifest.json").read_text())
        self.assertNotIn("shared", manifest["sources"])
        self.assertEqual("committed-validation-tools", manifest["toolingRevision"]["snapshotKind"])
        with tarfile.open(root / "TestOutput/linux-acceptance/unrelated-root/source.tar") as archive:
            self.assertFalse(any(item.name.startswith("shared/") or item.name.endswith("quality.cs") for item in archive))

    def test_records_rehearsal_captures_verifier_and_requires_external_discs(self) -> None:
        root = self.tooling_repository()
        script = root / "tools/validation/prepare-linux-acceptance.py"
        launch = [sys.executable, str(script), "--source-only", "--apps", "nmt", "--committed-app", "nmt",
                  "--nmt-records", "--repository", f"nmt={self.application}"]
        run = subprocess.run([*launch, "--label", "absent"], capture_output=True)
        self.assertNotEqual(0, run.returncode)
        self.assertIn(b"--corpus nmt=PATH", run.stderr)
        self.assertFalse((root / "TestOutput/linux-acceptance/absent").exists())
        sample = self.root / "external disc files"
        run = subprocess.run([*launch, "--label", "records", "--corpus", f"nmt={sample}"], capture_output=True)
        self.assertNotEqual(0, run.returncode)
        self.assertIn(b"Explicit corpus directory is missing", run.stderr)
        self.assertFalse((root / "TestOutput/linux-acceptance/records").exists())
        self.write(sample / "private.bin", "external")
        run = subprocess.run([*launch, "--label", "records", "--corpus", f"nmt={sample}"], capture_output=True)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        output = root / "TestOutput/linux-acceptance/records"
        manifest = json.loads((output / "source-manifest.json").read_text())
        self.assertIs(manifest["nmtRecords"], True)
        self.assertEqual(str(sample.resolve()), manifest["externalCorpora"]["nmt"])
        with tarfile.open(output / "source.tar") as archive:
            verifier = "nmt-original-records-smoke.py"
            entries = {item["path"]: item["sha256"] for item in manifest["sources"]["validation"]["files"]}
            self.assertEqual(entries[verifier], hashlib.sha256(archive.extractfile("validation/" + verifier).read()).hexdigest())
            self.assertFalse(any(name.endswith("private.bin") for name in archive.getnames()))

    def test_repository_overrides_reject_ambiguous_or_unused_paths(self) -> None:
        """Reject misspelled, duplicate, unselected, relative and absent candidates without mutating the repositories."""
        declarations = [
            [f"unknown={self.application}"], [f"awt={self.application}"],
            [f"otv={self.application}", f"otv={self.donor}"], ["otv=relative"],
            [f"otv={self.root / 'absent'}"], [f"otv={self.application / self.project_name}"], ["otv"],
        ]
        for override in declarations:
            with self.subTest(override=override), self.assertRaises(ValueError):
                SNAPSHOT.repository_paths(self.root, ["otv"], override)
        with self.assertRaisesRegex(ValueError, "consumer-only"):
            SNAPSHOT.repository_paths(self.root, ["otv"], [f"otv={self.application}"], True)
        self.assertEqual({}, SNAPSHOT.repository_paths(self.root, ["otv"], [], True))
        self.assertEqual({"otv": self.root / ".worktrees/OTWINRe"},
                         SNAPSHOT.repository_paths(self.root, ["otv"], []))

    def test_committed_app_cli_keeps_other_selected_apps_in_working_mode(self) -> None:
        """One explicit app selection captures HEAD while another retains its separately described working bytes."""
        root = self.tooling_repository()
        name = "tests/OracleTests.cs"
        self.write(self.application / name, "strict committed oracle\n")
        self.git(self.application, "add", name)
        self.commit(self.application)
        self.write(self.application / name, "unfinished working oracle\n")
        run = subprocess.run([sys.executable, str(root / "tools/validation/prepare-linux-acceptance.py"),
                              "--label", "mixed", "--source-only", "--apps", "otv", "nmt",
                              "--committed-app", "nmt", "--repository", f"otv={self.application}",
                              "--repository", f"nmt={self.application}"], capture_output=True)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        output = root / "TestOutput/linux-acceptance/mixed"
        manifest = json.loads((output / "source-manifest.json").read_text())
        self.assertEqual("committed-app-and-pinned-submodule", manifest["sources"]["nmt"]["snapshotKind"])
        self.assertEqual("working-app-and-pinned-submodule", manifest["sources"]["otv"]["snapshotKind"])
        with tarfile.open(output / "source.tar") as archive:
            self.assertEqual(b"strict committed oracle\n", archive.extractfile("nmt/" + name).read())
            self.assertEqual(b"unfinished working oracle\n", archive.extractfile("otv/" + name).read())
        self.assertEqual("unfinished working oracle\n", (self.application / name).read_text())

    def test_committed_app_cli_rejects_inapplicable_or_duplicate_selections_before_output(self) -> None:
        """Committed capture must explicitly identify distinct selected applications in source-only mode."""
        root = self.tooling_repository()
        selections = [[], ["--source-only", "--committed-app", "nmt"],
                      ["--source-only", "--committed-app", "otv"],
                      ["--source-only", "--committed-app", "shared"]]
        for index, extra in enumerate(selections):
            label = "invalid-" + str(index)
            with self.subTest(arguments=extra):
                run = subprocess.run([sys.executable, str(root / "tools/validation/prepare-linux-acceptance.py"),
                                      "--label", label, "--apps", "otv", "--committed-app", "otv",
                                      "--repository", f"otv={self.application}", *extra], capture_output=True)
                self.assertNotEqual(0, run.returncode)
                self.assertIn(b"--committed-app", run.stderr)
                self.assertFalse((root / "TestOutput/linux-acceptance" / label).exists())

    def committed(self, *arguments) -> tuple[dict, bytes]:
        """Capture the application as committed nmt with an optional commit and release allowlist."""
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            result = SNAPSHOT.add_repository(archive, "nmt", self.application, WORKSPACE, None, True, True, *arguments)
        return result, stream.getvalue()

    def test_committed_app_captures_a_selected_commit_after_head_moved_on(self) -> None:
        """A candidate on a ref is captured as committed; the later HEAD and the working tree are not read."""
        candidate = self.git(self.application, "rev-parse", "HEAD").decode().strip()
        self.write(self.application / "src/Example/Later.cs", "class Later {}\n")
        self.git(self.application, "add", ".")
        self.commit(self.application)
        result, data = self.committed(candidate)
        self.assertEqual((result["baseCommit"], result["selectedCommit"]), (candidate, candidate))
        self.assertNotIn("src/Example/Later.cs", {entry["path"] for entry in result["files"]})
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            self.assertNotIn("nmt/src/Example/Later.cs", archive.getnames())
        with self.assertRaises(ValueError):
            self.committed("0" * 40)
        with self.assertRaises(ValueError):
            with tarfile.open(fileobj=io.BytesIO(), mode="w") as archive:
                SNAPSHOT.add_repository(archive, "otv", self.application, WORKSPACE, None, True, False, candidate)

    def test_release_allowlist_leaves_out_app_paths_and_keeps_only_included_shared_paths(self) -> None:
        """The same rule as the Windows source archive: the application less its exclusions, Shared only as included."""
        result, data = self.committed(None, ["src/Example/packages.lock.json"], ["src", "read me.txt"])
        paths = {entry["path"] for entry in result["files"]}
        prefix = SNAPSHOT.SHARED_SUBMODULE + "/"
        shared = {path[len(prefix):] for path in paths if path.startswith(prefix)}
        application = {path for path in paths if not path.startswith(prefix)}
        self.assertEqual(application, {".gitignore", ".gitmodules", "src/Example/Example.csproj"})
        self.assertEqual(shared, {self.shared_project, "read me.txt"})
        self.assertIn({"path": "src/Example/packages.lock.json", "reason": "left out by the release allowlist"},
                      result["excluded"])
        self.assertIn({"path": "tools/run.sh", "reason": "left out by the release allowlist"},
                      result["submodules"][0]["excluded"])
        self.assertEqual(result["releaseAllowlist"], {"applicationExcluded": ["src/Example/packages.lock.json"],
                                                      "sharedIncluded": ["src", "read me.txt"],
                                                      "applicationFiles": 3, "sharedFiles": 2})
        self.assertEqual(result["submodules"][0]["fileCount"], 2)
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            names = set(archive.getnames())
        self.assertNotIn("nmt/src/Example/packages.lock.json", names)
        self.assertNotIn(f"nmt/{prefix}tools/run.sh", names)
        self.assertIn(f"nmt/{prefix}read me.txt", names)
        plain, _ = self.committed()
        self.assertNotIn("releaseAllowlist", plain)
        self.assertIn("tools/run.sh", {path[len(prefix):] for path in (entry["path"] for entry in plain["files"])
                                       if path.startswith(prefix)})

    def test_release_wildcard_matches_git_archive_at_the_selected_revision(self) -> None:
        """Oregon excludes the function tables but keeps similarly named and unrelated inputs."""
        paths = ["tools/otmatch/functions.csv", "tools/otmatch/functions.coverage-50pct.csv",
                 "tools/otmatch/functions.csv.txt", "tools/other/functions.csv"]
        for name in paths:
            self.write(self.application / name, "fixture\n")
        self.git(self.application, "add", "tools")
        self.commit(self.application)
        candidate = self.git(self.application, "rev-parse", "HEAD").decode().strip()
        self.git(self.application, "rm", paths[-1])
        self.commit(self.application)
        pattern = "tools/otmatch/functions*.csv"
        result, data = self.committed(candidate, [pattern])
        reference = self.git(self.application, "archive", candidate, "--", ".", f":(exclude){pattern}")
        with tarfile.open(fileobj=io.BytesIO(reference)) as archive:
            expected = {item.name for item in archive if item.isfile() and item.name.startswith("tools/")}
        self.assertEqual(expected, set(paths[2:]))
        self.assertEqual(expected, {row["path"] for row in result["files"] if row["path"].startswith("tools/")})
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            self.assertEqual(expected, {p[4:] for p in archive.getnames() if p.startswith("nmt/tools/")})

    def test_commit_and_allowlist_cli_name_a_committed_app_and_portable_paths(self) -> None:
        """The options reach the capture, and a bad selection is refused before anything is written."""
        root = self.tooling_repository()
        candidate = self.git(self.application, "rev-parse", "HEAD").decode().strip()
        script = str(root / "tools/validation/prepare-linux-acceptance.py")
        base = ["--source-only", "--apps", "otv", "nmt", "--committed-app", "nmt",
                "--repository", f"otv={self.application}", "--repository", f"nmt={self.application}"]
        run = subprocess.run([sys.executable, script, "--label", "allowlisted", *base, "--commit", f"nmt={candidate}",
                              "--app-exclude", "nmt=src/Example/packages.lock.json", "--shared-include", "nmt=src"],
                             capture_output=True)
        self.assertEqual(0, run.returncode, run.stderr.decode(errors="replace"))
        manifest = json.loads((root / "TestOutput/linux-acceptance/allowlisted/source-manifest.json").read_text())
        self.assertEqual(manifest["sources"]["nmt"]["selectedCommit"], candidate)
        self.assertEqual(manifest["sources"]["nmt"]["releaseAllowlist"]["sharedIncluded"], ["src"])
        self.assertNotIn("releaseAllowlist", manifest["sources"]["otv"])
        refused = [["--commit", f"otv={candidate}"], ["--commit", "nmt=abc123"],
                   ["--commit", f"nmt={candidate}", "--commit", f"nmt={candidate}"],
                   ["--app-exclude", "nmt=../outside"], ["--shared-include", "nmt=C:/absolute"],
                   ["--app-exclude", "nmt=src\\Example"], ["--app-exclude", "src/Example"]]
        for index, extra in enumerate(refused):
            label = "refused-" + str(index)
            with self.subTest(arguments=extra):
                run = subprocess.run([sys.executable, script, "--label", label, *base, *extra], capture_output=True)
                self.assertNotEqual(0, run.returncode)
                self.assertFalse((root / "TestOutput/linux-acceptance" / label).exists())

    @unittest.skipIf(sys.platform == "win32", "The real Bash prepare harness runs in the Linux test pass.")
    def test_bash_prepare_public_config_and_package_phase_refusal(self) -> None:
        """Exercise actual source-only preparation, refusal and Full/serial flags with a non-SDK stub."""
        self.write(self.module / "build/compiler-serial.rsp", "/parallel-\n")
        self.git(self.module, "add", ".")
        self.commit(self.module)
        self.git(self.application, "add", SNAPSHOT.SHARED_SUBMODULE)
        source, data = self.capture()
        program = self.root / "bash-program"
        script = program / "tools/validation/linux-acceptance.sh"
        script.parent.mkdir(parents=True)
        shutil.copyfile(HERE / "linux-acceptance.sh", script)
        output = program / "TestOutput/linux-acceptance/fixture"
        output.mkdir(parents=True)
        stream = io.BytesIO()
        with tarfile.open(fileobj=stream, mode="w") as archive:
            with tarfile.open(fileobj=io.BytesIO(data)) as original:
                for member in original:
                    archive.addfile(member, original.extractfile(member))
            helper = (HERE / "verify-source-snapshot.py").read_bytes()
            digest = SNAPSHOT.add_bytes(archive, "validation/verify-source-snapshot.py", helper)
        (output / "source.tar").write_bytes(stream.getvalue())
        manifest = {"label": "fixture", "dependencyMode": "source-only", "packages": [],
                    "sources": {"otv": source, "validation": {"files": [{"path": "verify-source-snapshot.py", "sha256": digest}]}},
                    "archiveSha256": hashlib.sha256(stream.getvalue()).hexdigest(), "externalCorpora": {}, "externalFixtures": {}}
        self.write(output / "source-manifest.json", json.dumps(manifest))
        cache = self.root / "cache"
        sdk = cache / "dotnet/dotnet"
        self.write(sdk, '#!/bin/sh\nif [ "$1" = --info ]; then echo "synthetic SDK receipt"; else exit 97; fi\n')
        sdk.chmod(0o755)
        environment = {**os.environ, "MULTITOOL_ACCEPTANCE_CACHE_ROOT": str(cache)}
        prepare = subprocess.run(["bash", str(script), "fixture", "prepare"], env=environment, capture_output=True)
        self.assertEqual(0, prepare.returncode, prepare.stderr.decode(errors="replace"))
        config = (cache / "fixture/NuGet.Config").read_text()
        self.assertIn(VERIFY.PUBLIC_SOURCE, config)
        self.assertNotIn('key="local"', config)
        self.assertFalse((cache / "fixture/otv/Sample").exists())
        consumer = subprocess.run(["bash", str(script), "fixture", "consumer"], env=environment, capture_output=True)
        self.assertEqual(2, consumer.returncode, consumer.stderr.decode(errors="replace"))
        self.assertIn(b"historical compatibility gates", consumer.stderr)

        arguments = self.root / "stub-arguments.txt"
        self.write(sdk, '#!/bin/sh\n'
                   'printf "%s\\n" "$@" > "$MULTITOOL_STUB_ARGUMENTS"\n'
                   'if [ "$1" = restore ]; then exit 0; fi\nexit 97\n')
        policy = subprocess.run(["bash", str(script), "fixture", "shared"],
                                env={**environment, "MULTITOOL_STUB_ARGUMENTS": str(arguments)}, capture_output=True)
        self.assertEqual(97, policy.returncode, policy.stderr.decode(errors="replace"))
        actual = arguments.read_text().splitlines()
        self.assertEqual("build", actual[0])
        for value in ("-m:1", "-nodeReuse:false", "-p:AnalyzerProfile=Full", "-p:UseSharedCompilation=false", "-p:BuildInParallel=false"):
            self.assertIn(value, actual)
        self.assertNotIn("-m:2", actual)
        self.assertIn("-p:CompilerResponseFile=" + str(cache / "fixture/otv/shared/Multitool.Shared/build/compiler-serial.rsp"), actual)


if __name__ == "__main__":
    unittest.main()
