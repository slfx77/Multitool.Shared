"""Unit tests for the delivery folder: the manifest, the archives, the Linux tar and the checks of 2.7.

The folder checks run on a small synthetic delivery made in a temporary directory; no git, no build, no process.
WindowsSourceTests alone start git, on two small repositories it makes in a temporary directory (no network).
"""
from __future__ import annotations

import base64
import contextlib
import gzip
import hashlib
import importlib.util
import io
import json
import os
import shutil
import struct
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile
from unittest.mock import patch
from pathlib import Path

HERE = Path(__file__).resolve().parent
SPEC = importlib.util.spec_from_file_location("rehearsal_delivery", HERE / "rehearsal_delivery.py")
delivery = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = delivery
SPEC.loader.exec_module(delivery)
TABLE = json.loads((HERE / "rehearsal-links.json").read_text(encoding="utf-8"))

COMMIT = "7911c0bd27f2fcc3af58efe27875b16ac7a91158"
SHARED = "13a8342cd84d805780ebdb27589b6ccc335ebd14"


def entry(path: str, data: bytes) -> dict:
    return {"path": path, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}


def pe(machine: int = 0x8664) -> bytes:
    head = bytearray(0x100)
    head[:2] = b"MZ"
    struct.pack_into("<I", head, 0x3C, 0x80)
    head[0x80:0x84] = b"PE\0\0"
    struct.pack_into("<H", head, 0x84, machine)
    return bytes(head)


def elf(machine: int = 0x3E, bits: int = 2) -> bytes:
    head = bytearray(64)
    head[:6] = b"\x7fELF" + bytes([bits, 1])
    struct.pack_into("<H", head, 18, machine)
    return bytes(head)


IDENTITY = {"application": "NeversoftMultitool", "version": "1.3.4", "commits": {"application": COMMIT, "shared": SHARED},
            "sdk": {"windows": "10.0.401", "linux": "10.0.401"}, "tools": {"git": "2.56.0.windows.4"}}
ENTRIES = [entry("source/NeversoftMultitool-7911c0bd.tar.gz", b"archive"),
           entry("NeversoftMultitool-GUI/win-x64/NeversoftMultitool.exe", b"MZ gui"),
           entry("NeversoftMultitool-CLI/linux-x64/NeversoftMultitool", b"\x7fELF cli")]


class RuntimePackTests(unittest.TestCase):
    """Runtime documents come from release programs and their exact NuGet archives."""

    def setUp(self):
        self.rt = delivery.runtime
        self.rid = "linux-x64"
        self.target = f".NETCoreApp,Version=v10.0/{self.rid}"
        self.package = f"Microsoft.NETCore.App.Runtime.{self.rid}"
        self.key = f"runtimepack.{self.package}/10.0.12"
        self.deps = {"runtimeTarget": {"name": self.target}, "targets": {self.target: {self.key: {}}},
                     "libraries": {self.key: {"type": "runtimepack"}}}
        self.config = {"runtimeOptions": {"includedFrameworks": [{"name": "Microsoft.NETCore.App",
                                                                 "version": "10.0.12"}]}}
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)

    def bundle(self):
        start = 8 + len(self.rt.MARKER)
        a, b = json.dumps(self.deps).encode(), json.dumps(self.config).encode()
        return (struct.pack("<q", start + len(a + b)) + self.rt.MARKER + a + b
                + struct.pack("<IIIb1s5q", 6, 0, 2, 1, b"x", start, len(a), start + len(a), len(b), 0))

    def test_metadata_spans_must_precede_the_bundle_header(self):
        data = self.bundle()
        self.assertEqual(self.rt.embedded_documents(data), [self.deps, self.config])
        for bad in (data[:-1], data[:-40] + struct.pack("<q", len(data)) + data[-32:], b"no bundle"):
            with self.assertRaises(ValueError):
                self.rt.embedded_documents(bad)

    def test_reject_wrong_rid_inactive_pack_or_different_framework_version(self):
        with self.assertRaisesRegex(ValueError, "platform"):
            self.rt.runtime_packs(self.deps, self.config, "win-x64")
        self.config["runtimeOptions"]["includedFrameworks"][0]["version"] = "10.0.11"
        with self.assertRaisesRegex(ValueError, "metadata mismatch"):
            self.rt.runtime_packs(self.deps, self.config, self.rid)
        self.deps["targets"][self.target].clear()
        with self.assertRaisesRegex(ValueError, "inactive"):
            self.rt.runtime_packs(self.deps, self.config, self.rid)

    def test_source_archive_and_offline_coverage(self):
        import base64
        import zipfile

        folder = self.root / "cache" / self.package.lower() / "10.0.12"
        folder.mkdir(parents=True)
        archive = folder / f"{self.package.lower()}.10.0.12.nupkg"
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("runtime.nuspec", f"<package><metadata><id>{self.package}</id>"
                       "<version>10.0.12</version></metadata></package>")
            z.writestr("LICENSE.TXT", b"license\r\n")
            z.writestr("THIRD-PARTY-NOTICES.TXT", b"notices\n")
        archive.with_suffix(".nupkg.sha512").write_bytes(base64.b64encode(hashlib.sha512(archive.read_bytes()).digest()))
        program = dict(platform=self.rid, folder="app-CLI", id="linux", exe="app")
        exe = self.root / program["folder"] / self.rid / "app"
        exe.parent.mkdir(parents=True)
        exe.write_bytes(self.bundle())
        for name, content in self.rt.materials(self.root, [program], self.root / "cache").items():
            destination = self.root / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(content)
        archive.write_bytes(b"wrong")
        with self.assertRaisesRegex(ValueError, "file hash mismatch"):
            self.rt.materials(self.root, [program], self.root / "cache")
        self.assertEqual(self.rt.findings(self.root, [program]), [])
        license_path = self.root / "notices/runtime" / self.package / "10.0.12/LICENSE.TXT"
        self.assertEqual(license_path.read_bytes(), b"license\r\n")
        license_path.unlink()
        self.assertTrue(self.rt.findings(self.root, [program]))

    def test_desktop_and_projection_packs_keep_their_own_identities(self):
        packs = self.rt.required_texts
        self.assertEqual(packs("Microsoft.WindowsDesktop.App.Runtime.win-x64"), ("LICENSE",))
        self.assertEqual(packs("Microsoft.Windows.SDK.NET.Ref"), ())
        with self.assertRaisesRegex(ValueError, "unreviewed"):
            packs("New.Pack")


class ManifestTests(unittest.TestCase):
    def test_manifest_is_sorted_and_totalled(self):
        manifest = delivery.build_manifest(ENTRIES, IDENTITY, [{"link": "nmt.publish-gui", "dotnet": "dotnet publish"}],
                                           [{"id": "nmt.publish-gui", "status": "pass"}])
        self.assertEqual([item["path"] for item in manifest["files"]], sorted(item["path"] for item in ENTRIES))
        self.assertEqual(manifest["totals"], {"files": 3, "bytes": sum(item["bytes"] for item in ENTRIES)})
        self.assertEqual((manifest["commits"], manifest["sdk"]["windows"]), ({"application": COMMIT, "shared": SHARED}, "10.0.401"))
        self.assertEqual(manifest, delivery.build_manifest(list(reversed(ENTRIES)), IDENTITY, manifest["commands"], manifest["links"]))

    def test_manifest_refuses_bad_input(self):
        bad = [
            [*ENTRIES, entry("MANIFEST.json", b"{}")],
            [*ENTRIES, entry("source/neversoftmultitool-7911C0BD.tar.gz", b"x")],
            [entry("../outside.txt", b"x")], [entry("C:/absolute.txt", b"x")], [entry("a\\b.txt", b"x")],
            [{"path": "a.txt", "bytes": 1, "sha256": "ABC"}],
        ]
        for entries in bad:
            with self.assertRaises(ValueError):
                delivery.build_manifest(entries, IDENTITY, [], [])
        with self.assertRaises(ValueError):
            delivery.build_manifest(ENTRIES, {**IDENTITY, "commits": {"application": "7911c0bd"}}, [], [])
        with self.assertRaises(ValueError):
            delivery.build_manifest(ENTRIES, {**IDENTITY, "commits": {"application": COMMIT, "shared": None}}, [], [])
        with self.assertRaises(ValueError):
            delivery.build_manifest(ENTRIES, {**IDENTITY, "sdk": {"windows": ""}}, [], [])

    def test_compare_names_missing_extra_and_changed(self):
        manifest = delivery.build_manifest(ENTRIES, IDENTITY, [], [])
        self.assertEqual(delivery.compare_manifest(manifest, [*ENTRIES, entry("MANIFEST.json", b"{}")]),
                         {"missing": [], "extra": [], "changed": []})
        now = [ENTRIES[0], entry(ENTRIES[1]["path"], b"MZ other"), entry("leftover.log", b"x")]
        self.assertEqual(delivery.compare_manifest(manifest, now),
                         {"missing": ["NeversoftMultitool-CLI/linux-x64/NeversoftMultitool"], "extra": ["leftover.log"],
                          "changed": ["NeversoftMultitool-GUI/win-x64/NeversoftMultitool.exe"]})


