"""Unit tests for the warning counter; line shapes are taken from a real November 15 publish log."""
from __future__ import annotations

import contextlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location("build_log_warnings", Path(__file__).with_name("build_log_warnings.py"))
logs = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = logs
SPEC.loader.exec_module(logs)

ROOT = r"C:\dev\Multitool\NeversoftMultitool"
CORE = ROOT + r"\shared\Multitool.Shared\src\Slfx77.Multitool.Core\Slfx77.Multitool.Core.csproj"
APP = ROOT + r"\src\NeversoftMultitool\NeversoftMultitool.csproj"
INLINE = [
    ROOT + r"\shared\Multitool.Shared\src\Slfx77.Multitool.Core\Assets\AssetPath.cs(14,9): warning IDE0011: Add braces to 'if' statement. (https://learn.microsoft.com/x) [" + CORE + "]",
    ROOT + r"\shared\Multitool.Shared\src\Slfx77.Multitool.Core\Assets\AssetPath.cs(22,13): warning IDE0011: Add braces to 'if' statement. (https://learn.microsoft.com/x) [" + CORE + "]",
    ROOT + r"\src\NeversoftMultitool\CLI\Program.cs(51,13): Trim analysis warning IL2026: A.B(): Using member 'X' which has 'RequiresUnreferencedCodeAttribute'. [" + APP + "::TargetFramework=net10.0]",
    r"ILLink : Trim analysis warning IL2026: SharpGLTF.IO.UnknownNode._Properties: Using member 'Y'. [" + APP + "::TargetFramework=net10.0]",
    r"C:\Users\someone\.nuget\packages\sharpgltf.toolkit\1.0.6\lib\net10.0\SharpGLTF.Toolkit.dll : warning IL2104: Assembly 'SharpGLTF.Toolkit' produced trim warnings. [" + APP + "::TargetFramework=net10.0]",
]


def with_summary(lines: list[str], warnings: int, errors: int = 0, result: str = "Build succeeded.") -> str:
    """Repeat the inline warnings in the summary, as the file logger does at normal verbosity."""
    return "\n".join(["Build started 11/15/2026 2:13:23 PM.", *lines, "", result, "",
                      '"' + APP + '" (Publish target) (1) ->', *("  " + line for line in lines), "",
                      f"    {warnings} Warning(s)", f"    {errors} Error(s)", "", "Time Elapsed 00:05:56.62", ""])


