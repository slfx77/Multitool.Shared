"""Unit tests for the chain rehearsal: composing the links, the gate's verdicts, resuming, the driver and the record.

No test starts a process, reads a repository or touches the build slots: the driver is given a fake launcher
and fake observations, and works in a temporary folder.
"""
from __future__ import annotations

import importlib.util
import io
import json
import sys
import tempfile
import types
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

HERE = Path(__file__).resolve().parent


def load(name: str):
    spec = importlib.util.spec_from_file_location(name, HERE / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


chain = load("rehearsal_chain")
TABLE = chain.load_table(HERE / "rehearsal-links.json")
SHARED = "13a8342cd84d805780ebdb27589b6ccc335ebd14"
CONTEXT = {"workspace": "C:/dev/Multitool", "run_root": "C:/dev/Multitool/Multitool.Shared/TestOutput/rehearsal-20261201/run-01",
           "delivery_root": "C:/dev/Multitool/_delivery-rehearsal-20261201", "session_id": "727e817c-d700-4481-a8ea-a332f976dac7",
           "distribution": "Ubuntu-Local", "user": "slfx77", "date": "20261201", "shared_commit": SHARED,
           "sdk_version": "10.0.401", "dotnet_root": "C:/dev/tools/dotnet10.0.401", "materials": "C:/materials",
           "inventory_sha256": "a" * 64}
TOOLS = {"python": "C:/Python/python.exe", "pwsh": "C:/pwsh/pwsh.exe", "wsl": "C:/Windows/System32/wsl.exe"}


def compose(context=None, attempts=None):
    return chain.compose_links(TABLE, context or CONTEXT, attempts)


def facts_for(links: list[dict]) -> dict:
    """Give every non-result fact a value; result facts appear as the walk produces them."""
    return {name: "v1" for link in links for name in link["inputs"] if not name.startswith("result:")}


def by_id(links: list[dict]) -> dict:
    return {link["id"]: link for link in links}


class ComposeTests(unittest.TestCase):
    def setUp(self):
        self.links = compose()
        self.index = by_id(self.links)

    def test_delivery_checks_include_runtime_inputs_in_the_tooling_fingerprint(self):
        for verifier in ("runtime_notice_inventory.py", "verify-linux-bundle.cs"):
            self.assertIn("tools/validation/" + verifier, TABLE["tooling"])
        for key in ("awe", "otv", "nmt", "bmt"):
            self.assertIn("tooling", self.index[f"{key}.publish-gui"]["inputs"])
            self.assertIn("tooling", self.index[f"{key}.linux-archive"]["inputs"])
            self.assertIn(f"result:{key}.linux-archive", self.index[f"{key}.linux-prepare"]["inputs"])

    def test_order_and_unique_ids(self):
        ids = [link["id"] for link in self.links]
        self.assertEqual(len(ids), len(set(ids)))
        self.assertEqual(ids[0], "preflight")
        position = {name: number for number, name in enumerate(ids)}
        for link in self.links:
            for dependency in link["depends"]:
                self.assertLess(position[dependency], position[link["id"]], link["id"])
        self.assertLess(position["awe.build"], position["otv.restore"])
        self.assertLess(position["bmt.smoke-cli"], position["otv.linux-prepare"])
        self.assertLess(position["bmt.linux-export"], position["awe.source-archive"])
        self.assertEqual(position["nmt.windows-source"] + 1, position["nmt.restore"])
        self.assertEqual((ids[-1], len(ids)), ("delivery.check", 58))

    def test_every_link_has_gate_limit_estimate_folder_and_command(self):
        for link in self.links:
            self.assertIn("gate", link)
            self.assertGreater(link["timeout_minutes"], 0, link["id"])
            self.assertLessEqual(link["minutes"][0], link["minutes"][1], link["id"])
            self.assertTrue(link["cwd"], link["id"])
            self.assertTrue(link["runner"] or link["commands"], link["id"])
        self.assertEqual(sum(link["row2"] for link in self.links), 37)
        self.assertEqual((sum(l["minutes"][0] for l in self.links), sum(l["minutes"][1] for l in self.links)), (198, 407))

    def test_gates_and_limits_follow_the_design_table(self):
        gated = {link["id"] for link in self.links if link["gate"]}
        for name in ("preflight", "awe.restore", "bmt.build", "otv.publish-cli", "nmt.smoke-cli", "awe.linux-prepare",
                     "bmt.linux-phase", "otv.linux-export"):
            self.assertIn(name, gated)
        for name in ("awe.linux-archive", "nmt.source-archive", "bmt.relink", "otv.assemble", "awe.check", "delivery.check"):
            self.assertNotIn(name, gated)
        self.assertEqual((self.index["awe.linux-phase"]["min_free_gb"], self.index["awe.linux-phase"]["min_commit_gb"]), (12, 12))
        self.assertEqual((self.index["awe.linux-prepare"]["min_free_gb"], self.index["awe.linux-export"]["min_free_gb"]), (4, 4))
        limits = {name: self.index[name]["timeout_minutes"] for name in
                  ("preflight", "bmt.build", "nmt.build", "bmt.publish-transcriber", "awe.publish-gui", "bmt.linux-phase",
                   "otv.linux-phase", "awe.linux-prepare", "delivery.check")}
        self.assertEqual(limits, {"preflight": 15, "bmt.build": 120, "nmt.build": 45, "bmt.publish-transcriber": 60,
                                  "awe.publish-gui": 45, "bmt.linux-phase": 90, "otv.linux-phase": 60,
                                  "awe.linux-prepare": 10, "delivery.check": 15})
        self.assertTrue(self.index["awe.smoke-cli"]["hold_slot"] and self.index["nmt.linux-export"]["hold_slot"])
        self.assertFalse(self.index["nmt.linux-phase"]["hold_slot"] or self.index["nmt.restore"]["hold_slot"])

    def test_nmt_publish_follows_the_two_step_sequence(self):
        # NMT builds its committed archive, extracted to <build sources>/nmt-<head12> (see ArchiveRootTests).
        root = r"C:\dev\Multitool\_rehearsal-sources-20261203\nmt-{fact:head12:nmt}"
        restore = self.index["nmt.restore"]["runner"]["dotnet"]
        self.assertEqual(restore[:5], ["restore", root + r"\NeversoftMultitool.slnx", "-m:2",
                                       "-nodeReuse:false", "-p:Configuration=Release"])
        self.assertEqual(restore[5:8], ["--locked-mode", "--configfile", "NuGet.Config"])
        self.assertFalse(any(item in ("-r", "-c") or item.startswith("-p:TargetFramework") for item in restore))
        publish = self.index["nmt.publish-gui"]["runner"]["dotnet"]
        self.assertEqual(publish[:17], [
            "publish", root + r"\src\NeversoftMultitool\NeversoftMultitool.csproj", "-m:1",
            "-nodeReuse:false", "-c", "Release", "-p:TargetFramework=net10.0-windows10.0.19041.0",
            "-p:WindowsAppSDKSelfContained=false", "-p:PublishSingleFile=false",
            "-p:CustomAfterMicrosoftCommonTargets=C:/dev/Multitool/Multitool.Shared/tools/validation/ArchiveRevisions.targets",
            "-p:MultitoolArchiveRoot=" + self.index["nmt.publish-gui"]["cwd"],
            "-p:MultitoolAppRevision={fact:head:nmt}", "-p:MultitoolSharedRevision=" + SHARED,
            "-r", "win-x64", "--self-contained", "--no-restore"])
        self.assertEqual(publish[17:19], ["-o", CONTEXT["delivery_root"] + "/NeversoftMultitool/NeversoftMultitool-GUI/win-x64"])
        self.assertEqual(publish[-3:], ["-p:AnalyzerProfile=Full", "-p:SkipAnalyzers=false", "-p:UseSharedCompilation=false"])
        self.assertNotIn("--locked-mode", publish)

    def test_every_restore_is_full_profile_and_locked(self):
        for name in ("shared", "awe", "otv", "nmt", "bmt"):
            runner = self.index[f"{name}.restore"]["runner"]
            self.assertEqual(runner["parameters"]["AnalyzerProfile"], "Full")
            self.assertIn("--locked-mode", runner["parameters"]["BuildArgs"])
            self.assertNotIn("Framework", runner["parameters"])
            self.assertNotIn("-r", runner["parameters"]["BuildArgs"])

    def test_every_publish_is_no_restore_with_a_runtime(self):
        publishes = [link for link in self.links if ".publish-" in link["id"]]
        self.assertEqual(len(publishes), 9)
        for link in publishes:
            arguments = link["runner"]["parameters"]["BuildArgs"]
            self.assertEqual(arguments[:4], ["-r", "win-x64", "--self-contained", "--no-restore"], link["id"])
            self.assertEqual(link["depends"], [link["id"].split(".")[0] + ".restore"])
            self.assertTrue(link["output"].startswith(CONTEXT["delivery_root"] + "/"))
            for setting in ("WindowsAppSDKSelfContained=false", "PublishSingleFile=false"):
                expected = 0 if link["id"].endswith("-cli") else 1
                self.assertEqual(link["runner"]["dotnet"].count("-p:" + setting), expected, link["id"])

    def test_bethesda_differences(self):
        self.assertTrue(self.index["bmt.restore"]["runner"]["parameters"]["Full"])
        self.assertNotIn("-p:BuildTestsOnly=true", self.index["bmt.restore"]["runner"]["dotnet"])
        gui = self.index["bmt.publish-gui"]["runner"]
        self.assertTrue(gui["parameters"]["Full"])
        self.assertIn("-p:Platform=x64", gui["dotnet"])
        self.assertNotIn("-p:BuildTestsOnly=true", gui["dotnet"])
        cli = self.index["bmt.publish-cli"]["runner"]
        self.assertNotIn("Full", cli["parameters"])
        self.assertEqual(cli["dotnet"][6:9], ["-p:BuildTestsOnly=true", "-p:TargetFramework=net10.0", "-p:Platform=x64"])
        transcriber = self.index["bmt.publish-transcriber"]["runner"]
        self.assertNotIn("Framework", transcriber["parameters"])
        self.assertTrue(transcriber["dotnet"][1].endswith(r"BethesdaAudioTranscriber\BethesdaAudioTranscriber.csproj"))

    def test_per_application_frameworks_and_properties(self):
        self.assertIn("-p:TargetFramework=net10.0-windows10.0.26100.0", self.index["awe.publish-gui"]["runner"]["dotnet"])
        self.assertIn("-p:TargetFramework=net10.0-windows10.0.19041.0", self.index["otv.publish-gui"]["runner"]["dotnet"])
        self.assertIn("-p:PublishSingleFile=true", self.index["otv.publish-cli"]["runner"]["dotnet"])
        self.assertNotIn("-p:PublishSingleFile=true", self.index["otv.publish-gui"]["runner"]["dotnet"])
        self.assertNotIn("-p:PublishSingleFile=true", self.index["nmt.publish-cli"]["runner"]["dotnet"])

    def test_shared_builds_in_a_pinned_checkout(self):
        build = self.index["shared.build"]["runner"]
        self.assertEqual(build["wrapper"], "C:/dev/Multitool/AweMultitool/shared/Multitool.Shared/tools/scripts/build.ps1")
        self.assertEqual(build["dotnet"][:8], ["build", r"C:\dev\Multitool\AweMultitool\shared\Multitool.Shared\Multitool.Shared.slnx",
                                              "-m:2", "-nodeReuse:false", "-c", "Release", "--no-restore", "--no-incremental"])

    def test_linux_commands_and_labels(self):
        archive = self.index["otv.linux-archive"]["commands"][0]["argv"]
        self.assertEqual(archive[3:], ["C:/dev/Multitool/Multitool.Shared/tools/validation/prepare-linux-acceptance.py", "--source-only",
                                       "--label", "reh20261201-otv-a1", "--apps", "otv", "--committed-app", "otv",
                                       "--repository", "otv=C:/dev/Multitool/OTWINRe", "--corpus", "otv=C:/dev/Multitool/OTWINRe/Sample",
                                       "--fixture", "otv-dls=C:/Windows/System32/drivers/gm.dls"])
        self.assertNotIn("--corpus", self.index["bmt.linux-archive"]["commands"][0]["argv"])
        phase = self.index["awe.linux-phase"]["commands"][0]["argv"]
        self.assertEqual(phase[-8:], ["-Label", "reh20261201-awt-a1", "-Distribution", "Ubuntu-Local", "-User", "slfx77", "-Phase", "awt"])
        export = self.index["nmt.linux-export"]["commands"][0]["argv"]
        self.assertEqual(export[5:], ["--exec", "bash", "/mnt/c/dev/Multitool/Multitool.Shared/tools/validation/export-linux-publish.sh",
                                      "reh20261201-nmt-a1", "nmt", CONTEXT["delivery_root"] + "/NeversoftMultitool/NeversoftMultitool-CLI/linux-x64"])
        retry = by_id(compose(attempts={"awe": 2}))
        self.assertIn("reh20261201-awt-a2", retry["awe.linux-archive"]["commands"][0]["argv"])
        self.assertIn("reh20261201-otv-a1", retry["otv.linux-archive"]["commands"][0]["argv"])

    def test_rehearsal_requires_original_records_on_both_platforms(self):
        spec = chain.link_spec(self.index["nmt.smoke-cli"], attempt_dir="C:/r/private", attempt=1, tools=TOOLS,
                               facts={}, context=CONTEXT, table=TABLE)
        help_exe = spec["commands"][0]["argv"][0]
        check = spec["commands"][1]["argv"]
        self.assertTrue(check[3].endswith("/nmt-original-records-smoke.py"))
        self.assertEqual(check[4:], [help_exe, "C:/r/private/records", "--builds",
                                     "C:/dev/Multitool/NeversoftMultitool/Sample/Builds"])
        for key in ("nmt", "awe", "otv", "bmt"):
            archive = self.index[key + ".linux-archive"]["commands"][0]["argv"]
            phase = self.index[key + ".linux-phase"]["commands"][-1]["argv"]
            for argv in (archive, phase):
                self.assertEqual("--nmt-records" in argv, key == "nmt")

    def test_linux_rehearsal_rejects_mesh_only_neversoft_result(self):
        with tempfile.TemporaryDirectory() as root:
            options = types.SimpleNamespace(evidence=root, summary="summary.json", phase="nmt", nmt_records=True)
            (Path(root) / "source-only-nmt-final.json").write_text("{}")
            summary = Path(root) / options.summary
            for document in ({}, {"OriginalRecordsChecked": False}, {"OriginalRecordsChecked": "true"}):
                summary.write_text(json.dumps(document))
                with patch("sys.stderr", io.StringIO()):
                    self.assertEqual(chain.command_check_phase(options), 1)
            summary.write_text('{"OriginalRecordsChecked":true}')
            self.assertEqual(chain.command_check_phase(options), 0)

    def test_linux_links_are_not_run_without_a_guest(self):
        links = by_id(compose({**CONTEXT, "distribution": "", "user": ""}))
        self.assertEqual(chain.decide(links["awe.linux-prepare"], {}, {}), ("blocked", "--distribution and --user were not given"))
        self.assertIsNone(links["awe.linux-archive"].get("unavailable"))

    def test_relink_is_not_run_without_materials(self):
        links = by_id(compose({**CONTEXT, "materials": "", "inventory_sha256": ""}))
        self.assertTrue(links["nmt.relink"]["unavailable"].startswith("materials absent"))
        self.assertNotIn("nmt.relink", links["nmt.assemble"]["depends"])

    def test_outputs_do_not_count_what_later_links_add(self):
        export = self.index["bmt.linux-export"]["outputs"][0]
        self.assertEqual(export["exclude"], ["IMAGE-NATIVE-SOURCE.md"])
        transcriber = self.index["bmt.publish-transcriber"]["outputs"][0]
        self.assertEqual(transcriber["exclude"], ["IMAGE-NATIVE-SOURCE.md", "LICENSE", "THIRD_PARTY_LICENSES"])
        with tempfile.TemporaryDirectory() as folder:
            program = Path(folder) / "win-x64"
            program.mkdir()
            (program / "BethesdaAudioTranscriber.exe").write_bytes(b"MZ")
            link = {**self.index["bmt.publish-transcriber"], "outputs": [{**transcriber, "path": str(program)}]}
            before = chain.outputs_digest(link)
            (program / "IMAGE-NATIVE-SOURCE.md").write_text("bound")
            (program / "LICENSE").write_text("text")
            self.assertEqual(chain.outputs_digest(link), before)
            (program / "BethesdaAudioTranscriber.dll").write_bytes(b"MZ")
            self.assertNotEqual(chain.outputs_digest(link), before)

    def test_dotnet_arguments_refuse_what_the_runner_refuses(self):
        with self.assertRaises(ValueError):
            chain.runner_dotnet_arguments(profile="Application", action="restore", target="x", max_nodes=1, framework="net10.0")
        with self.assertRaises(ValueError):
            chain.runner_dotnet_arguments(profile="Application", action="publish", target="x", max_nodes=1, analyzer_profile="Development")
        shared = chain.runner_dotnet_arguments(profile="Application", action="build", target="x", max_nodes=4, isolated=False, key="abc")
        self.assertEqual(shared[-2:], ["-p:UseSharedCompilation=true", "-p:SharedCompilationId=multitool-v1-abc"])

    def test_pwsh_invocation_quotes_arrays_and_switches(self):
        text = chain.pwsh_invocation("C:/a b/build.ps1", {"Action": "publish", "Isolated": True, "Full": False, "MaxNodes": 1,
                                                          "Property": ["Platform=x64"], "BuildArgs": ["-r", "win-x64", "-o", "D:/it's"]})
        self.assertEqual(text, "& 'C:/a b/build.ps1' -Action 'publish' -Isolated -MaxNodes 1 -Property @('Platform=x64') "
                               "-BuildArgs @('-r','win-x64','-o','D:/it''s')")

    def test_log_folder_must_not_need_quoting(self):
        with self.assertRaises(ValueError):
            chain.logger_arguments("C:/run root/links/x")

    def test_table_refuses_a_gated_kind_without_a_floor(self):
        broken = json.loads(json.dumps(TABLE))
        broken["kinds"]["smoke-cli"]["floor"] = None
        with self.assertRaises(ValueError):
            chain.validate_table(broken)


class SpecTests(unittest.TestCase):
    def setUp(self):
        self.index = by_id(compose())

    def test_spec_resolves_placeholders_and_carries_the_exact_sdk(self):
        link = self.index["otv.restore"]
        facts = {"locks:otv": "LOCKS", "head:otv": "HEAD"}
        spec = chain.link_spec(link, attempt_dir="C:/r/links/otv.restore/a1", attempt=1, tools=TOOLS, facts=facts,
                               context=CONTEXT, table=TABLE)
        self.assertEqual(spec["environment"]["DOTNET_ROOT"], r"C:\dev\tools\dotnet10.0.401")
        self.assertEqual(spec["environment"]["DOTNET_MULTILEVEL_LOOKUP"], "0")
        self.assertEqual(spec["runner"]["parameters"]["BuildArgs"][-2],
                         "-flp:LogFile=C:/r/links/otv.restore/a1/msbuild.log;Verbosity=normal;Encoding=UTF-8")
        self.assertEqual(spec["commands"][0]["argv"][-2:], ["--expected", "LOCKS"])
        self.assertEqual(spec["commands"][0]["argv"][0], "C:/Python/python.exe")
        self.assertEqual(spec["cwd"], "C:/dev/Multitool/OTWINRe")
        self.assertEqual(spec["runner"]["wrapper"], "C:/dev/Multitool/OTWINRe/tools/scripts/build.ps1")
        gate = spec["gate"]
        self.assertEqual((gate["lease_root"], gate["probe_root"], gate["min_free_gb"], gate["timeout_seconds"]),
                         (CONTEXT["run_root"], CONTEXT["run_root"] + "/gate", 4, 30))
        self.assertTrue(gate["module"].endswith("Multitool.Shared/tools/scripts/Multitool.Build.psm1"))
        self.assertIsNone(spec["hold_slot"])

    def test_hold_slot_for_smoke_and_none_for_ungated_links(self):
        smoke = chain.link_spec(self.index["otv.smoke-cli"], attempt_dir="C:/r/a1", attempt=1, tools=TOOLS, facts={},
                                context=CONTEXT, table=TABLE)
        self.assertEqual(smoke["hold_slot"]["lease_root"], CONTEXT["run_root"] + "/gate")
        self.assertEqual(smoke["commands"][1]["stdout"], "C:/r/a1/capabilities.json")
        self.assertTrue(smoke["commands"][0]["argv"][0].endswith("OregonTrailViewer-CLI/win-x64/OregonTrailViewer.exe"))
        archive = chain.link_spec(self.index["awe.source-archive"], attempt_dir="C:/r/a2", attempt=2, tools=TOOLS, facts={},
                                  context=CONTEXT, table=TABLE)
        self.assertIsNone(archive["gate"])
        self.assertIn("a2", archive["commands"][0]["argv"])

    def test_awe_smoke_exercises_published_archive_command_and_original_catalogs(self):
        smoke = chain.link_spec(self.index["awe.smoke-cli"], attempt_dir="C:/r/a2", attempt=2, tools=TOOLS,
                                facts={}, context=CONTEXT, table=TABLE)
        probe, = (cmd for cmd in smoke["commands"]
                  if any(arg.endswith("/awt-archive-smoke.py") for arg in cmd["argv"]))
        self.assertNotIn("--fixture-only", probe["argv"])
        self.assertEqual(probe["argv"][-4:], [
            CONTEXT["delivery_root"] + "/AweMultitool/AweMultitool-CLI/win-x64/AweMultitool.exe",
            "C:/r/a2/archive-smoke", "--corpus", CONTEXT["workspace"] + "/AweMultitool/Sample/Builds"])
        self.assertEqual(probe["stdout"], "C:/r/a2/archive-summary.json")

    def test_oregon_smoke_uses_both_original_modules_and_an_isolated_export_folder(self):
        spec = chain.link_spec(self.index["otv.smoke-cli"], attempt_dir="C:/r/a3", attempt=3, tools=TOOLS,
                               facts={}, context=CONTEXT, table=TABLE)
        helper = "tools/validation/otv-original-resources-smoke.py"
        self.assertIn(helper, TABLE["tooling"])
        probe, = (cmd for cmd in spec["commands"] if any(arg.endswith(helper) for arg in cmd["argv"]))
        self.assertEqual(probe["argv"][-3:], [
            spec["commands"][0]["argv"][0], CONTEXT["workspace"] + "/OTWINRe/Sample/Oregon Trail CD/OTWIN32",
            "C:/r/a3/resources"])
        self.assertEqual(probe["stdout"], "C:/r/a3/resource-summary.log")

    def test_child_environment_puts_the_sdk_first(self):
        environment = chain.child_environment(CONTEXT, base={"PATH": r"C:\Program Files\dotnet", "OTHER": "x"})
        self.assertTrue(environment["PATH"].startswith(r"C:\dev\tools\dotnet10.0.401"))
        self.assertTrue(environment["PATH"].endswith(r"C:\Program Files\dotnet"))
        self.assertEqual((environment["DOTNET_ROOT"], environment["DOTNET_MULTILEVEL_LOOKUP"], environment["OTHER"]),
                         (r"C:\dev\tools\dotnet10.0.401", "0", "x"))
        self.assertEqual(environment["MULTITOOL_BUILD_SESSION_ID"], CONTEXT["session_id"])

    def test_dry_run_spec_and_comparison(self):
        link = self.index["bmt.publish-cli"]
        spec = chain.dry_run_spec(link, "C:/r/dryrun/bmt.publish-cli")
        self.assertTrue(spec["runner"]["parameters"]["DryRun"])
        self.assertEqual(spec["commands"], [])
        expected = chain.expected_dotnet(link, "C:/r/dryrun/bmt.publish-cli")
        printed = "Dry run: no admission locks.\n" + json.dumps({"Arguments": [expected[0], expected[1].upper(), *expected[2:]]}, indent=2)
        self.assertEqual(chain.compare_dry_run(expected, chain.dry_run_arguments(printed)), "")
        wrong = json.dumps({"Arguments": [*expected[:-1], "-p:UseSharedCompilation=true"]})
        self.assertIn("argument", chain.compare_dry_run(expected, chain.dry_run_arguments("Dry run:\n" + wrong)))
        self.assertEqual(chain.compare_dry_run(expected, chain.dry_run_arguments("nothing")), "the dry run printed no plan")


class GateTests(unittest.TestCase):
    """What the driver concludes from console.log: a refusal is 'not run' and stops the chain; a failure does not."""

    def setUp(self):
        self.index = by_id(compose())
        self.admitted = "REHEARSAL-GATE: admitted, chain slot 1/2; ...\r\nREHEARSAL-GATE: started the link x\r\n"

    def classify(self, name, console, code=0, timed_out=False):
        return chain.classify(self.index[name], exit_code=code, timed_out=timed_out, console=console)

    def test_held_and_not_admitted_are_refusals(self):
        held = self.classify("awe.build", "REHEARSAL-GATE: HELD: an SDK, test or application process runs: dotnet.\r\n", 3)
        self.assertEqual(held[0], "refused")
        self.assertTrue(held[1].startswith("held"))
        self.assertEqual(chain.refusal_exit(held[1]), 3)
        late = self.classify("awe.build", "REHEARSAL-GATE: admitted, chain slot 2/2\nREHEARSAL-GATE: HELD: a process started meanwhile\n", 3)
        self.assertEqual(chain.refusal_exit(late[1]), 3)
        memory = self.classify("awe.build", "REHEARSAL-GATE: NOT ADMITTED: Timed out waiting for build admission.\n", 4)
        self.assertEqual((memory[0], chain.refusal_exit(memory[1])), ("refused", 4))
        probe = self.classify("nmt.smoke-cli", "REHEARSAL-GATE: admitted, chain slot 1/2\nREHEARSAL-GATE: NOT ADMITTED: the other build slot is in use\n", 4)
        self.assertEqual((probe[0], chain.refusal_exit(probe[1])), ("refused", 4))

    def test_a_gate_that_did_not_report_is_a_refusal(self):
        self.assertEqual(self.classify("preflight", "pwsh: cannot find the module\n", 1)[0], "refused")

    def test_runner_admission(self):
        admitted = self.admitted + "Build slot 2/2; session x; physical available 9 GiB.\r\ndotnet build ...\r\n"
        self.assertEqual(self.classify("awe.build", admitted, 0), ("pass", ""))
        three_slot_runner = self.admitted + "Build slot 3/3; session x; physical available 9 GiB.\r\n"
        self.assertEqual(self.classify("awe.build", three_slot_runner, 0), ("pass", ""))
        self.assertEqual(self.classify("awe.build", admitted, 1), ("fail", "exit 1"))
        waited = self.classify("awe.build", self.admitted + "REHEARSAL-LINK: the runner stopped: Timed out waiting for build admission.\n", 1)
        self.assertEqual(waited[0], "refused")
        broken = self.classify("awe.build", self.admitted + "REHEARSAL-LINK: the runner stopped: Contradictory values\n", 1)
        self.assertEqual(broken[0], "fail")

    def test_hold_slot_admission_and_timeout(self):
        self.assertEqual(self.classify("otv.smoke-cli", self.admitted + "REHEARSAL-LINK: admitted, slot 2/2\n", 0)[0], "pass")
        self.assertEqual(self.classify("otv.smoke-cli", self.admitted + "REHEARSAL-LINK: admitted, slot 3/3\n", 0)[0], "pass")
        self.assertEqual(self.classify("otv.smoke-cli", self.admitted + "REHEARSAL-LINK: not admitted to the second slot\n", 4)[0], "refused")
        self.assertEqual(self.classify("bmt.linux-phase", self.admitted, None, timed_out=True)[0], "timeout")
        self.assertEqual(self.classify("awe.source-archive", "", 0), ("pass", ""))
        self.assertEqual(self.classify("awe.source-archive", "", 2), ("fail", "exit 2"))


class DecideTests(unittest.TestCase):
    def setUp(self):
        self.links = compose()
        self.index = by_id(self.links)

    def test_first_run_passes_everything_then_skips_everything(self):
        facts = facts_for(self.links)
        state, stop = chain.walk(self.links, {}, facts, lambda link: "pass")
        self.assertEqual(stop, "end of chain")
        self.assertTrue(all(state[link["id"]]["status"] == "pass" for link in self.links))
        ran = []
        chain.walk(self.links, state, facts, lambda link: ran.append(link["id"]) or "pass")
        self.assertEqual(ran, [])

    def test_changed_input_reruns_only_what_reads_it(self):
        facts = facts_for(self.links)
        state, _ = chain.walk(self.links, {}, facts, lambda link: "pass")
        facts["head:otv"] = "v2"
        self.assertEqual(chain.decide(self.index["otv.restore"], state, facts), ("run", "inputs changed: head:otv"))
        self.assertEqual(chain.decide(self.index["nmt.restore"], state, chain.with_result_facts(state, facts))[0], "skip")
        ran = []
        chain.walk(self.links, state, facts, lambda link: ran.append(link["id"]) or "pass")
        self.assertEqual(set(ran), {link["id"] for link in self.links if link["id"].startswith("otv.")} | {"delivery.check"})

    def test_failure_blocks_dependents_and_spares_independent_links(self):
        facts = facts_for(self.links)
        state, stop = chain.walk(self.links, {}, facts, lambda link: "fail" if link["id"] == "awe.restore" else "pass")
        self.assertEqual(stop, "end of chain")
        self.assertEqual(state["awe.restore"]["status"], "fail")
        for name in ("awe.build", "awe.publish-gui", "awe.publish-cli", "awe.smoke-cli", "awe.assemble", "awe.check"):
            self.assertEqual((state[name]["status"], chain.status_of(self.index[name], state)), ("not run", "not run"), name)
        for name in ("shared.build", "otv.publish-gui", "bmt.publish-cli", "awe.linux-phase", "awe.source-archive"):
            self.assertEqual(state[name]["status"], "pass", name)

    def test_build_failure_does_not_block_the_publishes(self):
        facts = facts_for(self.links)
        state, _ = chain.walk(self.links, {}, facts, lambda link: "fail" if link["id"] == "nmt.build" else "pass")
        self.assertEqual((state["nmt.build"]["status"], state["nmt.publish-gui"]["status"], state["nmt.check"]["status"]), ("fail", "pass", "pass"))

    def test_refusal_stops_the_chain_and_records_nothing_as_failed(self):
        facts = facts_for(self.links)
        state, stop = chain.walk(self.links, {}, facts, lambda link: "refused" if link["id"] == "otv.build" else "pass")
        self.assertEqual(stop, "stopped at otv.build: refused")
        self.assertEqual(chain.status_of(self.index["otv.build"], state), "not run")
        self.assertNotIn("nmt.restore", state)
        self.assertEqual(state["awe.smoke-cli"]["status"], "pass")
        resumed, stop = chain.walk(self.links, state, facts, lambda link: "pass")
        self.assertEqual((stop, resumed["otv.build"]["status"], resumed["awe.restore"]["attempt"]), ("end of chain", "pass", 1))

    def test_timeout_stops_the_chain_as_a_failure(self):
        facts = facts_for(self.links)
        state, stop = chain.walk(self.links, {}, facts, lambda link: "timeout" if link["id"] == "nmt.linux-phase" else "pass")
        self.assertEqual((stop, state["nmt.linux-phase"]["status"]), ("stopped at nmt.linux-phase: over its time limit", "fail"))
        self.assertNotIn("bmt.linux-prepare", state)

    def test_failed_linux_phase_needs_a_new_label(self):
        facts = facts_for(self.links)
        state, _ = chain.walk(self.links, {}, facts, lambda link: "fail" if link["id"] == "bmt.linux-phase" else "pass")
        self.assertEqual((state["bmt.linux-archive"]["status"], state["bmt.linux-prepare"]["status"]), ("stale", "stale"))
        self.assertEqual(chain.decide(self.index["bmt.linux-archive"], state, facts)[0], "run")
        retry = compose(attempts={"bmt": 2})
        resumed, _ = chain.walk(retry, state, facts, lambda link: "pass")
        self.assertEqual((resumed["bmt.linux-phase"]["status"], resumed["bmt.linux-phase"]["attempt"]), ("pass", 2))
        self.assertEqual(resumed["otv.linux-phase"]["attempt"], 1)

    def test_any_failed_linux_link_uses_up_its_label(self):
        facts = facts_for(self.links)
        for name in ("awe.linux-archive", "awe.linux-prepare", "awe.linux-phase"):
            records, attempts = chain.apply_outcome(self.index[name], {}, facts if name == "awe.linux-archive" else
                                                    {**facts, "result:awe.linux-archive": "x", "result:awe.linux-prepare": "y"},
                                                    "fail", attempts={})
            self.assertEqual(attempts, {"awe": 2}, name)
        records, attempts = chain.apply_outcome(self.index["awe.linux-prepare"], {}, facts, "refused", attempts={})
        self.assertEqual(attempts, {})

    def test_missing_outputs_rerun_a_passed_link(self):
        facts = facts_for(self.links)
        state, _ = chain.walk(self.links, {}, facts, lambda link: "pass")
        self.assertEqual(chain.decide(self.index["awe.publish-gui"], state, chain.with_result_facts(state, facts), outputs_present=False),
                         ("run", "recorded outputs are missing or changed"))

    def test_log_paths_of_an_attempt_are_not_inputs(self):
        facts = {**facts_for(self.links), "result:awe.restore": "restored"}
        first = self.index["awe.publish-gui"]
        spec_a = chain.link_spec(first, attempt_dir="C:/r/a1", attempt=1, tools=TOOLS, facts=facts, context=CONTEXT, table=TABLE)
        spec_b = chain.link_spec(first, attempt_dir="C:/r/a2", attempt=2, tools=TOOLS, facts=facts, context=CONTEXT, table=TABLE)
        self.assertNotEqual(spec_a["runner"]["parameters"]["BuildArgs"], spec_b["runner"]["parameters"]["BuildArgs"])
        moved = by_id(compose({**CONTEXT, "delivery_root": "D:/elsewhere"}))["awe.publish-gui"]
        self.assertNotEqual(chain.fingerprint(first, facts), chain.fingerprint(moved, facts))
        self.assertEqual(chain.fingerprint(first, facts), chain.fingerprint(by_id(compose())["awe.publish-gui"], facts))

    def test_a_missing_fact_is_an_error(self):
        with self.assertRaises(KeyError):
            chain.fingerprint(self.index["awe.restore"], {"head:awe": "x"})


class RecordTests(unittest.TestCase):
    def setUp(self):
        self.links = compose()

    def test_clean_run_proposes_row_two(self):
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "pass")
        lines = chain.record_lines(self.links, state, {"awe": True, "bmt": True})
        self.assertEqual(len(lines), len(self.links) + 4)
        self.assertTrue(lines[-1].endswith("Row 2: every link passed on recorded inputs; proposed for acceptance."))
        self.assertIn(f"Links: {len(self.links)} pass, 0 fail, 0 not run.", lines[-1])

    def test_dirty_inputs_keep_row_two_open_even_when_every_link_passes(self):
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "pass")
        verdict = chain.row2_verdict(self.links, state, {"awe": True, "bmt": False, "nmt": False})
        self.assertEqual(verdict, {"accept": False, "open_links": [], "unrecorded_inputs": ["bmt", "nmt"]})

    def test_binding_comes_before_the_manifest_and_is_not_required(self):
        ids = [link["id"] for link in self.links]
        self.assertLess(ids.index("nmt.relink"), ids.index("nmt.assemble"))
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "fail" if link["id"] == "nmt.relink" else "pass")
        self.assertEqual((state["nmt.relink"]["status"], state["nmt.assemble"]["status"], state["nmt.check"]["status"]), ("fail", "pass", "pass"))
        facts = facts_for(self.links)
        state, _ = chain.walk(self.links, {}, facts, lambda link: "pass")
        facts["binding:nmt"] = "bound"
        ran = []
        chain.walk(self.links, state, facts, lambda link: ran.append(link["id"]) or "pass")
        self.assertEqual(ran, ["nmt.assemble", "nmt.check", "delivery.check"])

    def test_delivery_links_do_not_decide_row_two(self):
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "fail" if link["id"].endswith(".relink") else "pass")
        self.assertTrue(chain.row2_verdict(self.links, state, {"all": True})["accept"])
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "fail" if link["id"] == "otv.linux-phase" else "pass")
        verdict = chain.row2_verdict(self.links, state, {"all": True})
        self.assertEqual(verdict["open_links"], ["otv.linux-archive", "otv.linux-prepare", "otv.linux-phase"])

    def test_every_link_is_named_with_one_of_three_words(self):
        state, _ = chain.walk(self.links, {}, facts_for(self.links), lambda link: "refused" if link["id"] == "awe.build" else "pass")
        rows = chain.record_lines(self.links, state, {})[2:2 + len(self.links)]
        self.assertEqual([row.split(" | ")[0].lstrip("| ") for row in rows], [link["id"] for link in self.links])
        self.assertTrue(all(row.split(" | ")[1] in ("pass", "fail", "not run") for row in rows))

    def test_the_record_states_the_exact_sdk(self):
        observations = {"trees": {"nmt": {"head": "c" * 40, "gitlink": SHARED, "dirty_inputs": []}},
                        "sdk": {"nmt": "10.0.401", "shared": "10.0.401"}, "guest": {"sdk": {"nmt": "10.0.401"}}}
        text = chain.record_markdown(self.links, {}, observations, {**CONTEXT, "run_id": "reh-1", "now": "t"}, "end of chain")
        self.assertIn("The Windows SDK configured for this rehearsal is 10.0.401 at C:/dev/tools/dotnet10.0.401", text)
        self.assertIn("DOTNET_MULTILEVEL_LOOKUP=0", text)
        self.assertIn("SDKs observed in the input trees: nmt 10.0.401, shared 10.0.401. Guest: nmt 10.0.401.", text)
        document = chain.record_document(self.links, {}, observations, CONTEXT, "end", {"left_running": ["x"]})
        self.assertEqual(document["inputs"]["toolchain"]["environment"]["DOTNET_MULTILEVEL_LOOKUP"], "0")
        self.assertEqual(document["left_running"], ["x"])