class ArchiveTests(unittest.TestCase):
    def test_commit_id_is_read_from_plain_and_gzip_tar(self):
        plain = delivery.make_tar([("NeversoftMultitool-7911c0bd/README.md", b"x")], COMMIT)
        self.assertEqual(delivery.tar_commit_id(io.BytesIO(plain)), COMMIT)
        self.assertEqual(delivery.tar_commit_id(io.BytesIO(gzip.compress(plain, mtime=0))), COMMIT)

    def test_archive_without_a_commit_header(self):
        self.assertIsNone(delivery.tar_commit_id(io.BytesIO(delivery.make_tar([("a/b.txt", b"x")]))))
        self.assertIsNone(delivery.tar_commit_id(io.BytesIO(delivery.make_tar([("a/b.txt", b"x")], "not-a-commit"))))

    def test_member_summary_and_prefix(self):
        data = delivery.make_tar([("App-7911c0bd/a.cs", b"12"), ("App-7911c0bd/shared/Multitool.Shared/b.cs", b"345"), ("stray.txt", b"6")], COMMIT)
        self.assertEqual(delivery.tar_member_summary(io.BytesIO(data), "App-7911c0bd/"),
                         {"files": 3, "bytes": 6, "outside_prefix": ["stray.txt"]})

    def test_linux_tar_modes_follow_the_guest_list(self):
        executable = {"NeversoftMultitool"}
        self.assertEqual(delivery.linux_tar_mode("NeversoftMultitool", executable), 0o755)
        self.assertEqual(delivery.linux_tar_mode("LICENSE.md", executable), 0o644)

    def test_archive_plan_shares_one_prefix_and_names_each_pin(self):
        bmt = next(app for app in TABLE["apps"] if app["key"] == "bmt")
        commits = {"application": "f28ba3d9d432fe897ab7570150a47b8d38c9ab55", "shared": SHARED,
                   "ddxconv": "ef1ca6494b1ac08d89eac7a3ab5fb465e060276b"}
        plan = delivery.archive_plan(bmt, commits, "C:/dev/Multitool/BethesdaMultitool")
        self.assertEqual([item["file"] for item in plan], [
            "source/BethesdaMultitool-f28ba3d9.tar.gz", "source/BethesdaMultitool-f28ba3d9.shared-13a8342c.tar.gz",
            "source/BethesdaMultitool-f28ba3d9.ddxconv-ef1ca649.tar.gz"])
        self.assertEqual([item["prefix"] for item in plan], ["BethesdaMultitool-f28ba3d9/", "BethesdaMultitool-f28ba3d9/shared/Multitool.Shared/",
                                                             "BethesdaMultitool-f28ba3d9/src/DDXConv/"])
        self.assertEqual(plan[2]["repository"], "C:/dev/Multitool/BethesdaMultitool/src/DDXConv")
        text = delivery.application_source_text(bmt, {"commits": commits, "sdk": {"windows": "10.0.401"}}, TABLE)
        self.assertIn("tar -xzf BethesdaMultitool-f28ba3d9.ddxconv-ef1ca649.tar.gz -C BethesdaMultitool-src", text)
        self.assertIn("dotnet restore BethesdaMultitool.slnx --locked-mode --configfile NuGet.Config", text)
        self.assertIn("-p:Platform=x64", text)
        self.assertIn("dotnet restore src/DDXConv/DDXConv/DDXConv.csproj --runtime win-x64 --locked-mode", text)
        self.assertIn("MultitoolDdxRevision=" + commits["ddxconv"], text)
        self.assertIn("MultitoolSharedRevision=" + commits["shared"], text)
        self.assertIn("MultitoolAppRevision=" + commits["application"], text)
        self.assertIn("Resolve-Path ../../ArchiveRevisions.targets", text)
        publishes = [line for line in text.split("```powershell")[1].split("```")[0].splitlines() if line.startswith("dotnet publish")]
        self.assertEqual(len(publishes), 3)
        for line in publishes:
            self.assertIn("@stamp", line)
            self.assertEqual("-p:WindowsAppSDKSelfContained=false" in line, "-CLI/" not in line)
            self.assertEqual("-p:PublishSingleFile=false" in line, "-CLI/" not in line)
        self.assertIn("out/BethesdaAudioTranscriber/win-x64", text)

    def test_linux_rebuild_restores_the_locked_graph_and_stamps_each_archive(self):
        for app in TABLE["apps"]:
            with self.subTest(app=app["key"]):
                commits = {"application": "a" * 40, "shared": SHARED}
                if app["key"] == "bmt":
                    commits["ddxconv"] = "d" * 40
                identity = {"commits": commits, "sdk": {"windows": "10.0.401", "linux": "10.0.402"}}
                text = delivery.application_source_text(app, identity, TABLE)
                self.assertIn("Bash with .NET SDK 10.0.402", text)
                script = text.split("```bash")[1].split("```")[0]
                self.assertIn(f"cd {app['name']}-src/{app['name']}-aaaaaaaa", script)
                self.assertIn(f"dotnet restore {app['project']} --locked-mode --configfile NuGet.Config", script)
                self.assertIn("-p:EnableWindowsTargeting=true", script)
                self.assertIn("-p:MultitoolAppRevision=" + commits["application"], script)
                self.assertIn("-p:MultitoolSharedRevision=" + SHARED, script)
                self.assertIn("$PWD/../../ArchiveRevisions.targets", script)
                self.assertEqual("-p:MultitoolDdxRevision=" in script, app["key"] == "bmt")
                self.assertEqual("-p:BuildTestsOnly=true" in script, app["key"] == "bmt")
                self.assertEqual("-p:PublishSingleFile=true" in script, app["key"] in ("otv", "bmt"))
                self.assertIn(f"dotnet publish {app['project']} -f net10.0 -r linux-x64 --self-contained true --no-restore", script)
                self.assertIn(f"out/{app['name']}-CLI/linux-x64", script)
                self.assertNotIn("win-x64", script)

    def test_left_out_paths_reach_both_archive_runs_and_the_source_note(self):
        # The owner's answer of November 24 (licensing question 5): the archive leaves these out; Shared's keeps all.
        otv = next(app for app in TABLE["apps"] if app["key"] == "otv")
        commits = {"application": "59786f7" + "0" * 33, "shared": SHARED}
        plan = delivery.archive_plan(otv, commits, "C:/dev/Multitool/OTWINRe")
        self.assertIn("src/otwin", plan[0]["exclude"])
        self.assertIn("docs/recovery", plan[0]["exclude"])
        self.assertEqual(plan[1].get("exclude") or [], [])
        specs = delivery.archive_pathspecs(plan[0])
        self.assertEqual(specs[:2], ["--", "."])
        self.assertIn(":(exclude)src/otwin", specs)
        self.assertEqual(delivery.archive_pathspecs(plan[1]), [])
        text = delivery.application_source_text(otv, {"commits": commits, "sdk": {"windows": "10.0.401"}}, TABLE)
        self.assertIn("## Left out", text)
        self.assertIn("- `src/otwin`", text)
        self.assertIn("less the paths left out above.", text)
        awe = next(app for app in TABLE["apps"] if app["key"] == "awe")
        awe_text = delivery.application_source_text(awe, {"commits": commits, "sdk": {"windows": "10.0.401"}}, TABLE)
        self.assertNotIn("## Left out", awe_text)
        self.assertNotIn("## Shared paths", awe_text)

    def test_nmt_shared_archive_takes_only_nmts_own_inputs(self):
        # Neversoft's note of December 2, 20:35: NMT's own archiver names its Shared inputs; the PSX validation PNG
        # under docs/validation/images is not one of them.
        nmt = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        commits = {"application": "faad7ac45f1b06814c53823acdd15a1eb1fce938", "shared": SHARED}
        plan = delivery.archive_plan(nmt, commits, "C:/dev/Multitool/NeversoftMultitool")
        self.assertEqual(plan[0].get("include") or [], [])
        specs = delivery.archive_pathspecs(plan[1])
        self.assertEqual(specs[0], "--")
        self.assertNotIn(".", specs)
        self.assertIn("src/Slfx77.Multitool.Core", specs)
        self.assertNotIn("docs", specs)
        self.assertFalse(any(spec.startswith("docs/validation") for spec in specs))
        self.assertIn(":(exclude)tools/reverse-engineering/ps2/vu_disasm.py", delivery.archive_pathspecs(plan[0]))
        text = delivery.application_source_text(nmt, {"commits": commits, "sdk": {"windows": "10.0.401"}}, TABLE)
        self.assertIn("## Shared paths", text)
        self.assertIn("- `third_party/Win2D`", text)
        self.assertIn("less the paths left out above and with only the Shared paths above.", text)

    def test_source_lists_are_read_from_the_committed_archiver_without_running_it(self):
        nmt = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        exclusions = ", ".join(repr(path) for path in nmt["source_exclude"])
        inputs = ", ".join(repr(path) for path in nmt["shared_include"])
        same = f"import os\nAPP_EXCLUSIONS = ({exclusions},)\nSHARED_INPUTS = (\n    {inputs},\n)\nos.remove('never')\n"
        self.assertEqual(delivery.source_list_findings(nmt, same), [])
        fewer = same.replace(", 'tools/scripts/NOTICE.md'", "")
        self.assertNotEqual(fewer, same)
        findings = delivery.source_list_findings(nmt, fewer)
        self.assertEqual(len(findings), 1)
        self.assertIn("only in the table ['tools/scripts/NOTICE.md']", findings[0])
        self.assertIn("assigns no list of strings to SHARED_INPUTS", delivery.source_list_findings(nmt, "APP_EXCLUSIONS = ()\n")[1])
        self.assertIsNone(delivery.committed_list("SHARED_INPUTS = tuple(sorted(x))\n", "SHARED_INPUTS"))

    def test_selected_shader_source_paths_are_planned_and_checked(self):
        source = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        extras = {**source["shared_include_if_present"], "active": True}
        app = {**source, "shared_include_if_present": extras}
        lists = (f"APP_EXCLUSIONS = {source['source_exclude']!r}\n"
                 f"SHARED_INPUTS = {source['shared_include']!r}\n")
        self.assertIn(extras["source_list"], delivery.source_list_findings(app, lists)[0])
        self.assertEqual(delivery.source_list_findings(app, lists + f"{extras['source_list']} = {extras['paths']!r}"), [])
        archives = delivery.archive_plan(app, {"application": "a" * 40, "shared": SHARED}, "NMT")
        self.assertEqual(archives[1]["include"], source["shared_include"] + extras["paths"])