class ParseTests(unittest.TestCase):
    def test_summary_repeats_are_not_counted_twice(self):
        parsed = logs.parse_build_log(with_summary(INLINE, 5))
        self.assertEqual(len(parsed["events"]), 5)
        self.assertEqual(parsed["summary"], {"warnings": 5, "errors": 0, "result": "succeeded", "builds": 1})
        self.assertIs(parsed["consistent"], True)

    def test_fields_of_a_source_warning(self):
        event = logs.parse_build_log(INLINE[0])["events"][0]
        self.assertEqual((event["code"], event["line"], event["column"]), ("IDE0011", 14, 9))
        self.assertTrue(event["file"].endswith(r"Assets\AssetPath.cs"))
        self.assertEqual(event["project"], CORE)
        self.assertNotIn("[", event["message"][-5:])

    def test_trim_analysis_and_fileless_origins(self):
        events = logs.parse_build_log("\n".join(INLINE))["events"]
        self.assertEqual([event["code"] for event in events], ["IDE0011", "IDE0011", "IL2026", "IL2026", "IL2104"])
        self.assertEqual(events[2]["subcategory"], "Trim analysis")
        self.assertEqual((events[3]["file"], events[3]["line"]), ("ILLink", None))
        self.assertTrue(events[2]["project"].endswith("::TargetFramework=net10.0"))

    def test_node_prefix_and_restore_warning(self):
        text = ("     3>" + INLINE[0] + "\n  12:2>" + ROOT + r"\src\NeversoftMultitool\NeversoftMultitool.csproj : warning NU1903: "
                "Package 'SixLabors.ImageSharp' 3.1.12 has a known high severity vulnerability, https://x [" + ROOT + r"\NeversoftMultitool.slnx]")
        events = logs.parse_build_log(text)["events"]
        self.assertEqual([event["code"] for event in events], ["IDE0011", "NU1903"])
        self.assertTrue(events[1]["file"].endswith("NeversoftMultitool.csproj"))

    def test_errors_and_plain_text_are_ignored(self):
        text = "\n".join([
            ROOT + r"\src\X.cs(1,1): error CS0103: The name 'warning' does not exist: really [" + APP + "]",
            ROOT + r"\src\X.cs(2,1): error CS1: foo warning: bar",
            "  Restoring packages for " + APP + "...",
            "warnings are counted per rule",
            "Time Elapsed 00:00:01.00"])
        self.assertEqual(logs.parse_build_log(text)["events"], [])

    def test_warning_without_code(self):
        event = logs.parse_build_log("MSBUILD : warning : something happened [" + APP + "]")["events"][0]
        self.assertEqual((event["code"], event["file"], event["message"]), (logs.NO_CODE, "MSBUILD", "something happened"))

    def test_inconsistent_summary_is_reported(self):
        parsed = logs.parse_build_log(with_summary(INLINE[:2], 3))
        self.assertIs(parsed["consistent"], False)

    def test_warnings_only_log_has_no_summary(self):
        parsed = logs.parse_build_log("\n".join(INLINE))
        self.assertIsNone(parsed["summary"]["warnings"])
        self.assertIsNone(parsed["consistent"])
        self.assertEqual(len(parsed["events"]), 5)

    def test_two_builds_in_one_log_add_up(self):
        text = with_summary(INLINE[:2], 2) + with_summary(INLINE[2:], 3, 1, "Build FAILED.")
        parsed = logs.parse_build_log(text)
        self.assertEqual((len(parsed["events"]), parsed["summary"]["warnings"], parsed["summary"]["errors"]), (5, 5, 1))
        self.assertEqual((parsed["summary"]["result"], parsed["summary"]["builds"], parsed["consistent"]), ("failed", 2, True))

    def test_terminal_logger_summary(self):
        text = "  NeversoftMultitool net10.0 succeeded with 1 warning(s) (2.1s)\n    " + INLINE[0] + "\n\nBuild succeeded with 1 warning(s) in 4.5s\n"
        parsed = logs.parse_build_log(text)
        self.assertEqual((len(parsed["events"]), parsed["summary"]["warnings"], parsed["consistent"]), (1, 1, True))

    def test_crlf_log_as_msbuild_writes_it(self):
        parsed = logs.parse_build_log(with_summary(INLINE, 5).replace("\n", "\r\n"))
        self.assertEqual((len(parsed["events"]), parsed["consistent"]), (5, True))
        self.assertEqual(parsed["events"][0]["column"], 9)


class CountTests(unittest.TestCase):
    def test_counts_by_rule_scope_and_site(self):
        duplicate_site = INLINE[2].replace("net10.0]", "net10.0-windows10.0.19041.0]")
        events = logs.parse_build_log("\n".join([*INLINE, duplicate_site]))["events"]
        counts = logs.count_by_rule(events, ROOT)
        self.assertEqual(list(counts["rules"]), ["IL2026", "IDE0011", "IL2104"])
        self.assertEqual(counts["rules"]["IL2026"], {"events": 3, "sites": 2, "scopes": {"own": 3}})
        self.assertEqual(counts["rules"]["IDE0011"], {"events": 2, "sites": 2, "scopes": {"shared": 2}})
        self.assertEqual(counts["rules"]["IL2104"]["scopes"], {"own": 1})
        self.assertEqual((counts["events"], counts["sites"], counts["scopes"]), (6, 5, {"own": 4, "shared": 2}))

    def test_scope_external_and_none(self):
        sdk = {"file": r"C:\Program Files\dotnet\sdk\10.0.404\Microsoft.Common.targets", "project": None}
        self.assertEqual(logs.scope_of(sdk, ROOT), "external")
        self.assertEqual(logs.scope_of({"file": "MSBUILD", "project": None}, ROOT), "none")
        self.assertEqual(logs.scope_of({"file": ROOT + r"\shared\Multitool.Shared\src\A.cs", "project": None}, ROOT), "shared")
        shared_root = ROOT + r"\shared\Multitool.Shared"
        self.assertEqual(logs.scope_of({"file": shared_root + r"\src\A.cs", "project": None}, shared_root, None), "own")

    def test_combine_joins_the_logs_of_one_link(self):
        build = logs.parse_build_log(with_summary(INLINE[:2], 2))
        publish = logs.parse_build_log(with_summary(INLINE[2:], 3))
        joined = logs.combine([build, publish, logs.parse_build_log("\n".join(INLINE[:1]))])
        self.assertEqual((len(joined["events"]), joined["summary"]["warnings"], joined["summary"]["builds"]), (6, 5, 2))
        self.assertIs(joined["consistent"], True)
        self.assertEqual(logs.combine([logs.parse_build_log("nothing")])["summary"]["result"], None)

    def test_guest_root_from_the_paths_the_guest_reported(self):
        guest = "/home/slfx77/.cache/multitool-modernization-20260909/reh20261201-nmt-a1/nmt/src/NeversoftMultitool/X.cs(3,4): warning CA1062: x [/home/slfx77/.cache/multitool-modernization-20260909/reh20261201-nmt-a1/nmt/src/NeversoftMultitool/NeversoftMultitool.csproj]"
        events = logs.parse_build_log(guest)["events"]
        root = logs.guest_root(events, "reh20261201-nmt-a1", "nmt")
        self.assertEqual(root, "/home/slfx77/.cache/multitool-modernization-20260909/reh20261201-nmt-a1/nmt")
        self.assertEqual(logs.count_by_rule(events, root)["scopes"], {"own": 1})
        self.assertIsNone(logs.guest_root(events, "other-label", "nmt"))


