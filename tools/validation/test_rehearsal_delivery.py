"""Unit tests for the delivery folder: the manifest, the archives, the Linux tar and the checks of 2.7.

The folder checks run on a small synthetic delivery made in a temporary directory; no git, no build, no process.
"""
from __future__ import annotations

import gzip
import hashlib
import importlib.util
import io
import json
import os
import struct
import sys
import tempfile
import unittest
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
        for relative in ("README.md", "NOTICES.md", "source/APPLICATION-SOURCE.md", "relink/RELINK.md",
                         "notices/package-license-inventory.json"):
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


if __name__ == "__main__":
    unittest.main()