class NoticeTests(unittest.TestCase):
    LOCK = {"version": 2, "dependencies": {
        "net10.0": {"Pfim": {"type": "Direct", "resolved": "0.11.2"}, "Slfx77.Multitool.Core": {"type": "Project"}},
        "net10.0-windows10.0.19041": {"Microsoft.WindowsAppSDK": {"type": "Direct", "resolved": "2.4.0"},
                                      "Microsoft.Web.WebView2": {"type": "Transitive", "resolved": "1.0.3967.48"}}}}

    def test_matching_notices_have_no_findings(self):
        files = ["LICENSES/nuget/pfim/0.11.2/NOTICE.txt", "LICENSES/nuget/microsoft.windowsappsdk/2.4.0/license.txt",
                 "LICENSES/nuget/microsoft.windowsappsdk/2.4.0/other.txt", "LICENSES/LGPL-2.1-or-later.txt", "LICENSE.md",
                 "LICENSES/nuget/NOTICE-SOURCES.json"]
        self.assertEqual(delivery.notice_version_findings(self.LOCK, files), [])

    def test_stale_and_unlocked_notices_are_named(self):
        files = ["LICENSES/nuget/microsoft.web.webview2/1.0.3719.77/LICENSE.txt",
                 "LICENSES/nuget/microsoft.netcore.app.runtime.win-x64/10.0.12/LICENSE.TXT"]
        self.assertEqual(delivery.notice_version_findings(self.LOCK, files), [
            "microsoft.netcore.app.runtime.win-x64 10.0.12: a notice is shipped but the package is not in the lock",
            "microsoft.web.webview2: notice is for 1.0.3719.77, the lock resolves 1.0.3967.48"])

    def test_merged_locks_keep_every_framework(self):
        other = {"dependencies": {"net10.0": {"MeltySynth": {"type": "Direct", "resolved": "2.4.1"}}}}
        merged = delivery.merge_locks([self.LOCK, other])
        self.assertEqual(delivery.locked_versions(merged)["meltysynth"], {"2.4.1"})
        self.assertEqual(delivery.locked_versions(merged)["pfim"], {"0.11.2"})

    def test_promised_and_forbidden(self):
        otv = next(app for app in TABLE["apps"] if app["key"] == "otv")
        gui, cli = delivery.programs(otv)[0], delivery.programs(otv)[1]
        self.assertIn("DISTRIBUTION-NOTICE.md", delivery.promised_notices(otv, gui))
        self.assertNotIn("DISTRIBUTION-NOTICE.md", delivery.promised_notices(otv, cli))
        found = delivery.forbidden_findings(["midi", "midi/gm.dls", "a/.git", "Sample", "x.nupkg", "keep.txt"],
                                            [*TABLE["delivery"]["forbidden_everywhere"], *otv["forbidden"]])
        self.assertEqual(found, ["must not be delivered: Sample", "must not be delivered: a/.git", "must not be delivered: midi/gm.dls",
                                 "must not be delivered: x.nupkg"])
        bmt = next(app for app in TABLE["apps"] if app["key"] == "bmt")
        transcriber = delivery.programs(bmt)[3]
        self.assertEqual(delivery.promised_notices(bmt, transcriber), ["LICENSE", "THIRD_PARTY_LICENSES"])
        self.assertEqual(delivery.promised_notices(bmt, transcriber, assembled=False), [])
        self.assertTrue(delivery.is_notice("LICENSES/nuget/pfim/0.11.2/NOTICE.txt") and delivery.is_notice("GeneralUser-GS/LICENSE.txt"))
        self.assertFalse(delivery.is_notice("BethesdaMultitool.dll"))

    def test_windows_notices_allow_case_difference_but_linux_notices_require_the_promised_path(self):
        bmt = next(app for app in TABLE["apps"] if app["key"] == "bmt")
        for program in delivery.programs(bmt)[:3]:
            notices = delivery.promised_notices(bmt, program)
            changed = [name for name in notices if name.startswith("licenses/")]
            self.assertTrue(changed)
            actual = [name.replace("licenses/", "LICENSES/", 1) if name in changed else name for name in notices]
            with self.subTest(platform=program["platform"]):
                self.assertEqual(delivery.missing_promised_notices(bmt, program, actual),
                                 changed if program["platform"] == "linux-x64" else [])


class WebViewPublishTests(unittest.TestCase):
    """A matching version label alone is insufficient for the loose browser SDK."""

    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        self.project = root / "App.csproj"
        self.exe = root / "out" / "App.exe"
        self.cache = root / "cache"
        self.version = "1.0.3967.48"
        package = "Microsoft.Web.WebView2"
        relative = f"{package.lower()}/{self.version}"
        folder = self.cache / relative
        folder.mkdir(parents=True)
        self.archive = folder / f"{package.lower()}.{self.version}.nupkg"
        self.notice = self.exe.parent / "LICENSES/nuget" / relative
        self.notice.mkdir(parents=True)
        with zipfile.ZipFile(self.archive, "w") as sdk:
            sdk.writestr("Sdk.nuspec", "<package><metadata>"
                         f"<id>{package}</id><version>{self.version}</version></metadata></package>")
            for member in delivery.WEBVIEW_FILES:
                data = member.encode() + b"\n"
                sdk.writestr(member, data)
                if member.endswith(".txt"):
                    (self.notice / member).write_bytes(data.replace(b"\n", b"\r\n"))
                else:
                    (self.exe.parent / Path(member).name).write_bytes(data)
        digest = base64.b64encode(hashlib.sha512(self.archive.read_bytes()).digest())
        self.archive.with_suffix(".nupkg.sha512").write_bytes(digest)
        self.metadata = folder / ".nupkg.metadata"
        self.metadata.write_text(json.dumps({"contentHash": "lock-value"}))
        tfm = "net10.0-windows10.0.19041/win-x64"
        self.project.with_name("packages.lock.json").write_text(json.dumps({"dependencies": {
            tfm: {package: {"resolved": self.version, "contentHash": "lock-value"}}}}))
        self.deps = self.exe.with_suffix(".deps.json")
        key = f"{package}/{self.version}"
        self.deps.write_text(json.dumps({"runtimeTarget": {"name": tfm}, "targets": {tfm: {key: {}}},
                                         "libraries": {key: {"sha512": "sha512-lock-value"}}}))

    def check(self, build=None):
        return delivery.check_webview_package(self.project, self.exe, self.cache, build)

    def test_projection_inputs_and_precompiled_outputs_are_separate(self):
        result = self.check()
        self.assertEqual(len(result["dll_sha256"]), 3)
        self.assertFalse(result["ready_to_run"])
        path = self.exe.parent / "Microsoft.Web.WebView2.Core.Projection.dll"
        build = self.project.parent / "bin/x64/Release"
        compiled = self.project.parent / "obj/x64/Release/R2R"
        build.mkdir(parents=True)
        compiled.mkdir(parents=True)
        shutil.copyfile(path, build / path.name)
        path.write_bytes(b"precompiled")
        shutil.copyfile(path, compiled / path.name)
        self.assertTrue(self.check(build)["ready_to_run"])
        with self.assertRaisesRegex(ValueError, "Projection.dll differs"):
            self.check()
        path.write_bytes(b"stale")
        with self.assertRaisesRegex(ValueError, "ReadyToRun output"):
            self.check(build)
        (build / path.name).write_bytes(b"wrong origin")
        with self.assertRaisesRegex(ValueError, "ReadyToRun input"):
            self.check(build)

    def test_reject_changed_sdk_files_and_texts(self):
        for folder in (self.exe.parent, self.notice):
            for file in folder.iterdir():
                if file.is_file() and file != self.deps:
                    with self.subTest(name=file.name):
                        before = file.read_bytes()
                        file.write_bytes(before + b"changed")
                        with self.assertRaisesRegex(ValueError, "differs from Microsoft.Web.WebView2"):
                            self.check()
                        file.write_bytes(before)

    def test_manifest_content_hash_and_package_digest_are_all_checked(self):
        graph = self.deps.read_text()
        self.deps.write_text(graph.replace(self.version, "1.0.3719.77"))
        with self.assertRaisesRegex(ValueError, "dependency manifest"):
            self.check()
        self.deps.write_text(graph)
        self.metadata.write_text('{"contentHash":"different"}')
        with self.assertRaisesRegex(ValueError, "metadata differs"):
            self.check()
        self.metadata.write_text('{"contentHash":"lock-value"}')
        self.archive.write_bytes(self.archive.read_bytes() + b"change")
        with self.assertRaisesRegex(ValueError, "file hash mismatch"):
            self.check()