class SyntheticLogTests(unittest.TestCase):
    """The counter's command line on a small synthetic log: the per-rule count the record shows."""

    LOG = "\n".join([
        "Build started 12/1/2026 9:00:00 AM.",
        "  1>" + ROOT + r"\src\NeversoftMultitool\A.cs(1,1): warning CA1062: validate parameter [" + APP + "]",
        "  1>" + ROOT + r"\src\NeversoftMultitool\A.cs(9,5): warning CA1062: validate parameter [" + APP + "]",
        "  1>" + ROOT + r"\src\NeversoftMultitool\B.cs(2,2): warning IDE0055: fix formatting [" + APP + "]",
        "  2>" + ROOT + r"\shared\Multitool.Shared\src\C.cs(3,3): warning IDE0011: add braces [" + CORE + "]",
        "  2>" + ROOT + r"\shared\Multitool.Shared\src\C.cs(4,3): warning IDE0011: add braces [" + CORE + "]",
        "  2>" + ROOT + r"\shared\Multitool.Shared\src\C.cs(5,3): warning IDE0011: add braces [" + CORE + "]",
        "  3>" + ROOT + r"\src\NeversoftMultitool\D.cs(7,1): error CS0001: a warning in an error [" + APP + "]",
        "", "Build FAILED.", "",
        "  " + ROOT + r"\src\NeversoftMultitool\A.cs(1,1): warning CA1062: validate parameter [" + APP + "]",
        "  " + ROOT + r"\shared\Multitool.Shared\src\C.cs(3,3): warning IDE0011: add braces [" + CORE + "]",
        "    6 Warning(s)", "    1 Error(s)", "", "Time Elapsed 00:01:02.00", ""])

    def test_counts_per_rule_from_the_command_line(self):
        with tempfile.TemporaryDirectory() as folder:
            log, out = Path(folder) / "msbuild.log", Path(folder) / "warnings.json"
            log.write_text(self.LOG, encoding="utf-8")
            printed = io.StringIO()
            arguments = ["build_log_warnings.py", "--log", str(log), "--root", ROOT, "--out", str(out)]
            original = sys.argv
            sys.argv = arguments
            try:
                with contextlib.redirect_stdout(printed):
                    self.assertEqual(logs.main(), 0)
            finally:
                sys.argv = original
            report = json.loads(out.read_text(encoding="utf-8"))
            self.assertEqual({code: rule["events"] for code, rule in report["rules"].items()}, {"IDE0011": 3, "CA1062": 2, "IDE0055": 1})
            self.assertEqual(report["rules"]["IDE0011"]["scopes"], {"shared": 3})
            self.assertEqual(report["rules"]["CA1062"], {"events": 2, "sites": 2, "scopes": {"own": 2}})
            self.assertEqual((report["events"], report["scopes"], report["consistent"]), (6, {"own": 3, "shared": 3}, True))
            self.assertEqual((report["summary"]["errors"], report["summary"]["result"]), (1, "failed"))
            summary = json.loads(printed.getvalue())
            self.assertEqual(summary["top"], [["IDE0011", 3], ["CA1062", 2], ["IDE0055", 1]])
            sys.argv = arguments
            try:
                with self.assertRaises(FileExistsError), contextlib.redirect_stdout(io.StringIO()):
                    logs.main()  # --out never overwrites
            finally:
                sys.argv = original


if __name__ == "__main__":
    unittest.main()