class FactTests(unittest.TestCase):
    def observations(self):
        tree = lambda head: {"head": head, "gitlink": SHARED, "submodule_head": SHARED, "submodule_clean": True,
                             "dirty_inputs": [], "dirty_entries": [], "locks": {"a": "1"}, "legacy": []}
        return {"trees": {"shared": {**tree(SHARED), "gitlink": None}, **{key: tree(key * 13 + "a") for key in ("awe", "otv", "nmt", "bmt")}},
                "sdk": {key: "10.0.401" for key in ("shared", "awe", "otv", "nmt", "bmt")},
                "sdk_root": {"root": CONTEXT["dotnet_root"], "host": "C:/dev/tools/dotnet10.0.401/dotnet.exe", "sdks": ["10.0.401"]},
                "tooling": {"differs_from_s": False, "dirty": []}, "tools": {"pwsh": "7.5.4", "python": "3.15.2"},
                "guest": {"sdk": {"awe": "not prepared"}, "memory": "8GB"}, "materials": "absent", "bindings": {"awe": "absent"},
                "delivery_findings": []}

    def test_preflight_lists_missing_external_inputs_without_requiring_them_for_a_build(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            context = {**CONTEXT, "workspace": str(root)}
            fixture = root / "original sound bank.dls"
            apps = [{**app, "fixtures": [f"otv-dls={fixture}"] if app["key"] == "otv" else []}
                    for app in TABLE["apps"]]
            table = {**TABLE, "apps": apps}
            notes = chain.external_input_notes(table, context)
            self.assertEqual([note.split(":")[0] for note in notes],
                             ["awe.linux-archive", "otv.linux-archive", "otv.linux-archive", "nmt.linux-archive"])
            self.assertIn(str(fixture), notes[2])
            for app in apps:
                if app.get("corpus"):
                    (root / app["folder"] / "Sample").mkdir(parents=True)
            fixture.write_bytes(b"sample")
            self.assertEqual(chain.external_input_notes(table, context), [])
            self.assertEqual(chain.preflight_findings(self.observations(), context), [])

    def test_a_clean_preflight_and_its_findings(self):
        observations = self.observations()
        self.assertEqual(chain.preflight_findings(observations, CONTEXT, {"awe.restore": ""}), [])
        observations["sdk"]["nmt"] = "11.0.100"
        observations["trees"]["bmt"]["gitlink"] = "8a74bc10" + "0" * 32
        observations["sdk_root"]["sdks"] = ["10.0.404"]
        findings = chain.preflight_findings(observations, CONTEXT, {"awe.restore": "argument 3: printed 'x'"})
        self.assertIn("nmt: selects SDK 11.0.100, not 10.0.401", findings)
        self.assertTrue(any(item.startswith("bmt: the committed gitlink") for item in findings))
        self.assertTrue(any("holds no SDK 10.0.401" in item for item in findings))
        self.assertTrue(any(item.startswith("awe.restore: the dry run differs") for item in findings))

    def test_facts_cover_every_input_of_every_link(self):
        facts = chain.facts_from_observations(self.observations(), CONTEXT)
        facts.update({f"guest_sdk:{key}": "x" for key in ("otv", "nmt", "bmt")})
        facts.update({f"binding:{key}": "absent" for key in ("otv", "nmt", "bmt")})
        for link in compose():
            missing = [name for name in link["inputs"] if not name.startswith("result:") and name not in facts]
            self.assertEqual(missing, [], link["id"])

    def test_lock_notes_name_a_lock_that_differs_from_head(self):
        observations = {"trees": {"nmt": {"illink": {"src/a/packages.lock.json": "10.0.15"},
                                          "illink_head": {"src/a/packages.lock.json": "10.0.12"}}}}
        self.assertEqual(chain.lock_notes(observations), ["nmt: src/a/packages.lock.json names ILLink 10.0.15 in the working tree, 10.0.12 at HEAD"])

    def test_guest_environment_and_wslconfig(self):
        log = "2026-12-01\nLinux\n.NET SDK:\n Version:           10.0.401\n Commit:  abc\n"
        self.assertEqual(chain.environment_sdk(log), "10.0.401")
        self.assertEqual(chain.wslconfig_memory("[wsl2]\nmemory=8GB\nprocessors=4\n"), "8GB")
        self.assertEqual(chain.wslconfig_memory("[other]\nmemory=1GB\n"), "not set")


class DirtyTests(unittest.TestCase):
    def test_only_build_inputs_count(self):
        status = [(" M", "src/NeversoftMultitool/packages.lock.json"), (" M", "tests/NeversoftMultitool.Tests/A.cs"),
                  ("??", "tools/research/x.py"), (" M", "docs/formats/a.md"), (" M", "README.md"), (" M", "CLAUDE.md"),
                  ("??", "tests/contract-inventory.json"), (" M", "Directory.Packages.props"), (" M", "THIRD-PARTY-NOTICES.md"),
                  ("R ", "src/New.cs")]
        nmt = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        result = chain.dirty_build_inputs(status, nmt["input_roots"], TABLE["input_files"], TABLE["input_suffixes"])
        self.assertEqual(result, ["Directory.Packages.props", "THIRD-PARTY-NOTICES.md", "src/NeversoftMultitool/packages.lock.json",
                                  "src/New.cs", "tests/NeversoftMultitool.Tests/A.cs"])
        shared = TABLE["shared"]
        self.assertEqual(chain.dirty_build_inputs([(" M", "pending-cleanup.csv"), (" M", "INTER-SESSION.md")], shared["input_roots"],
                                                  TABLE["input_files"], TABLE["input_suffixes"]), [])

    def test_porcelain_z_with_a_rename(self):
        data = b" M src/a.cs\0R  src/new.cs\0src/old.cs\0?? tools/x.py\0"
        self.assertEqual(chain.parse_porcelain_z(data), [(" M", "src/a.cs"), ("R ", "src/new.cs"), ("??", "tools/x.py")])


class ArchiveRootTests(unittest.TestCase):
    """NMT's Windows links build its committed, allowlisted archive extracted outside every repository (option A of
    December 3); every other application builds its checkout exactly as before."""

    ROOT = "C:/dev/Multitool/_rehearsal-sources-20261203/nmt-{fact:head12:nmt}"
    WINDOWS = ("nmt.restore", "nmt.build", "nmt.publish-gui", "nmt.publish-cli")

    def setUp(self):
        self.links = compose()
        self.index = by_id(self.links)

    def test_only_nmts_windows_links_change(self):
        unmarked = json.loads(json.dumps(TABLE))
        for app in unmarked["apps"]:
            app.pop("windows_source", None)
        before = by_id(chain.compose_links(unmarked, CONTEXT))
        self.assertEqual(set(self.index) - set(before), {"nmt.windows-source"})
        self.assertEqual(set(before) - set(self.index), set())
        changed = sorted(name for name in before if json.dumps(before[name]) != json.dumps(self.index[name]))
        self.assertEqual(changed, sorted([*self.WINDOWS, "nmt.linux-archive"]))
        self.assertEqual(json.dumps(before["nmt.smoke-cli"]), json.dumps(self.index["nmt.smoke-cli"]))
        self.assertEqual(before["nmt.restore"]["runner"]["wrapper"], "C:/dev/Multitool/NeversoftMultitool/tools/scripts/build.ps1")
        self.assertEqual([app["key"] for app in TABLE["apps"] if chain.builds_archive(app)], ["nmt"])

    def test_the_new_link_precedes_the_restore_and_reads_the_commit(self):
        ids = [link["id"] for link in self.links]
        self.assertEqual(ids[ids.index("nmt.windows-source") + 1], "nmt.restore")
        self.assertEqual(ids[ids.index("nmt.windows-source") - 1], "otv.smoke-cli")
        link = self.index["nmt.windows-source"]
        self.assertEqual((link["depends"], link["inputs"]), (["preflight"], ["head:nmt", "pin:nmt", "tooling"]))
        self.assertTrue(link["gate"] and link["row2"])
        self.assertFalse(link["hold_slot"] or link["runner"])
        extract, dry_runs = (command["argv"] for command in link["commands"])
        self.assertEqual(extract[3:5], ["C:/dev/Multitool/Multitool.Shared/tools/validation/rehearsal_delivery.py", "windows-source"])
        self.assertEqual(extract[extract.index("--root") + 1], self.ROOT)
        self.assertEqual(extract[extract.index("--manifest") + 1], self.ROOT + ".manifest.json")
        self.assertEqual(dry_runs[4:], ["check-dry-runs", "--context", CONTEXT["run_root"] + "/context.json", "--app", "nmt",
                                        "--attempt", "{attempt}"])
        self.assertEqual(link["outputs"], [{"path": self.ROOT + ".manifest.json"},
                                           {"path": self.ROOT, "listed_in": self.ROOT + ".manifest.json"}])

    def test_the_windows_links_build_the_extracted_folder(self):
        target = self.ROOT.replace("/", "\\")
        for name in self.WINDOWS:
            link = self.index[name]
            self.assertEqual((link["cwd"], link["scope_root"]), (self.ROOT, self.ROOT), name)
            self.assertEqual(link["runner"]["wrapper"], self.ROOT + "/tools/scripts/build.ps1", name)
            self.assertTrue(link["runner"]["dotnet"][1].startswith(target + "\\"), name)
            self.assertIn("result:nmt.windows-source", link["inputs"], name)
            self.assertFalse({"dirty:nmt", "locks:nmt"} & set(link["inputs"]), name)
            self.assertEqual(link["source_link"], "nmt.windows-source")
            args = link["runner"]["dotnet"]
            self.assertFalse(any(a.startswith("-p:SourceRevisionId=") for a in args), name)
            for stamp in ("-p:MultitoolAppRevision={fact:head:nmt}", "-p:MultitoolSharedRevision=" + SHARED,
                          "-p:MultitoolArchiveRoot=" + self.ROOT):
                self.assertEqual(stamp in args, name != "nmt.restore", name)
        self.assertEqual(self.index["nmt.restore"]["depends"], ["nmt.windows-source"])
        locks, consumer = (command["argv"] for command in self.index["nmt.restore"]["commands"])
        self.assertEqual(locks[4:], ["check-locks", "--root", self.ROOT, "--manifest", self.ROOT + ".manifest.json"])
        self.assertEqual(consumer[consumer.index("--root") + 1], "C:/dev/Multitool/NeversoftMultitool")
        self.assertEqual(consumer[consumer.index("--restore-root") + 1], self.ROOT)
        for key in ("nmt", "awe", "bmt", "otv"):
            self.assertIn("--require-assets", self.index[f"{key}.restore"]["commands"][1]["argv"])
        for name in ("nmt.publish-gui", "nmt.publish-cli"):
            locks, verify = (command["argv"] for command in self.index[name]["commands"])
            self.assertEqual(locks[-2:], ["--manifest", self.ROOT + ".manifest.json"])
            self.assertEqual(verify[verify.index("--source-root") + 1], self.ROOT)
            self.assertEqual(verify[verify.index("--commit") + 1], "{fact:head:nmt}")
            self.assertEqual(verify[verify.index("--shared-commit") + 1], SHARED)
        other = self.index["otv.restore"]
        self.assertEqual(other["depends"], ["preflight"])
        self.assertIn("dirty:otv", other["inputs"])
        self.assertNotIn("source_link", other)

    def test_the_spec_and_the_dry_run_name_the_folder_of_the_head(self):
        head = "986df3c5db639e38947c6f597be6c0970c4ee2db"
        facts = chain.derived_facts({"head:nmt": head})
        self.assertEqual(facts["head12:nmt"], "986df3c5db63")
        folder = "C:/dev/Multitool/_rehearsal-sources-20261203/nmt-986df3c5db63"
        link = self.index["nmt.publish-cli"]
        spec = chain.link_spec(link, attempt_dir="C:/r/a1", attempt=1, tools=TOOLS, facts=facts, context=CONTEXT, table=TABLE)
        self.assertEqual((spec["cwd"], spec["runner"]["wrapper"]), (folder, folder + "/tools/scripts/build.ps1"))
        props = spec["runner"]["parameters"]["Property"]
        self.assertIn(f"MultitoolAppRevision={head}", props)
        self.assertIn(f"MultitoolArchiveRoot={folder}", props)
        self.assertIn(f"MultitoolSharedRevision={SHARED}", props)
        self.assertEqual(spec["commands"][1]["argv"][spec["commands"][1]["argv"].index("--source-root") + 1], folder)
        dry = chain.dry_run_spec(link, "C:/r/dryrun/nmt.publish-cli", facts)
        self.assertEqual(dry["runner"]["wrapper"], folder + "/tools/scripts/build.ps1")
        expected = chain.expected_dotnet(link, "C:/r/dryrun/nmt.publish-cli", facts)
        self.assertEqual(expected[1], folder.replace("/", "\\") + r"\src\NeversoftMultitool\NeversoftMultitool.csproj")
        with self.assertRaises(KeyError):
            chain.expected_dotnet(link, "C:/r/dryrun/nmt.publish-cli")
        self.assertEqual(chain.expected_dotnet(self.index["otv.build"], "C:/r/x"), chain.expected_dotnet(self.index["otv.build"], "C:/r/x", facts))

    def test_a_build_sources_root_inside_a_repository_is_refused(self):
        with tempfile.TemporaryDirectory() as folder:
            workspace = Path(folder).as_posix()
            (Path(folder) / "elsewhere" / ".git").mkdir(parents=True)
            context = {**CONTEXT, "workspace": workspace}
            self.assertEqual(chain.build_sources_findings({**context, "build_sources_root": f"{workspace}/_sources"}, TABLE), [])
            named = chain.build_sources_findings({**context, "build_sources_root": f"{workspace}/NeversoftMultitool/x"}, TABLE)
            self.assertIn(f"inside the repository {workspace}/NeversoftMultitool", named)
            found = chain.build_sources_findings({**context, "build_sources_root": f"{workspace}/elsewhere/sources"}, TABLE)
            self.assertTrue(any(item.startswith("under a folder with a .git") for item in found), found)
            unmarked = json.loads(json.dumps(TABLE))
            unmarked["apps"] = [app for app in unmarked["apps"] if not chain.builds_archive(app)]
            self.assertEqual(chain.build_sources_findings({**context, "build_sources_root": f"{workspace}/elsewhere/x"}, unmarked), [])
        observations = {"trees": {}, "sdk_root": {"host": "x", "sdks": ["10.0.401"]}, "tooling": {"differs_from_s": False},
                        "tools": {"pwsh": "7.5.4", "python": "3.15.2"}, "build_sources_findings": ["inside the repository R"]}
        self.assertEqual(chain.preflight_findings(observations, CONTEXT), ["build sources root: inside the repository R"])

    def test_the_build_folder_output_counts_only_the_files_of_its_manifest(self):
        delivery = chain.load_sibling("rehearsal_delivery")
        with tempfile.TemporaryDirectory() as folder:
            context = {**CONTEXT, "build_sources_root": Path(folder).as_posix()}
            link = by_id(compose(context))["nmt.windows-source"]
            facts = chain.derived_facts({"head:nmt": "c" * 40})
            self.assertEqual(chain.outputs_digest(link, facts), "")
            root = Path(folder) / ("nmt-" + "c" * 12)
            (root / "src").mkdir(parents=True)
            (root / "src" / "packages.lock.json").write_bytes(b"{}\n")
            manifest = {"files": [{"path": "src/packages.lock.json", "bytes": 3, "blob": delivery.git_blob_id(b"{}\n")}]}
            Path(str(root) + ".manifest.json").write_text(json.dumps(manifest), encoding="utf-8")
            first = chain.outputs_digest(link, facts)
            self.assertTrue(first)
            (root / "src" / "obj").mkdir()
            (root / "src" / "obj" / "project.assets.json").write_text("{}")
            self.assertEqual(chain.outputs_digest(link, facts), first)
            self.assertEqual(chain.outputs_digest(link), "")
            self.assertEqual(chain.manifest_lock_findings(root, manifest), [])
            (root / "src" / "packages.lock.json").write_bytes(b"{ }\n")
            self.assertNotEqual(chain.outputs_digest(link, facts), first)
            self.assertEqual(chain.manifest_lock_findings(root, manifest),
                             [f"not the committed blob {manifest['files'][0]['blob']}: src/packages.lock.json"])
            self.assertEqual(chain.manifest_lock_findings(root, {"files": []}), ["the manifest lists no lock file"])

    def test_the_record_identifies_the_archive_without_claiming_a_build(self):
        head = "986df3c5db639e38947c6f597be6c0970c4ee2db"
        observations = {"trees": {"nmt": {"head": head, "gitlink": SHARED, "dirty_inputs": ["src/a.cs"] * 136},
                                  "otv": {"head": "e" * 40, "gitlink": SHARED, "dirty_inputs": ["src/b.cs"]}}}
        text = chain.record_markdown(self.links, {}, observations, {**CONTEXT, "run_id": "reh-1", "now": "t"}, "end of chain")
        self.assertIn(f"- nmt Windows source: committed archive at {head} with Shared S's allowlisted paths. "
                      "Extraction destination is C:/dev/Multitool/_rehearsal-sources-20261203/nmt-986df3c5db63. "
                      "The live checkout has 136 uncommitted build inputs outside the archive.", text)
        self.assertIn("| nmt.windows-source | not run |", text)
        self.assertIn("| nmt.build | not run |", text)
        self.assertIn(f"| nmt | {head} | pin S | 136 uncommitted build inputs (recorded; not built) |", text)
        self.assertIn(f"| otv | {'e' * 40} | pin S | 1 uncommitted build inputs |", text)
        self.assertNotIn("- otv:", text)
        document = chain.record_document(self.links, {}, observations, CONTEXT, "end")
        self.assertEqual(document["inputs"]["windows_builds_from_archive"]["nmt"]["root"],
                         "C:/dev/Multitool/_rehearsal-sources-20261203/nmt-986df3c5db63")

    def test_the_table_refuses_an_unknown_windows_source(self):
        broken = json.loads(json.dumps(TABLE))
        broken["apps"][0]["windows_source"] = "worktree"
        with self.assertRaises(ValueError):
            chain.validate_table(broken)

    def test_the_linux_archive_takes_the_same_allowlisted_paths(self):
        app = next(row for row in TABLE["apps"] if row["key"] == "nmt")
        prepare, check = (command["argv"] for command in self.index["nmt.linux-archive"]["commands"])
        excluded = [prepare[index + 1] for index, part in enumerate(prepare) if part == "--app-exclude"]
        included = [prepare[index + 1] for index, part in enumerate(prepare) if part == "--shared-include"]
        self.assertEqual(excluded, [f"nmt={path}" for path in app["source_exclude"]])
        self.assertEqual(included, [f"nmt={path}" for path in app["shared_include"]])
        self.assertNotIn("--commit", prepare)
        self.assertEqual(check[-4:], ["--table", "C:/dev/Multitool/Multitool.Shared/tools/validation/rehearsal-links.json",
                                      "--app", "nmt"])
        for key in ("awe", "otv", "bmt"):
            prepare, check = (command["argv"] for command in self.index[f"{key}.linux-archive"]["commands"])
            self.assertFalse({"--app-exclude", "--shared-include", "--commit", "--table"} & set(prepare + check), key)

    def test_shader_inputs_follow_the_pinned_shared_target_through_archive_links(self):
        app = next(row for row in TABLE["apps"] if row["key"] == "nmt")
        conditional = app["shared_include_if_present"]
        with patch.object(chain, "git", return_value=b"") as tree:
            historical = chain.select_shared_archive_inputs(TABLE, CONTEXT)
        self.assertEqual(TABLE, historical)
        tree.assert_called_once_with(Path(CONTEXT["workspace"]) / TABLE["shared"]["folder"],
                                    "ls-tree", "--name-only", SHARED, "--", conditional["target"])

        with patch.object(chain, "git", return_value=conditional["target"].encode()):
            effective = chain.select_shared_archive_inputs(TABLE, CONTEXT)
        self.assertNotIn("active", conditional)
        table_path = f"{CONTEXT['run_root']}/source-table.json"
        links = by_id(chain.compose_links(effective, {**CONTEXT, "effective_table": table_path}))
        prepare = links["nmt.linux-archive"]["commands"][0]["argv"]
        included = [prepare[index + 1] for index, part in enumerate(prepare) if part == "--shared-include"]
        self.assertEqual(included, [f"nmt={path}" for path in app["shared_include"] + conditional["paths"]])
        for key in ("preflight", "nmt.linux-archive", "nmt.windows-source", "nmt.source-archive"):
            for command in links[key]["commands"]:
                if "--table" in command["argv"]:
                    self.assertEqual(command["argv"][command["argv"].index("--table") + 1], table_path)
            self.assertTrue(any("--table" in command["argv"] for command in links[key]["commands"]), key)
        other = links["awe.linux-archive"]["commands"][0]["argv"]
        self.assertNotIn("--shared-include", other)

    def test_a_revision_reaches_the_windows_and_the_linux_archive(self):
        candidate = "72ec6414d7788ea805ad96d9b31f07d6f801e633"
        revised = by_id(compose({**CONTEXT, "revisions": {"nmt": candidate}}))
        self.assertEqual(set(revised), set(self.index))
        for name in ("nmt.windows-source", *self.WINDOWS, "nmt.smoke-cli", "nmt.linux-prepare", "nmt.linux-phase",
                     "nmt.linux-export", "otv.linux-archive"):
            self.assertEqual(json.dumps(revised[name]), json.dumps(self.index[name]), name)
        prepare = revised["nmt.linux-archive"]["commands"][0]["argv"]
        self.assertEqual(prepare[prepare.index("--commit") + 1], f"nmt={candidate}")
        self.assertIsNone(revised["nmt.linux-archive"]["unavailable"])

    def test_the_archive_check_holds_the_manifest_to_the_tables_allowlist(self):
        app = next(row for row in TABLE["apps"] if row["key"] == "nmt")
        source = {"baseCommit": "c" * 40, "submodules": [{"path": "shared/Multitool.Shared", "commit": SHARED}],
                  "releaseAllowlist": {"applicationExcluded": list(app["source_exclude"]),
                                       "sharedIncluded": list(app["shared_include"])}}
        manifest = {"sources": {"nmt": source}, "archiveSha256": "d" * 64}
        self.assertEqual(chain.linux_archive_findings(manifest, "nmt", "c" * 40, SHARED, app),
                         ["the archive omits the original Neversoft Records check"])
        manifest["nmtRecords"] = True
        self.assertEqual(chain.linux_archive_findings(manifest, "nmt", "c" * 40, SHARED, app), [])
        self.assertEqual(chain.linux_archive_findings(manifest, "nmt", "c" * 40, SHARED), [])
        source["releaseAllowlist"]["sharedIncluded"] = source["releaseAllowlist"]["sharedIncluded"][1:]
        self.assertEqual(chain.linux_archive_findings(manifest, "nmt", "c" * 40, SHARED, app),
                         ["the archive does not name the table's release allowlist of nmt"])
        del source["releaseAllowlist"]
        self.assertEqual(chain.linux_archive_findings(manifest, "nmt", "c" * 40, SHARED, app),
                         ["the archive does not name the table's release allowlist of nmt"])

    def test_the_record_names_a_revision(self):
        head = "72ec6414d7788ea805ad96d9b31f07d6f801e633"
        observations = {"trees": {"nmt": {"head": head, "revision": head, "gitlink": SHARED, "dirty_inputs": []}}}
        text = chain.record_markdown(self.links, {}, observations, {**CONTEXT, "run_id": "reh-1", "now": "t"}, "end of chain")
        self.assertIn(f"- nmt Windows source: committed archive at {head} (selected by --revision) "
                      "with Shared S's allowlisted paths. Extraction destination is "
                      "C:/dev/Multitool/_rehearsal-sources-20261203/nmt-72ec6414d778.", text)


# ------------------------------------------------------------------------------------------- the driver

class FakeLauncher:
    """Stands in for Invoke-RehearsalLink.ps1: writes the console lines the gate and the runner would write."""

    def __init__(self, outcomes=None):
        self.outcomes, self.ran = dict(outcomes or {}), []

    def __call__(self, link, spec, spec_path, attempt_dir, context):
        self.ran.append(link["id"])
        outcome = self.outcomes.get(link["id"], "pass")
        if isinstance(outcome, list):
            outcome = outcome.pop(0) if len(outcome) > 1 else outcome[0]
        lines = []
        if outcome == "held":
            lines.append("REHEARSAL-GATE: HELD: an SDK, test or application process runs: dotnet. Nothing was started.")
            code = 3
        elif outcome == "not admitted":
            lines.append("REHEARSAL-GATE: NOT ADMITTED: Timed out waiting for build admission.")
            code = 4
        else:
            if link["gate"]:
                lines += ["REHEARSAL-GATE: admitted, chain slot 1/3", f"REHEARSAL-GATE: started the link {link['id']}"]
            if link["runner"]:
                lines.append("Build slot 3/3; session x; physical available 9 GiB (minimum 4 GiB).")
                lines.append("dotnet " + " ".join(link["runner"]["dotnet"][:2]))
            if link["hold_slot"]:
                lines.append("REHEARSAL-LINK: admitted, slot 3/3")
            code = 1 if outcome == "fail" else 0
        (attempt_dir / "console.log").write_text("\r\n".join(lines) + "\r\n", encoding="utf-8")
        if outcome == "timeout":
            return {"exit_code": None, "timed_out": True, "pid": 4242}
        return {"exit_code": code, "timed_out": False, "min_free_gb": 9.5}


class FakeClock:
    def __init__(self):
        self.now = 0.0

    def __call__(self):
        return self.now

    def sleep(self, seconds):
        self.now += seconds


class DriverTests(unittest.TestCase):
    def test_linux_export_retry_preserves_partial_output_and_both_unfinished_lists(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            output = root / "BethesdaMultitool" / "linux-x64"
            output.mkdir(parents=True)
            (output / "BethesdaMultitool").write_bytes(b"partial publish")
            for suffix in (".executables.txt.part", ".sha256.txt.part"):
                output.with_name(output.name + suffix).write_text(suffix, encoding="utf-8")
            moved = chain.prepare_outputs({"kind": "linux-export", "output": str(output)}, 2,
                                          {"delivery_root": str(root)})
            self.assertFalse(output.exists())
            backup = root / ".superseded" / "BethesdaMultitool"
            self.assertEqual(set(moved), {str(path) for path in backup.iterdir()})
            self.assertEqual(len(moved), 3)
            self.assertEqual((backup / "linux-x64-before-a2" / "BethesdaMultitool").read_bytes(), b"partial publish")
            for suffix in (".executables.txt.part", ".sha256.txt.part"):
                self.assertFalse(output.with_name(output.name + suffix).exists())
                self.assertEqual((backup / (output.name + suffix + "-before-a2")).read_text(encoding="utf-8"), suffix)

    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        base = Path(self.folder.name)
        self.run_root, self.delivery = (base / "run-01").as_posix(), (base / "delivery").as_posix()
        self.workspace = (base / "workspace").as_posix()
        self.sources = (base / "sources").as_posix()
        self.output = io.StringIO()

    def tearDown(self):
        self.folder.cleanup()

    def arguments(self, **changes):
        values = {"run_root": self.run_root, "delivery_root": self.delivery, "build_sources_root": self.sources,
                  "shared_commit": SHARED, "sdk_version": "10.0.401",
                  "dotnet_root": "C:/dev/tools/dotnet10.0.401", "workspace": self.workspace, "distribution": "Ubuntu-Local",
                  "user": "slfx77", "session_id": "", "relink_materials": "C:/materials", "inventory_sha256": "b" * 64,
                  "only": "", "start": "", "through": "", "wait_minutes": 0, "date": "20261201", "plan": False}
        values.update(changes)
        return types.SimpleNamespace(**values)

    @staticmethod
    def observe(table, context, previous):
        tree = lambda head, link: {"root": "x", "head": head, "gitlink": link, "submodule_head": link, "submodule_clean": True,
                                   "dirty_inputs": [], "dirty_entries": [], "locks": {}, "legacy": []}
        return {"trees": {"shared": tree(SHARED, None), **{app["key"]: tree(app["key"] * 13 + "0", SHARED) for app in table["apps"]}},
                "sdk": {"shared": "10.0.401"}, "sdk_root": {}, "tooling": {}, "tools": {}, "delivery_findings": [],
                "guest": {"sdk": {app["key"]: "not prepared" for app in table["apps"]}, "memory": "8GB"},
                "materials": "m", "bindings": {app["key"]: "absent" for app in table["apps"]}}

    def drive(self, launcher, refresh=None, clock=None, **changes):
        """One driver run; `refresh` stands in for observe_files, which the real observe also applies at the start."""
        clock = clock or FakeClock()
        refresh = refresh or (lambda table, context, observations: observations)
        original = chain.observe_files
        chain.observe_files = refresh
        try:
            return chain.run_chain(self.arguments(**changes), table=TABLE,
                                   observe_fn=lambda table, context, previous: refresh(table, context, self.observe(table, context, previous)),
                                   launch_fn=launcher, sleep=clock.sleep, clock=clock,
                                   out=lambda *parts, **_: print(*parts, file=self.output))
        finally:
            chain.observe_files = original

    def state(self):
        return json.loads((Path(self.run_root) / "state.json").read_text(encoding="utf-8"))

    def test_a_clean_run_then_a_second_run_that_skips_everything(self):
        launcher = FakeLauncher()
        self.assertEqual(self.drive(launcher), 0)
        self.assertEqual(len(launcher.ran), 58)
        records = self.state()["records"]
        self.assertTrue(all(records[link]["status"] == "pass" for link in launcher.ran))
        self.assertTrue((Path(self.run_root) / "rehearsal-result.md").is_file())
        record = (Path(self.delivery) / "REHEARSAL-RESULT.md").read_text(encoding="utf-8")
        self.assertIn("The Windows SDK configured for this rehearsal is 10.0.401 at C:/dev/tools/dotnet10.0.401", record)
        self.assertIn("Links: 58 pass, 0 fail, 0 not run.", record)
        self.assertTrue((Path(self.delivery) / "README.md").is_file())
        self.assertEqual(records["otv.restore"]["dotnet"], [r"dotnet restore C:\x\OTWINRe\OregonTrailViewer.slnx".replace(
            r"C:\x", self.workspace.replace("/", "\\"))])
        self.assertIn("- nmt Windows source: committed archive at " + "nmt" * 13 + "0", record)
        self.assertIn("| nmt.windows-source | pass |", record)
        self.assertIn("| nmt.build | pass |", record)
        second = FakeLauncher()
        self.assertEqual(self.drive(second), 0)
        self.assertEqual(second.ran, [])

    def test_bad_build_identity_stops_before_observation_or_queueing(self):
        for invalid in ("foundation-codex", "00000000-0000-0000-0000-000000000000", "1-2-3"):
            with self.subTest(invalid=invalid), self.assertRaisesRegex(SystemExit, "--session-id.*root-thread GUID"):
                chain.run_chain(self.arguments(session_id=invalid), table=TABLE,
                                observe_fn=lambda *_: self.fail("unexpected observation"),
                                launch_fn=lambda *_: self.fail("unexpected launch"))

    def test_explicit_build_identity_takes_priority_over_environment(self):
        guid = CONTEXT["session_id"]
        with patch.object(chain.os, "environ", {**chain.os.environ, "MULTITOOL_BUILD_SESSION_ID": "bad"}):
            with self.assertRaisesRegex(SystemExit, "MULTITOOL_BUILD_SESSION_ID.*root-thread GUID"):
                chain.make_context(self.arguments(), TABLE, None)
            actual = chain.make_context(self.arguments(session_id="{" + guid.upper() + "}"), TABLE, None)
            self.assertEqual(actual["session_id"], guid)
        with patch.object(chain.os, "environ", {**chain.os.environ, "MULTITOOL_BUILD_SESSION_ID": guid}):
            self.assertEqual(chain.build_session_id(""), guid)
        with patch.object(chain.os, "environ", {**chain.os.environ, "MULTITOOL_BUILD_SESSION_ID": ""}):
            self.assertEqual(chain.build_session_id(None), "")

    def test_a_revision_is_only_for_an_archive_build_with_a_full_commit_and_stays_with_its_run_folder(self):
        candidate = "72ec6414d7788ea805ad96d9b31f07d6f801e633"
        context = chain.make_context(self.arguments(revision=[f"nmt={candidate}"]), TABLE, None)
        self.assertEqual(context["revisions"], {"nmt": candidate})
        self.assertEqual(chain.make_context(self.arguments(), TABLE, None)["revisions"], {})
        refused = {f"otv={candidate}": "only an application marked windows_source builds a revision (nmt)",
                   "nmt=72ec6414": "the commit must be a full 40-character commit id",
                   f"zzz={candidate}": "only an application marked windows_source"}
        for item, message in refused.items():
            with self.assertRaises(SystemExit) as raised:
                chain.make_context(self.arguments(revision=[item]), TABLE, None)
            self.assertIn(message, str(raised.exception), item)
        with self.assertRaises(SystemExit) as raised:
            chain.make_context(self.arguments(revision=[f"nmt={candidate}", f"nmt={candidate}"]), TABLE, None)
        self.assertIn("--revision nmt was given twice", str(raised.exception))
        with self.assertRaises(SystemExit) as raised:
            chain.make_context(self.arguments(), TABLE, context)
        self.assertIn("This run folder belongs to the revisions {'nmt': '" + candidate + "'}", str(raised.exception))
        self.assertEqual(chain.make_context(self.arguments(revision=[f"nmt={candidate}"]), TABLE, context)["revisions"],
                         {"nmt": candidate})

    def test_the_plan_names_a_revision(self):
        candidate = "72ec6414d7788ea805ad96d9b31f07d6f801e633"
        self.assertEqual(self.drive(FakeLauncher(), plan=True, revision=[f"nmt={candidate}"]), 0)
        self.assertIn(f"Revisions           nmt builds {candidate}, not HEAD, on Windows and Linux",
                      self.output.getvalue())

    def test_same_day_run_folders_use_distinct_linux_labels(self):
        arguments = self.arguments()
        context = chain.make_context(arguments, TABLE, None)
        other_root = Path(arguments.run_root).parent / "other" / Path(arguments.run_root).name
        other = chain.make_context(self.arguments(run_root=str(other_root)), TABLE, None)
        app = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        label = chain.linux_label(context, app, 1)
        self.assertNotEqual(label, chain.linux_label(other, app, 1))
        self.assertEqual(label, chain.linux_label(chain.make_context(arguments, TABLE, context), app, 1))

        links = by_id(compose(context))
        for name in ("linux-archive", "linux-prepare", "linux-phase", "linux-export"):
            self.assertEqual(links[f"nmt.{name}"]["label"], label)

    def test_resumed_legacy_run_keeps_its_linux_label(self):
        arguments = self.arguments()
        legacy = chain.make_context(arguments, TABLE, None)
        del legacy["linux_namespace"]
        resumed = chain.make_context(arguments, TABLE, legacy)
        app = next(app for app in TABLE["apps"] if app["key"] == "nmt")
        self.assertEqual(chain.linux_label(resumed, app, 2), "reh20261201-nmt-a2")

    def test_a_held_gate_stops_the_chain_and_a_resume_continues_there(self):
        self.assertEqual(self.drive(FakeLauncher({"awe.build": "held"})), 3)
        records = self.state()["records"]
        self.assertEqual(records["awe.build"]["status"], "not run")
        self.assertTrue(records["awe.build"]["reason"].startswith("refused: held"))
        self.assertNotIn("awe.publish-gui", records)
        resumed = FakeLauncher()
        self.assertEqual(self.drive(resumed), 0)
        self.assertEqual(resumed.ran[0], "awe.build")
        self.assertNotIn("awe.restore", resumed.ran)
        self.assertNotIn("preflight", resumed.ran)

    def test_not_admitted_is_exit_four(self):
        self.assertEqual(self.drive(FakeLauncher({"preflight": "not admitted"})), 4)
        self.assertEqual(self.state()["records"]["preflight"]["status"], "not run")
        record = (Path(self.run_root) / "rehearsal-result.md").read_text(encoding="utf-8")
        self.assertIn("The Windows SDK configured for this rehearsal is 10.0.401", record)
        self.assertIn("- nmt Windows source: committed archive at ", record)
        self.assertIn("| nmt.windows-source | not run |", record)
        self.assertIn("| nmt.build | not run |", record)
        self.assertNotIn("Windows links built", record)

    def test_resume_after_a_failed_link_reruns_only_that_link(self):
        first = FakeLauncher({"nmt.build": "fail"})
        self.assertEqual(self.drive(first), 1)
        records = self.state()["records"]
        self.assertEqual((records["nmt.build"]["status"], records["nmt.publish-gui"]["status"]), ("fail", "pass"))
        self.assertEqual(len(first.ran), 58)
        second = FakeLauncher()
        self.assertEqual(self.drive(second), 0)
        self.assertEqual(second.ran, ["nmt.build"])
        self.assertEqual(self.state()["records"]["nmt.build"]["attempt"], 2)
        self.assertTrue((Path(self.run_root) / "links" / "nmt.build" / "a2" / "console.log").is_file())

    def test_a_failed_publish_blocks_what_needs_it_and_a_resume_runs_them(self):
        self.assertEqual(self.drive(FakeLauncher({"otv.publish-cli": "fail"})), 1)
        records = self.state()["records"]
        self.assertEqual(records["otv.smoke-cli"], {"status": "not run", "reason": "otv.publish-cli has not passed", "attempt": 0})
        self.assertEqual(records["otv.relink"]["status"], "not run")
        resumed = FakeLauncher()
        self.assertEqual(self.drive(resumed), 0)
        self.assertEqual(resumed.ran, ["otv.publish-cli", "otv.smoke-cli", "otv.relink", "otv.assemble", "otv.check", "delivery.check"])

    def test_a_failed_preflight_stops_with_exit_two(self):
        launcher = FakeLauncher({"preflight": "fail"})
        self.assertEqual(self.drive(launcher), 2)
        self.assertEqual(launcher.ran, ["preflight"])

    def test_a_link_over_its_limit_stops_with_exit_five_and_is_left_running(self):
        self.assertEqual(self.drive(FakeLauncher({"bmt.build": "timeout"})), 5)
        record = json.loads((Path(self.run_root) / "rehearsal-result.json").read_text(encoding="utf-8"))
        self.assertEqual(record["left_running"][0].split(":")[0], "bmt.build")
        self.assertIn("process 4242", record["left_running"][0])
        self.assertEqual(self.state()["records"]["bmt.build"]["status"], "fail")

    def test_a_failed_linux_archive_takes_a_new_label_next_time(self):
        self.assertEqual(self.drive(FakeLauncher({"awe.linux-archive": "fail"})), 1)
        self.assertEqual(self.state()["attempts"], {"awe": 2})
        resumed = FakeLauncher()
        self.assertEqual(self.drive(resumed), 0)
        self.assertEqual(resumed.ran[:3], ["awe.linux-archive", "awe.linux-prepare", "awe.linux-phase"])
        context = json.loads((Path(self.run_root) / "context.json").read_text(encoding="utf-8"))
        app = next(app for app in TABLE["apps"] if app["key"] == "awe")
        self.assertEqual(self.state()["records"]["awe.linux-phase"]["label"], chain.linux_label(context, app, 2))
        record = (Path(self.run_root) / "rehearsal-result.md").read_text(encoding="utf-8")
        self.assertIn(f"Linux label {chain.linux_label(context, app, 1)}", record)

    def test_waiting_tries_the_gate_again(self):
        clock = FakeClock()
        launcher = FakeLauncher({"preflight": ["held", "held", "pass"]})
        self.assertEqual(self.drive(launcher, clock=clock, wait_minutes=5), 0)
        self.assertEqual(launcher.ran[:3], ["preflight", "preflight", "preflight"])
        self.assertEqual(clock.now, 60.0)
        attempt = Path(self.run_root) / "links" / "preflight" / "a1"
        self.assertTrue((attempt / "console.refused-1.log").is_file() and (attempt / "console.refused-2.log").is_file())

    def test_facts_a_link_changes_are_read_again(self):
        def refresh(table, context, observations):
            observations = dict(observations)
            prepared = (Path(self.run_root) / "links" / "awe.linux-prepare").is_dir()
            observations["guest"] = {"sdk": {**observations["guest"]["sdk"], **({"awe": "10.0.401"} if prepared else {})},
                                     "memory": "8GB"}
            return observations
        self.assertEqual(self.drive(FakeLauncher(), refresh=refresh), 0)
        self.assertEqual(self.state()["records"]["awe.linux-phase"]["facts"]["guest_sdk:awe"], "10.0.401")
        again = FakeLauncher()
        self.assertEqual(self.drive(again, refresh=refresh), 0)
        self.assertEqual(again.ran, [])

    def test_one_link_needs_the_preflight(self):
        launcher = FakeLauncher()
        self.assertEqual(self.drive(launcher, only="awe.restore"), 0)
        self.assertEqual(launcher.ran, [])
        self.assertIn("awe.restore: not run (preflight has not passed)", self.output.getvalue())
        self.assertEqual(self.drive(launcher, only="preflight,awe.restore"), 0)
        self.assertEqual(launcher.ran, ["preflight", "awe.restore"])

    def test_the_plan_starts_nothing_and_writes_nothing(self):
        launcher = FakeLauncher()
        self.assertEqual(self.drive(launcher, plan=True), 0)
        self.assertEqual(launcher.ran, [])
        self.assertFalse(Path(self.run_root).exists() or Path(self.delivery).exists())
        text = self.output.getvalue()
        self.assertIn("58 links. Estimates: 198 to 407 minutes", text)
        self.assertIn("58. delivery.check", text)
        self.assertIn(f"Build sources       {self.sources} (nmt: the Windows links build the committed archive", text)
        self.assertIn(f"folder   {self.sources}/nmt-<head12:nmt as read when the run starts>", text)
        self.assertIn(" 8. awe.restore   [decides row 2]", text)
        self.assertIn("dotnet restore", text)
        self.assertIn("DOTNET_MULTILEVEL_LOOKUP=0", text)
        self.assertIn("<head:awe as read when the run starts>", text)

    def test_a_build_sources_root_in_a_repository_is_refused_before_anything_starts(self):
        checkout = Path(self.folder.name) / "checkout"
        (checkout / ".git").mkdir(parents=True)
        original = chain.delivery_findings
        chain.delivery_findings = lambda context, table: []
        try:
            code = chain.run_chain(self.arguments(build_sources_root=(checkout / "sources").as_posix()), table=TABLE,
                                   out=lambda *parts, **_: print(*parts, file=self.output))
        finally:
            chain.delivery_findings = original
        self.assertEqual(code, 2)
        self.assertIn(f"BUILD SOURCES ROOT REFUSED: under a folder with a .git: {checkout}", self.output.getvalue())
        self.assertFalse(Path(self.run_root).exists() or Path(self.delivery).exists())
        with self.assertRaises(SystemExit):
            self.drive(FakeLauncher(), build_sources_root="relative/sources")

    def test_a_run_folder_keeps_its_shared_commit(self):
        self.assertEqual(self.drive(FakeLauncher({"preflight": "fail"})), 2)
        with self.assertRaises(SystemExit) as raised:
            self.drive(FakeLauncher(), shared_commit="1" * 40)
        self.assertIn("This run folder belongs to shared_commit", str(raised.exception.code))

    def test_parameters_are_checked_before_anything_starts(self):
        for changes in ({"shared_commit": "13a8342c"}, {"sdk_version": "latest"}, {"run_root": "relative/run"},
                        {"relink_materials": "", "inventory_sha256": "b" * 64}):
            with self.assertRaises(SystemExit):
                self.drive(FakeLauncher(), **changes)
        with self.assertRaises(ValueError):
            self.drive(FakeLauncher(), run_root=self.run_root.replace("run-01", "run 01"))


if __name__ == "__main__":
    unittest.main()