class BinaryTests(unittest.TestCase):
    def test_executable_kinds(self):
        self.assertEqual(delivery.executable_kind(pe(0x8664)), "pe-x64")
        self.assertEqual(delivery.executable_kind(pe(0x014C)), "pe-other")
        self.assertEqual(delivery.executable_kind(elf(0x3E)), "elf-x64")
        self.assertEqual(delivery.executable_kind(elf(0xB7)), "elf-other")
        self.assertEqual(delivery.executable_kind(elf(0x3E, bits=1)), "elf-other")
        self.assertEqual(delivery.executable_kind(b"MZ" + bytes(0x60)), "mz-without-pe")
        self.assertEqual(delivery.executable_kind(b"#!/bin/sh\n"), "unknown")
        self.assertEqual(delivery.executable_kind(b""), "unknown")

    def test_shader_sidecars_must_match_the_build_including_their_fingerprint(self):
        with tempfile.TemporaryDirectory() as temporary:
            build, output = Path(temporary) / "build", Path(temporary) / "publish"
            build.mkdir()
            output.mkdir()
            app = delivery.app_entry(TABLE, "bmt")
            name = "BethesdaMultitool.Shaders.dxbcpack"
            pack = b"BMTDXBC1\x01\0\0\0" + bytes(32) + b"entry"
            neutral = b"MTSHPACK\x02\0\0\0" + b"entry"
            check = lambda: delivery.shader_pack_findings(app, "gui", build, output)
            self.assertEqual(2, len(check()[1]))
            for folder in (build, output):
                (folder / "neutral.shaderpack").write_bytes(neutral)
            self.assertEqual(({"neutral.shaderpack": hashlib.sha256(neutral).hexdigest()}, []),
                             delivery.shader_pack_findings(app, "cli", build, output))
            (build / name).write_bytes(pack)
            self.assertIn("missing from publish", check()[1][0])
            (output / name).write_bytes(pack)
            self.assertEqual([], check()[1])
            (output / name).write_bytes(pack[:12] + b"X" + pack[13:])
            self.assertIn("published bytes differ", check()[1][0])
            for folder in (build, output):
                (folder / name).write_bytes(b"")
            self.assertIn("empty shader pack", check()[1][0])

    def test_neutral_pack_is_required_only_on_the_three_consuming_apps(self):
        with tempfile.TemporaryDirectory() as temporary:
            for app in TABLE["apps"]:
                for program in ("gui", "cli"):
                    _, failures = delivery.shader_pack_findings(app, program, Path(temporary), Path(temporary))
                    self.assertEqual(app["key"] != "otv", any("neutral.shaderpack" in f for f in failures))
                    self.assertEqual(app["key"] == "bmt" and program == "gui",
                                     any("dxbcpack" in f for f in failures))

    def test_commit_in_the_product_version(self):
        self.assertEqual(delivery.version_commit("1.3.4+" + COMMIT), COMMIT)
        self.assertEqual(delivery.version_commit("1.0.0+" + COMMIT.upper()), COMMIT)
        for value in (None, "", "1.3.4", "1.3.4+7911c0bd", "1.3.4+local"):
            self.assertIsNone(delivery.version_commit(value))

    @unittest.skipUnless(os.name == "nt", "version resources are read through version.dll")
    def test_product_version_of_a_real_windows_file(self):
        version = delivery.product_version(Path(sys.executable))
        self.assertTrue(version and version[0].isdigit(), version)
        with tempfile.TemporaryDirectory() as folder:
            plain = Path(folder) / "plain.dll"
            plain.write_bytes(pe())
            self.assertIsNone(delivery.product_version(plain))

    def test_shared_versions_before_bundling_and_in_loose_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            build, publish = Path(tmp) / "build", Path(tmp) / "publish"
            build.mkdir()
            publish.mkdir()
            name = "Slfx77.Multitool.Core.dll"
            self.assertTrue(delivery.shared_module_versions(build, publish, COMMIT)[1])
            (build / name).touch()
            (build / "Unrelated.dll").touch()
            with patch.object(delivery, "product_version", return_value="1.0+" + COMMIT):
                versions, failures = delivery.shared_module_versions(build, publish, COMMIT)
                self.assertEqual(failures, [])
                self.assertEqual(versions, {"build": {name: "1.0+" + COMMIT}, "publish": {}})
            (publish / name).touch()
            wrong = "0" * 40 if COMMIT != "0" * 40 else "1" * 40
            with patch.object(delivery, "product_version", side_effect=["1.0+" + wrong, None]):
                _, failures = delivery.shared_module_versions(build, publish, COMMIT)
                self.assertEqual(len(failures), 2)
                self.assertIn("build " + name, failures[0])
                self.assertIn("publish " + name, failures[1])

    def test_the_assembly_the_log_names(self):
        log = ("  Restore complete.\r\n"
               "  1>Slfx77.Multitool.Core -> C:\\dev\\x\\shared\\bin\\Slfx77.Multitool.Core.dll\r\n"
               "  NeversoftMultitool -> C:\\dev\\Multitool\\NeversoftMultitool\\src\\NeversoftMultitool\\bin\\Release\\net10.0\\win-x64\\NeversoftMultitool.dll\r\n"
               "  NeversoftMultitool -> C:\\delivery\\NeversoftMultitool\\NeversoftMultitool-CLI\\win-x64\\\r\n")
        self.assertEqual(delivery.assembly_from_log(log, "NeversoftMultitool"),
                         "C:\\dev\\Multitool\\NeversoftMultitool\\src\\NeversoftMultitool\\bin\\Release\\net10.0\\win-x64\\NeversoftMultitool.dll")
        self.assertIsNone(delivery.assembly_from_log(log, "OregonTrailViewer"))


class ExportTests(unittest.TestCase):
    def test_guest_lists(self):
        self.assertEqual(delivery.parse_path_list("NeversoftMultitool\n./createdump\n\n"), {"NeversoftMultitool", "createdump"})
        listing = f"{'a' * 64}  NeversoftMultitool\n{'b' * 64} *lib/x.so\nnot a line\n"
        self.assertEqual(delivery.parse_sha256_list(listing), {"NeversoftMultitool": "a" * 64, "lib/x.so": "b" * 64})
        with self.assertRaisesRegex(ValueError, "Duplicate path"):
            delivery.parse_sha256_list(listing + listing)

    def test_export_findings(self):
        guest = {"NeversoftMultitool": "a" * 64, "LICENSE.md": "c" * 64}
        self.assertEqual(delivery.export_findings(guest, dict(guest), {"NeversoftMultitool"}, "NeversoftMultitool", "A" * 64), [])
        findings = delivery.export_findings(guest, {"NeversoftMultitool": "a" * 64, "extra.txt": "d" * 64}, set(),
                                            "NeversoftMultitool", "e" * 64)
        self.assertEqual(findings, ["missing from the copy: LICENSE.md", "not in the guest's list: extra.txt",
                                    "the guest did not mark NeversoftMultitool executable",
                                    f"NeversoftMultitool is not the binary the acceptance ran ({'a' * 64} vs {'e' * 64})"])
        self.assertIn("the acceptance summary records no binary hash",
                      delivery.export_findings(guest, dict(guest), {"NeversoftMultitool"}, "NeversoftMultitool", None))

    def test_windows_export_accepts_unambiguous_directory_case_and_checks_bytes(self):
        guest = {"BethesdaMultitool": "a" * 64, "licenses/MeltySynth/LICENSE.txt": "b" * 64}
        copied = {"BethesdaMultitool": "a" * 64, "LICENSES/MeltySynth/LICENSE.txt": "b" * 64}
        options = ({"BethesdaMultitool"}, "BethesdaMultitool", "a" * 64)
        self.assertTrue(delivery.export_findings(guest, copied, *options))
        self.assertEqual(delivery.export_findings(guest, copied, *options, windows_transport=True), [])
        copied["LICENSES/MeltySynth/LICENSE.txt"] = "c" * 64
        self.assertEqual(delivery.export_findings(guest, copied, *options, windows_transport=True),
                         ["hash differs from the guest's: licenses/MeltySynth/LICENSE.txt"])
        guest["LICENSES/MeltySynth/LICENSE.txt"] = "c" * 64
        self.assertIn("the Linux export contains file paths that differ only by case",
                      delivery.export_findings(guest, copied, *options, windows_transport=True))

    def test_linux_archive_preserves_guest_names_and_modes_after_windows_transport(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            folder = root / "linux-x64"
            (folder / "LICENSES/nuget").mkdir(parents=True)
            (folder / "LICENSES/Notice.txt").write_bytes(b"local license")
            (folder / "LICENSES/nuget/LICENSE.txt").write_bytes(b"package license")
            (folder / "BethesdaMultitool").write_bytes(b"app")
            guest = {"licenses/Notice.txt": delivery.file_sha256(folder / "LICENSES/Notice.txt"),
                     "LICENSES/nuget/LICENSE.txt": delivery.file_sha256(folder / "LICENSES/nuget/LICENSE.txt"),
                     "BethesdaMultitool": delivery.file_sha256(folder / "BethesdaMultitool")}
            archive = root / "bethesda.tar.gz"
            delivery.write_linux_tar(folder, {"BethesdaMultitool", "licenses/Notice.txt"}, archive, "app/", 0,
                                     guest_hashes=guest, windows_transport=True)
            with archive.open("rb") as stream:
                entries = delivery.tar_file_entries(stream, "app/")
            self.assertEqual({name: digest for name, (digest, _) in entries.items()}, guest)
            self.assertEqual(entries["licenses/Notice.txt"][1], 0o755)
            self.assertEqual(entries["LICENSES/nuget/LICENSE.txt"][1], 0o644)
            with self.assertRaisesRegex(ValueError, "differ from the guest's hash inventory"):
                delivery.write_linux_tar(folder, {"BethesdaMultitool"}, archive, "app/", 0, guest_hashes=guest)

    def test_linux_delivery_accepts_only_the_bound_post_export_notice(self):
        guest = {"app": "a" * 64}
        copied = {**guest, "IMAGE-NATIVE-SOURCE.md": "b" * 64}
        self.assertEqual(delivery.linux_archive_paths(copied, guest, windows_transport=False, with_bound_notice=True),
                         {name: name for name in copied})
        for unexpected in ({**copied, "unexpected": "c" * 64}, {**copied, "app": "d" * 64}):
            with self.assertRaisesRegex(ValueError, "differ from the guest's hash inventory"):
                delivery.linux_archive_paths(unexpected, guest, windows_transport=False, with_bound_notice=True)
        with self.assertRaisesRegex(ValueError, "differ from the guest's hash inventory"):
            delivery.linux_archive_paths(copied, guest, windows_transport=False)


def windows_fixture_paths():
    """Model a local drive only at the Windows path-policy boundary for POSIX temporary directories."""
    if os.name == "nt":
        return contextlib.nullcontext()
    check = delivery.delivery_root_findings

    def on_drive(path):
        return "C:" + path if path.startswith("/") and not path.startswith("//") else path

    def check_fixture(root, repositories, synced=()):
        findings = check(on_drive(root), [on_drive(p) for p in repositories], [on_drive(p) for p in synced])
        # Report temporary paths as the fixture sees them, without the synthetic drive.
        return [message.replace(" C:/", " /") for message in findings]

    return patch.object(delivery, "delivery_root_findings", check_fixture)


class RootTests(unittest.TestCase):
    REPOSITORIES = ["C:/dev/Multitool/Multitool.Shared", "C:/dev/Multitool/BethesdaMultitool"]

    def test_sibling_folder_is_accepted(self):
        self.assertEqual(delivery.delivery_root_findings("C:/dev/Multitool/_delivery-20261231", self.REPOSITORIES, ["C:/Users/x/OneDrive"]), [])
        self.assertEqual(delivery.delivery_root_findings(r"D:\Deliveries\Multitool", self.REPOSITORIES), [])

    def test_refused_locations(self):
        inside = delivery.delivery_root_findings(r"C:\dev\Multitool\Multitool.Shared\TestOutput\delivery", self.REPOSITORIES)
        self.assertEqual(inside, ["inside the repository C:/dev/Multitool/Multitool.Shared"])
        self.assertEqual(delivery.delivery_root_findings("C:/dev/Multitool/BethesdaMultitool", self.REPOSITORIES),
                         ["inside the repository C:/dev/Multitool/BethesdaMultitool"])
        self.assertIn("a network path is not this disk", delivery.delivery_root_findings(r"\\nas\share\delivery", self.REPOSITORIES))
        self.assertEqual(delivery.delivery_root_findings("delivery", self.REPOSITORIES), ["an absolute drive path is required"])
        self.assertEqual(delivery.delivery_root_findings("C:/Users/x/OneDrive/Multitool", self.REPOSITORIES, ["C:/Users/x/OneDrive"]),
                         ["inside the synced folder C:/Users/x/OneDrive"])
        self.assertEqual(delivery.delivery_root_findings("C:/dev/Multitool/BethesdaMultitool-mobile", self.REPOSITORIES), [])

    def test_root_entries(self):
        expected = TABLE["delivery"]["root_entries"]
        failures, notes = delivery.root_entry_findings([*expected, ".superseded"], expected)
        self.assertEqual((failures, len(notes)), ([], 1))
        failures, _ = delivery.root_entry_findings(["AweMultitool", "stray.zip"], expected)
        self.assertIn("not expected at the delivery root: stray.zip", failures)
        self.assertIn("missing at the delivery root: BethesdaMultitool", failures)


class SyntheticFolderTests(unittest.TestCase):
    """Build a small application folder the way assemble does, then run the checks of 2.7 on it."""

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.delivery_root = Path(self.temporary.name) / "delivery"
        self.app = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        self.root = self.delivery_root / self.app["name"]
        self.identity = {**IDENTITY, "commits": {"application": COMMIT, "shared": SHARED}}
        self.make_folder()

    def tearDown(self):
        self.temporary.cleanup()

    def write(self, relative: str, data: bytes) -> None:
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def make_folder(self):
        app, name = self.app, self.app["name"]
        for program in delivery.programs(app):
            base = f"{program['folder']}/{program['platform']}/"
            self.write(base + program["exe"], elf() if program["platform"] == "linux-x64" else pe())
            for notice in delivery.promised_notices(app, program):
                self.write(base + notice, b"notice " + notice.encode())
            self.write(base + "LICENSES/nuget/pfim/0.11.2/NOTICE.txt", b"pfim")
        self.write(f"{name}-CLI/linux-x64.executables.txt", f"{app['exe']}\n".encode())
        executables = delivery.parse_path_list((self.root / f"{name}-CLI/linux-x64.executables.txt").read_text())
        delivery.write_linux_tar(self.root / f"{name}-CLI/linux-x64", executables, self.root / f"{name}-CLI/{name}-linux-x64.tar.gz",
                                 f"{name}-linux-x64/", 1764547200)
        for item in delivery.archive_plan(app, self.identity["commits"], ""):
            self.write(item["file"], gzip.compress(delivery.make_tar([(item["prefix"] + "README.md", b"x")], item["commit"]), mtime=0))
        for text in app["texts"]:
            self.write(text, b"text")
        self.write(delivery.REVISION_TARGETS, (HERE / "ArchiveRevisions.targets").read_bytes())
        self.write(delivery.INVENTORY, json.dumps(delivery.licenses.inventory_from_locks([])).encode())
        for relative in ("README.md", "NOTICES.md", "source/APPLICATION-SOURCE.md", "relink/RELINK.md"):
            self.write(relative, b"document")
        entries, _, _ = delivery.walk(self.root)
        manifest = delivery.build_manifest(entries, self.identity, [], [])
        (self.root / "MANIFEST.json").write_text(json.dumps(manifest), encoding="utf-8")

    def check(self, **options):
        return delivery.check_application(self.root, self.app, TABLE, self.identity, **options)

    def test_a_complete_folder_passes(self):
        result = self.check(locks={"dependencies": {"net10.0": {"Pfim": {"type": "Direct", "resolved": "0.11.2"}}}})
        self.assertEqual(result["failures"], [])
        self.assertEqual(result["notes"], ["relink materials absent: the native image library is not bound in this folder"])

    def test_inventory_tracks_archive_parts_named_locks_and_every_use(self):
        plan = delivery.archive_plan(self.app, self.identity["commits"], "")
        lock = json.dumps({"dependencies": {"net10.0": {
            "Sample.Package": {"type": "Direct", "resolved": "2.1.0", "contentHash": "one"},
            "Shared.Library": {"type": "Project"}}}}).encode()
        for item in plan:
            paths = [(item["prefix"] + "src/packages.lock.json", lock),
                     (item["prefix"] + "other/packages.lock.json.bak", b"ignored")]
            if item["tag"] == "application":
                paths.append((item["prefix"] + "src/packages.net10.0.lock.json", lock))
            self.write(item["file"], gzip.compress(delivery.make_tar(paths, item["commit"]), mtime=0))
        issues = []
        inputs = delivery.archive_locks(self.root, plan, issues)
        self.assertEqual(issues, [])
        report = delivery.licenses.inventory_from_locks(inputs, Path(self.temporary.name) / "empty-cache")
        self.assertEqual([(r["root"], r["path"]) for r in report["lockfiles"]],
                         [("application", "src/packages.lock.json"), ("application", "src/packages.net10.0.lock.json"),
                          ("shared", "src/packages.lock.json")])
        self.assertEqual(len(report["packages"]), 1)
        package = report["packages"][0]
        self.assertEqual(len(package["uses"]), 3)
        self.assertEqual(package["metadata"]["status"], "metadataUnavailable")
        text = delivery.notices_text(self.app, {}, [], [], report)
        self.assertIn("Package metadata unavailable", text)
        self.assertIn("shared/src/packages.lock.json", text)
        self.assertIn("application/src/packages.net10.0.lock.json", text)

        def recheck():
            self.write(delivery.INVENTORY, json.dumps(report).encode())
            rows, _, _ = delivery.walk(self.root)
            payload = [row for row in rows if row["path"] != delivery.MANIFEST_NAME]
            self.write(delivery.MANIFEST_NAME, json.dumps(delivery.build_manifest(payload, self.identity, [], [])).encode())
            return self.check()["failures"]

        self.assertEqual(recheck(), [])
        package["version"] = "9.9.9"
        self.assertEqual(recheck(), ["package inventory identities or uses differ from the source archives"])
        package["version"] = "2.1.0"
        package["uses"].pop()
        self.assertEqual(recheck(), ["package inventory identities or uses differ from the source archives"])
        report["packages"].clear()
        self.assertEqual(recheck(), ["package inventory identities or uses differ from the source archives"])
        report["lockfiles"].pop()
        self.assertEqual(recheck(), ["package inventory lock paths or hashes differ from the source archives"])

    def test_repeated_lockfile_member_is_rejected(self):
        item = delivery.archive_plan(self.app, self.identity["commits"], "")[0]
        entry = (item["prefix"] + "packages.lock.json", b"{}")
        self.write(item["file"], gzip.compress(delivery.make_tar([entry, entry], item["commit"]), mtime=0))
        self.assertTrue(any("duplicate archive lock" in reason for reason in self.check()["failures"]))

    def test_the_linux_tar_keeps_the_guest_modes_and_is_reproducible(self):
        name = self.app["name"]
        tar = self.root / f"{name}-CLI/{name}-linux-x64.tar.gz"
        with tar.open("rb") as stream:
            members = delivery.tar_file_entries(stream, f"{name}-linux-x64/")
        self.assertEqual(members[self.app["exe"]][1], 0o755)
        self.assertEqual(members["LICENSE.md"][1], 0o644)
        again = Path(self.temporary.name) / "again.tar.gz"
        delivery.write_linux_tar(self.root / f"{name}-CLI/linux-x64", {self.app["exe"]}, again, f"{name}-linux-x64/", 1764547200)
        self.assertEqual(again.read_bytes(), tar.read_bytes())
        with self.assertRaises(FileExistsError):
            delivery.write_linux_tar(self.root / f"{name}-CLI/linux-x64", set(), again, "x/", 0)

    def test_linux_tar_cannot_hide_additional_members(self):
        name = self.app["name"]
        path = f"{name}-CLI/{name}-linux-x64.tar.gz"
        prefix = f"{name}-linux-x64/"
        for reason, member in (("duplicate archive path", prefix + "LICENSE.md"),
                               ("unexpected archive root", "other/file"),
                               ("Not a portable relative path", prefix + "../file")):
            with self.subTest(reason=reason):
                self.write(path, delivery.make_tar([(prefix + "LICENSE.md", b"x"), (member, b"x")]))
                self.assertTrue(any(item.startswith(f"{path}: {reason}") for item in self.check()["failures"]))
        buffer = io.BytesIO()
        with tarfile.open(fileobj=buffer, mode="w:gz") as archive:
            link = tarfile.TarInfo(prefix + "link")
            link.type = tarfile.SYMTYPE
            link.linkname = "LICENSE.md"
            archive.addfile(link)
        self.write(path, buffer.getvalue())
        self.assertIn(f"{path}: expected a regular file for {prefix}link", self.check()["failures"])

    def test_the_linux_tar_check_uses_the_guest_executable_inventory(self):
        name = self.app["name"]
        self.write(f"{name}-CLI/linux-x64.executables.txt", f"{self.app['exe']}\nLICENSE.md\n".encode())
        self.assertIn(f"{name}-CLI/{name}-linux-x64.tar.gz does not preserve the guest's executable modes",
                      self.check()["failures"])

    def test_changed_extra_and_missing_files_are_found(self):
        self.write("NeversoftMultitool-GUI/win-x64/LICENSE.md", b"edited")
        self.write("stray.log", b"x")
        (self.root / "relink/RELINK.md").unlink()
        failures = self.check()["failures"]
        self.assertIn("changed since the manifest: NeversoftMultitool-GUI/win-x64/LICENSE.md", failures)
        self.assertIn("extra since the manifest: stray.log", failures)
        self.assertIn("missing since the manifest: relink/RELINK.md", failures)
        self.assertIn("required part missing: relink/RELINK.md", failures)

    def test_wrong_executables_archives_and_notices_are_found(self):
        self.write("NeversoftMultitool-CLI/win-x64/NeversoftMultitool.exe", pe(0x014C))
        self.write("source/NeversoftMultitool-7911c0bd.tar.gz",
                   gzip.compress(delivery.make_tar([("other/README.md", b"x")], SHARED), mtime=0))
        (self.root / "NeversoftMultitool-CLI/linux-x64/BlenderExporter/LICENSE_NOTICE.txt").unlink()
        self.write("NeversoftMultitool-GUI/win-x64/Sample/level.bin", b"x")
        failures = self.check()["failures"]
        self.assertIn("NeversoftMultitool-CLI/win-x64/NeversoftMultitool.exe is pe-other, not pe-x64", failures)
        self.assertIn(f"source/NeversoftMultitool-7911c0bd.tar.gz holds commit {SHARED}, not {COMMIT}", failures)
        self.assertIn("source/NeversoftMultitool-7911c0bd.tar.gz: 1 members outside NeversoftMultitool-7911c0bd/", failures)
        self.assertIn("NeversoftMultitool-CLI/linux-x64/BlenderExporter/LICENSE_NOTICE.txt: a promised notice is missing", failures)
        self.assertIn("NeversoftMultitool-CLI/NeversoftMultitool-linux-x64.tar.gz does not hold exactly the files of "
                      "NeversoftMultitool-CLI/linux-x64/ with their hashes", failures)
        self.assertIn("must not be delivered: NeversoftMultitool-GUI/win-x64/Sample", failures)

    def test_manifest_commits_must_be_the_ones_the_links_ran_on(self):
        failures = self.check()["failures"]
        self.assertEqual(failures, [])
        other = {**self.identity, "commits": {"application": "f" * 40, "shared": SHARED}}
        failures = delivery.check_application(self.root, self.app, TABLE, other)["failures"]
        self.assertTrue(any(item.startswith("the manifest's commits") for item in failures))

    def test_a_bound_folder_runs_the_binding_check(self):
        inventory = self.root / "native-image-source" / "inventory-provenance.json"
        inventory.parent.mkdir(parents=True)
        inventory.write_text("{}")
        calls = []
        result = self.check(binding_check=lambda root: calls.append(root) or (False, "Sidecar is stale"))
        self.assertEqual(calls, [self.root])
        self.assertIn("native_image_delivery.py check: Sidecar is stale", result["failures"])
        self.assertIn("the binding was not checked", self.check()["failures"])

    def test_notice_versions_are_notes_not_failures(self):
        result = self.check(locks={"dependencies": {"net10.0": {"Pfim": {"type": "Direct", "resolved": "0.11.3"}}}})
        self.assertFalse(any("pfim" in item for item in result["failures"]))
        self.assertTrue(any("pfim: notice is for 0.11.2, the lock resolves 0.11.3" in item for item in result["notes"]))

    def test_a_link_inside_the_folder_is_refused(self):
        target = self.root / "README.md"
        try:
            os.symlink(target, self.root / "link.md")
        except (OSError, NotImplementedError):
            self.skipTest("this account cannot create a symbolic link")
        self.assertIn("a link or reparse point: link.md", self.check()["failures"])

    def test_the_whole_delivery_root(self):
        self.enterContext(windows_fixture_paths())
        for name in TABLE["delivery"]["root_entries"]:
            path = self.delivery_root / name
            if name.endswith((".md", ".json")):
                path.write_text("record")
            else:
                path.mkdir(exist_ok=True)
                if not (path / "MANIFEST.json").exists():
                    (path / "MANIFEST.json").write_text("{}")
        (self.delivery_root / ".superseded").mkdir()
        result = delivery.check_root(self.delivery_root, TABLE, ["C:/nowhere/Multitool.Shared"], disk=False)
        self.assertEqual(result["failures"], [])
        self.assertEqual(len(result["notes"]), 1)
        (self.delivery_root / "stray.txt").write_text("x")
        self.assertIn("not expected at the delivery root: stray.txt",
                      delivery.check_root(self.delivery_root, TABLE, ["C:/nowhere/Multitool.Shared"], disk=False)["failures"])
        inside = delivery.check_root(self.delivery_root, TABLE, [self.temporary.name], disk=False)["failures"]
        self.assertTrue(any(item.startswith("location: inside the repository") for item in inside))

    def test_disk_findings_name_a_checkout_on_the_way(self):
        checkout = Path(self.temporary.name) / "repository"
        (checkout / ".git").mkdir(parents=True)
        findings = delivery.disk_findings(str(checkout / "delivery"))
        self.assertIn(f"under a folder with a .git: {checkout}", findings)
        self.assertTrue(any(".nuget" in item for item in delivery.disk_findings(str(Path(self.temporary.name) / ".nuget" / "x"))))


class PlacementTests(unittest.TestCase):
    def test_replaced_files_are_moved_aside_never_deleted(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            target = root / "App" / "README.md"
            self.assertEqual(delivery.place_bytes(target, b"one", root, "a1"), "written")
            self.assertEqual(delivery.place_bytes(target, b"one", root, "a2"), "unchanged")
            self.assertEqual(delivery.place_bytes(target, b"two", root, "a3"), "replaced")
            self.assertEqual((root / ".superseded" / "App" / "README.md-before-a3").read_bytes(), b"one")
            self.assertEqual(target.read_bytes(), b"two")
            with self.assertRaises(SystemExit):
                (root / "App" / "README.md").write_bytes(b"three")
                delivery.place_bytes(target, b"four", root, "a3")
            folder_target = root / "App" / "App-GUI" / "win-x64"
            self.assertIsNone(delivery.move_aside(folder_target, root, "a1"))
            folder_target.mkdir(parents=True)
            self.assertIsNone(delivery.move_aside(folder_target, root, "a1"))
            (folder_target / "x.exe").write_bytes(b"MZ")
            aside = delivery.move_aside(folder_target, root, "a2")
            self.assertTrue((aside / "x.exe").is_file() and not folder_target.exists())


class BuildFolderTests(unittest.TestCase):
    """The parts of windows-source that need no git: blob ids, the archive's members and the folder check."""

    def test_git_blob_ids(self):
        self.assertEqual(delivery.git_blob_id(b""), "e69de29bb2d1d6434b8b29ae775ad8c2e48c5391")
        self.assertEqual(delivery.git_blob_id(b"hello\n"), "ce013625030ba8dba906f756967f9e9ca394464a")
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "a.txt"
            path.write_bytes(b"hello\n")
            self.assertEqual(delivery.file_blob_id(path), "ce013625030ba8dba906f756967f9e9ca394464a")
        self.assertEqual(delivery.windows_source_name({"key": "nmt"}, "986df3c5db639e38947c6f597be6c0970c4ee2db"), "nmt-986df3c5db63")

    def test_archive_members_that_are_refused(self):
        buffer = io.BytesIO()
        with tarfile.open(fileobj=buffer, mode="w", format=tarfile.PAX_FORMAT, pax_headers={"comment": COMMIT}) as archive:
            for name, data in (("App-1/src/a.cs", b"a"), ("App-1/tools/skip/x.txt", b"x"), ("Other/b.cs", b"b")):
                item = tarfile.TarInfo(name)
                item.size = len(data)
                archive.addfile(item, io.BytesIO(data))
            link = tarfile.TarInfo("App-1/src/link")
            link.type, link.linkname = tarfile.SYMTYPE, "a.cs"
            archive.addfile(link)
            folder = tarfile.TarInfo("App-1/src")
            folder.type = tarfile.DIRTYPE
            archive.addfile(folder)
        item = {"tag": "application", "file": "source/App-1.tar.gz", "prefix": "App-1/", "commit": COMMIT, "exclude": ["tools/skip"]}
        buffer.seek(0)
        rows, findings = delivery.archive_files(buffer, item, "App-1/")
        self.assertEqual(rows, [{"path": "src/a.cs", "source_path": "src/a.cs", "bytes": 1, "part": "application", "commit": COMMIT}])
        self.assertEqual(findings, ["source/App-1.tar.gz: tools/skip/x.txt is not selected by the table's pathspecs",
                                    "source/App-1.tar.gz: Other/b.cs is outside App-1/",
                                    "source/App-1.tar.gz: App-1/src/link is not a regular file"])
        self.assertTrue(delivery.pathspec_selects("src/Core/a.cs", ["src/Core"], []))
        self.assertFalse(delivery.pathspec_selects("src/CoreX/a.cs", ["src/Core"], []))
        self.assertFalse(delivery.pathspec_selects("tools/otmatch/functions1.csv", [], ["tools/otmatch/functions*.csv"]))

    def test_the_folder_check_allows_build_outputs_only(self):
        rows = [{"path": "src/a.cs", "source_path": "src/a.cs", "bytes": 2, "part": "application", "commit": COMMIT},
                {"path": "shared/Multitool.Shared/b.cs", "source_path": "b.cs", "bytes": 2, "part": "shared", "commit": SHARED}]
        blobs = {"application": {"src/a.cs": ("100644", delivery.git_blob_id(b"a\n"))},
                 "shared": {"b.cs": ("100644", delivery.git_blob_id(b"b\n"))}}
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "src").mkdir()
            (root / "src" / "a.cs").write_bytes(b"a\n")
            (root / "src" / "obj" / "Release").mkdir(parents=True)
            (root / "src" / "obj" / "Release" / "x.dll").write_bytes(b"MZ")
            (root / "bin").mkdir()
            (root / "bin" / "y.dll").write_bytes(b"MZ")
            (root / "stray.txt").write_bytes(b"?")
            findings = delivery.verify_build_tree(root, rows, blobs)
            self.assertEqual(findings, ["missing: shared/Multitool.Shared/b.cs", "not from the archives: stray.txt"])
            self.assertEqual(rows[0]["blob"], delivery.git_blob_id(b"a\n"))
            (root / "src" / "a.cs").write_bytes(b"A\n")
            self.assertIn(f"not the git blob {delivery.git_blob_id(b'a' + bytes([10]))}: src/a.cs",
                          delivery.verify_build_tree(root, rows, blobs))
            self.assertIn("not a file of shared at 13a8342cd84d: b.cs", delivery.verify_build_tree(root, rows, {**blobs, "shared": {}}))


@unittest.skipUnless(shutil.which("git"), "git is not on PATH")
class WindowsSourceTests(unittest.TestCase):
    """windows-source on a small application repository whose commit holds a Shared stand-in as a gitlink at
    shared/Multitool.Shared, with that repository checked out there (as a submodule is). The fixture's git runs with
    an empty configuration of its own; the command under test runs git as the driver does."""

    APP = {"key": "nmt", "label": "nmt", "name": "NeversoftMultitool", "folder": "NeversoftMultitool", "windows_source": "archive",
           "source_exclude": ["tools/skip"], "shared_include": ["src/Core", "build/x.props"]}
    SHARED_FILES = {"src/Core/C.cs": b"class C {}\n", "src/Other/O.cs": b"class O {}\n", "build/x.props": b"<Project />\r\n",
                    "docs/n.md": b"# n\n"}
    APP_FILES = {"README.md": b"readme\n", "global.json": b'{"sdk": {"version": "10.0.401"}}\n',
                 "src/A.cs": b"class A {}\n", "src/packages.lock.json": b"{}\n",
                 "tools/skip/x.txt": b"left out\n", "tools/keep.txt": b"kept\n",
                 ".gitmodules": b'[submodule "Multitool.Shared"]\n\tpath = shared/Multitool.Shared\n'
                                b"\turl = https://example.invalid/Multitool.Shared.git\n"}

    def git(self, repository: Path, *arguments: str) -> str:
        environment = {**os.environ, "GIT_CONFIG_GLOBAL": str(self.base / "gitconfig"), "GIT_CONFIG_NOSYSTEM": "1",
                       "GIT_AUTHOR_NAME": "rehearsal-test", "GIT_AUTHOR_EMAIL": "rehearsal-test@example.invalid",
                       "GIT_COMMITTER_NAME": "rehearsal-test", "GIT_COMMITTER_EMAIL": "rehearsal-test@example.invalid",
                       "GIT_AUTHOR_DATE": "2026-12-03T00:00:00+00:00", "GIT_COMMITTER_DATE": "2026-12-03T00:00:00+00:00"}
        return subprocess.run(["git", "-C", str(repository), *arguments], check=True, capture_output=True,
                              env=environment).stdout.decode().strip()

    def commit(self, repository: Path, files: dict[str, bytes], gitlink: str | None = None) -> str:
        repository.mkdir(parents=True, exist_ok=True)
        self.git(repository, "init", "-q")
        for name, data in files.items():
            (repository / name).parent.mkdir(parents=True, exist_ok=True)
            (repository / name).write_bytes(data)
        self.git(repository, "add", "--", *files)
        if gitlink:
            self.git(repository, "update-index", "--add", "--cacheinfo", f"160000,{gitlink},shared/Multitool.Shared")
        self.git(repository, "commit", "-q", "-m", "fixture")
        return self.git(repository, "rev-parse", "HEAD")

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.base = Path(self.temporary.name)
        (self.base / "gitconfig").write_text("")
        self.workspace = self.base / "workspace"
        self.tree = self.workspace / "NeversoftMultitool"
        self.shared = self.commit(self.tree / "shared" / "Multitool.Shared", self.SHARED_FILES)
        self.head = self.commit(self.tree, self.APP_FILES, gitlink=self.shared)
        self.table = self.base / "table.json"
        self.table.write_text(json.dumps({"apps": [self.APP]}), encoding="utf-8")
        self.run_root = self.base / "run"
        self.run_root.mkdir()
        (self.run_root / "context.json").write_text(json.dumps({"shared_commit": self.shared, "sdk_version": "10.0.401",
                                                                "dotnet_root": "C:/sdk", "delivery_root": "C:/d"}))
        (self.run_root / "observations.json").write_text(json.dumps({"trees": {"nmt": {"head": self.head, "gitlink": self.shared,
                                                                                         "legacy": []}}}))
        self.root = self.workspace / "_sources" / f"nmt-{self.head[:12]}"

    def tearDown(self):
        self.temporary.cleanup()

    def windows_source(self, attempt: str, root: Path | None = None) -> tuple[int, dict, str]:
        root = root or self.root
        folder = self.run_root / "links" / "nmt.windows-source" / attempt
        folder.mkdir(parents=True)
        printed = io.StringIO()
        with windows_fixture_paths(), contextlib.redirect_stdout(printed), contextlib.redirect_stderr(printed):
            code = delivery.main(["windows-source", "--table", str(self.table), "--app", "nmt", "--workspace", self.workspace.as_posix(),
                                  "--root", root.as_posix(), "--run-root", str(self.run_root), "--manifest", root.as_posix() + ".manifest.json",
                                  "--attempt", folder.as_posix(), "--evidence", (folder / "windows-source.json").as_posix()])
        return code, json.loads((folder / "windows-source.json").read_text(encoding="utf-8")), printed.getvalue()

    def files(self) -> set[str]:
        return {path.relative_to(self.root).as_posix() for path in self.root.rglob("*") if path.is_file()}

    def test_the_allowlisted_tree_is_extracted_and_every_file_is_its_git_blob(self):
        code, evidence, printed = self.windows_source("a1")
        self.assertEqual((code, evidence["failures"]), (0, []), printed)
        self.assertEqual(evidence["action"], "extracted into an empty folder")
        self.assertEqual(self.files(), {"README.md", ".gitmodules", "global.json", "src/A.cs", "src/packages.lock.json", "tools/keep.txt",
                                        "shared/Multitool.Shared/src/Core/C.cs", "shared/Multitool.Shared/build/x.props"})
        self.assertEqual((self.root / "shared/Multitool.Shared/build/x.props").read_bytes(), b"<Project />\r\n")
        beside = Path(self.root.as_posix() + ".manifest.json")
        attempt = self.run_root / "links" / "nmt.windows-source" / "a1"
        self.assertEqual(beside.read_bytes(), (attempt / "source-manifest.json").read_bytes())
        manifest = json.loads(beside.read_text(encoding="utf-8"))
        self.assertEqual(manifest["commits"], {"application": self.head, "shared": self.shared})
        kept = sum(len(data) for name, data in self.APP_FILES.items() if not name.startswith("tools/skip/"))
        self.assertEqual(manifest["totals"], {"files": 8, "bytes": kept + 24,
                                              "parts": {"application": {"files": 6, "bytes": kept},
                                                        "shared": {"files": 2, "bytes": 24}}})
        for row in manifest["files"]:
            repository, inner = ((self.tree / "shared" / "Multitool.Shared", row["path"][len("shared/Multitool.Shared/"):])
                                 if row["part"] == "shared" else (self.tree, row["path"]))
            self.assertEqual(row["blob"], self.git(repository, "rev-parse", f"{row['commit']}:{inner}"), row["path"])
            self.assertEqual(row["commit"], self.shared if row["part"] == "shared" else self.head)
        for archive in evidence["archives"]:
            self.assertTrue(archive["same_bytes_twice"])
            self.assertEqual(delivery.file_sha256(Path(archive["written"])), archive["sha256"])
        self.assertEqual([Path(item["written"]).name for item in evidence["archives"]],
                         [f"NeversoftMultitool-{self.head[:8]}.tar.gz", f"NeversoftMultitool-{self.head[:8]}.shared-{self.shared[:8]}.tar.gz"])

    def test_checkout_sdk_selector_allows_crlf_but_refuses_a_changed_sdk(self):
        selector = self.tree / "global.json"
        original = self.APP_FILES["global.json"]
        selector.write_bytes(original.replace(b"\n", b"\r\n"))
        code, evidence, printed = self.windows_source("a1")
        self.assertEqual((code, evidence["failures"]), (0, []), printed)
        self.assertEqual((self.root / "global.json").read_bytes(), original)

        selector.write_bytes(selector.read_bytes().replace(b"10.0.401", b"10.0.404"))
        code, evidence, _ = self.windows_source("a2")
        self.assertEqual(code, 1)
        self.assertIn("global.json of the checkout is not the committed one", evidence["failures"][0])
        self.assertEqual((self.root / "global.json").read_bytes(), original)

    def test_a_folder_already_there_is_checked_and_never_rewritten(self):
        self.assertEqual(self.windows_source("a1")[0], 0)
        (self.root / "src" / "obj").mkdir()
        (self.root / "src" / "obj" / "project.assets.json").write_text("{}")
        (self.root / "bin").mkdir()
        (self.root / "bin" / "x.dll").write_bytes(b"MZ")
        code, evidence, printed = self.windows_source("a2")
        self.assertEqual(code, 0, printed)
        self.assertEqual((evidence["action"], evidence["manifest_beside"]),
                         ("the folder was already there: checked, nothing written into it", "unchanged"))
        (self.root / "src" / "A.cs").write_bytes(b"class A { int changed; }\n")
        (self.root / "notes.txt").write_text("mine")
        code, evidence, _ = self.windows_source("a3")
        self.assertEqual(code, 1)
        blob = self.git(self.tree, "rev-parse", f"{self.head}:src/A.cs")
        self.assertIn(f"not the git blob {blob}: src/A.cs", evidence["failures"])
        self.assertIn("not from the archives: notes.txt", evidence["failures"])
        self.assertTrue(evidence["failures"][-1].endswith("is not empty and does not match the archives: it is left as it is "
                                                          "(nothing here deletes; remove it by hand for a new extraction)"))
        self.assertEqual((self.root / "src" / "A.cs").read_bytes(), b"class A { int changed; }\n")
        self.assertTrue((self.root / "notes.txt").is_file())

    def move_head_past_the_candidate(self) -> tuple[str, str]:
        """A later commit on the application, with a new Shared stand-in commit as its gitlink; returns both ids."""
        module = self.tree / "shared" / "Multitool.Shared"
        (module / "docs" / "later.md").write_bytes(b"later\n")
        self.git(module, "add", "--", "docs/later.md")
        self.git(module, "commit", "-q", "-m", "later")
        later_shared = self.git(module, "rev-parse", "HEAD")
        (self.tree / "src" / "B.cs").write_bytes(b"class B {}\n")
        self.git(self.tree, "add", "--", "src/B.cs")
        self.git(self.tree, "update-index", "--cacheinfo", f"160000,{later_shared},shared/Multitool.Shared")
        self.git(self.tree, "commit", "-q", "-m", "later")
        return self.git(self.tree, "rev-parse", "HEAD"), later_shared

    def test_a_revision_is_extracted_when_head_has_moved_past_it(self):
        later, _ = self.move_head_past_the_candidate()
        code, evidence, _ = self.windows_source("a1")
        self.assertEqual(code, 1)
        self.assertIn(f"NeversoftMultitool HEAD moved to {later} since the run started at {self.head}", evidence["failures"])
        context = json.loads((self.run_root / "context.json").read_text(encoding="utf-8"))
        (self.run_root / "context.json").write_text(json.dumps({**context, "revisions": {"nmt": self.head}}))
        code, evidence, printed = self.windows_source("a2")
        self.assertEqual((code, evidence["failures"]), (0, []), printed)
        self.assertNotIn("src/B.cs", self.files())
        manifest = json.loads(Path(self.root.as_posix() + ".manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["commits"], {"application": self.head, "shared": self.shared})

    def test_the_driver_observes_a_revision_not_head(self):
        spec = importlib.util.spec_from_file_location("rehearsal_chain_for_delivery_tests", HERE / "rehearsal_chain.py")
        chain = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(chain)
        later, later_shared = self.move_head_past_the_candidate()
        entry = {"input_roots": ["src"]}
        live = chain.observe_tree(self.tree, entry, {})
        self.assertEqual((live["head"], live["gitlink"], "revision" in live), (later, later_shared, False))
        revised = chain.observe_tree(self.tree, entry, {}, (), self.head)
        self.assertEqual((revised["head"], revised["gitlink"], revised["revision"]), (self.head, self.shared, self.head))
        self.assertEqual(revised["submodule_head"], later_shared)
        with self.assertRaises(SystemExit) as raised:
            chain.observe_tree(self.tree, entry, {}, (), "0" * 40)
        self.assertIn(f"--revision {'0' * 40} is not a commit of", str(raised.exception))

    def test_the_checkout_must_select_the_sdk_the_build_folder_selects(self):
        (self.tree / "global.json").write_bytes(b'{"sdk": {"version": "10.0.404"}}\n')
        code, evidence, _ = self.windows_source("a1")
        self.assertEqual(code, 1)
        self.assertEqual(evidence["failures"], ["global.json of the checkout is not the committed one: the preflight's SDK "
                                                "check does not stand for the build folder"])
        self.assertFalse(Path(self.root.as_posix() + ".manifest.json").exists())

    def test_a_folder_for_another_commit_or_inside_a_repository_is_refused(self):
        code, evidence, _ = self.windows_source("a1", self.workspace / "_sources" / "nmt-000000000000")
        self.assertEqual(code, 1)
        self.assertTrue(evidence["failures"][0].startswith(f"the build folder must be named nmt-{self.head[:12]}"))
        inside = self.tree / "build-root" / f"nmt-{self.head[:12]}"
        code, evidence, _ = self.windows_source("a2", inside)
        self.assertEqual(code, 1)
        self.assertIn(f"location: inside the repository {self.tree.as_posix()}", evidence["failures"])
        self.assertTrue(any(item.startswith("location: under a folder with a .git") for item in evidence["failures"]))
        self.assertFalse(inside.exists())
        (self.workspace / "_sources").mkdir()
        (self.workspace / "_sources" / "Directory.Build.props").write_text("<Project />")
        code, evidence, _ = self.windows_source("a3")
        self.assertEqual(code, 1)
        self.assertTrue(any(item.endswith("Directory.Build.props would be read by the build") for item in evidence["failures"]))
        self.assertFalse(self.root.exists())


if __name__ == "__main__":
    unittest.main()
