"""Chain rehearsal driver: compose the 58 links from rehearsal-links.json, run them through the gate, keep the record.

Design: docs/chain-rehearsal.md (written as TestOutput/rehearsal-20261123/rehearsal-design.md), Parts 1 and 4.

  python -I -B tools/validation/rehearsal_chain.py --run-root R --delivery-root D --shared-commit S
      --sdk-version 10.0.401 --dotnet-root C:/dev/tools/dotnet10.0.401 [--distribution X --user Y]
      [--session-id GUID] [--relink-materials M --inventory-sha256 H] [--build-sources-root B]
      [--revision KEY=COMMIT] [--only a,b. | --from x --through y] [--wait-minutes N] [--plan]

An application whose table row says "windows_source": "archive" (NMT) does not build its live checkout on Windows:
its <key>.windows-source link extracts the committed, allowlisted archives of its HEAD and of Shared S (the ones
<key>.source-archive delivers) into B/<key>-<first 12 digits of HEAD>, outside every repository, checks every file
against its git blob, and its Windows links build that folder. The pin identity is still checked on the producing
repository; the uncommitted build inputs of the live checkout are recorded and do not enter the build. With
--revision KEY=COMMIT such an application builds that commit of its repository instead of HEAD (a candidate on a
ref, with nothing checked out and no clone): the head, the committed lock files and the gitlinks are that commit's,
and its <key>.linux-archive takes the same commit. That link archives the same allowlisted paths as windows-source and
source-archive (the table's source_exclude and shared_include, through prepare-linux-acceptance.py's --app-exclude
and --shared-include), and check-archive confirms the manifest names them. A run folder keeps its revisions.

--plan starts nothing and writes nothing: it prints every link in order with its command lines, working folder,
gate, limit and expected outputs. Without --plan the driver reads the input facts (read-only git, file hashes,
`dotnet --version` in each tree with the exact SDK), then walks the links once, in order: a link that passed on the
same facts with its outputs in place is skipped, one whose dependency has not passed is "not run", every other one
runs. A link that builds, runs a program or starts WSL runs through Invoke-RehearsalLink.ps1, which holds one build
slot of Multitool.Build.psm1 for the chain, checks memory, the other slot and the running processes, and starts the
link's own command in a child process. Every dotnet command runs with the exact SDK of --dotnet-root
(DOTNET_ROOT, DOTNET_MULTILEVEL_LOOKUP=0, that folder first on PATH), set in the rehearsal's child processes only.

Exit codes: 0 every link that ran passed; 1 a link failed; 2 the preflight failed or a parameter was refused;
3 the gate was held (an SDK, test or application process runs); 4 not admitted (memory or a build slot);
5 a link passed its time limit (left running for a person to look at).

Internal subcommands, run by the links: preflight, check-locks, check-archive, check-guest, check-phase, check-json,
check-dry-runs.
Nothing here builds, restores, publishes, clones, fetches, pushes, deletes, ends a process or changes a setting.
"""
from __future__ import annotations

import argparse
import copy
import fnmatch
import hashlib
import importlib.util
import json
import os
import platform
import re
import shutil
import subprocess
import sys
import tempfile
import time
from datetime import datetime, timezone
from pathlib import Path, PureWindowsPath
from uuid import UUID

HERE = Path(__file__).resolve().parent
TABLE_PATH = HERE / "rehearsal-links.json"
LINK_SCRIPT = "Invoke-RehearsalLink.ps1"
SHARED = "shared/Multitool.Shared"
OUTCOMES = ("pass", "fail", "refused", "timeout")
WORDS = ("pass", "fail", "not run")
PLACEHOLDER = re.compile(r"\{(attempt|attempt_n|python|pwsh|wsl|fact:[A-Za-z0-9:._-]+)\}")
RUNNER_ADMITTED = re.compile(r"^Build slot [1-9]\d*/[1-9]\d*;", re.MULTILINE)
HOLD_ADMITTED = re.compile(r"^REHEARSAL-LINK: admitted, slot [1-9]\d*/[1-9]\d*[ \t\r]*$", re.MULTILINE)
GATE_LINE = re.compile(r"^REHEARSAL-GATE: (HELD|NOT ADMITTED|admitted|started)\b(.*)$", re.MULTILINE)
DOTNET_LINE = re.compile(r"^dotnet (?:restore|build|publish|test|pack) .*$", re.MULTILINE)
COMMIT = re.compile(r"^[0-9a-f]{40}$")
SDK_VERSION = re.compile(r"^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.-]+)?$")
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
EXIT = {"pass": 0, "fail": 1, "preflight": 2, "held": 3, "not admitted": 4, "timeout": 5}
BUILD_SOURCES_ROOT = "C:/dev/Multitool/_rehearsal-sources-20261203"
LOCK_FILES = "*packages*.lock.json"


def load_sibling(name: str):
    """Import a module beside this file; `python -I` does not put the script folder on sys.path."""
    if name in sys.modules:
        return sys.modules[name]
    spec = importlib.util.spec_from_file_location(name, HERE / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


# ----------------------------------------------------------------------------------------------- table

def load_table(path: Path = TABLE_PATH) -> dict:
    table = json.loads(Path(path).read_text(encoding="utf-8"))
    validate_table(table)
    return table


def validate_table(table: dict) -> None:
    """Refuse a table the composer cannot use: unknown schema, duplicate keys or labels, missing fields, bad kinds."""
    if table.get("schema") != 2:
        raise ValueError("Unknown rehearsal table schema (2 expected).")
    for kind, settings in table["kinds"].items():
        for field in ("gate", "hold", "floor", "limit", "row2"):
            if field not in settings:
                raise ValueError(f"kind {kind}: the table lacks {field}")
        if settings["floor"] is not None and settings["floor"] not in table["floors"]:
            raise ValueError(f"kind {kind}: unknown floor {settings['floor']}")
        if settings["gate"] and settings["floor"] is None:
            raise ValueError(f"kind {kind}: a gated kind needs a memory floor")
    keys, labels, names = set(), set(), set()
    for app in table["apps"]:
        for field in ("key", "label", "name", "folder", "profile", "solution", "project", "exe", "gui_framework",
                      "phase", "summary", "smoke", "texts", "notices", "input_roots", "minutes"):
            if field not in app:
                raise ValueError(f"{app.get('key', '?')}: the table lacks {field}")
        if not re.fullmatch(r"[a-z]{3}", app["key"]) or not re.fullmatch(r"[a-z]{3}", app["label"]):
            raise ValueError(f"Not a short portable key or label: {app['key']} {app['label']}")
        if not re.fullmatch(r"[A-Za-z][A-Za-z0-9]{1,63}", app["name"]):
            raise ValueError(f"Not a portable delivered name: {app['name']}")
        if app["profile"] not in ("Application", "Bethesda"):
            raise ValueError(f"{app['key']}: unknown runner profile {app['profile']}")
        if app.get("windows_source", "checkout") not in ("checkout", "archive"):
            raise ValueError(f"{app['key']}: windows_source is 'archive' or absent, not {app['windows_source']!r}")
        for seen, value in ((keys, app["key"]), (labels, app["label"]), (names, app["name"].casefold())):
            if value in seen:
                raise ValueError(f"Duplicate table entry: {value}")
            seen.add(value)
    if "shared" in keys:
        raise ValueError("The key 'shared' is reserved for Shared's own solution.")


def kind_settings(table: dict, entry: dict, kind: str, minutes=None) -> dict:
    """Gate, floor, limit, estimate and row 2 role of one link kind for one table entry (an extra publish has its own estimate)."""
    base = "publish" if kind.startswith("publish-") else kind
    settings = table["kinds"][base]
    minutes = minutes or entry.get("minutes", {}).get(kind) or settings.get("minutes")
    if minutes is None:
        raise ValueError(f"No estimate for {entry.get('key', '?')} {kind}")
    floor = table["floors"][settings["floor"]] if settings["floor"] else {"free_gb": 0, "commit_gb": 0}
    return {"gate": bool(settings["gate"]), "hold": bool(settings["hold"]), "row2": bool(settings["row2"]),
            "limit": int(entry.get("limits", {}).get(base, settings["limit"])), "minutes": [int(minutes[0]), int(minutes[1])],
            "floor": settings["floor"], "min_free_gb": floor["free_gb"], "min_commit_gb": floor["commit_gb"]}


# --------------------------------------------------------------------------------------- runner mirror

def runner_dotnet_arguments(*, profile: str, action: str, target: str, max_nodes: int, analyzer_profile: str = "Full",
                            configuration: str = "Release", framework: str | None = None, properties=(), build_args=(),
                            full: bool = False, isolated: bool = True, key: str = "") -> list[str]:
    """Mirror Get-MultitoolBuildPlan and Get-MultitoolBuildPolicy (Multitool.Build.psm1, non-test actions).

    The preflight compares this list with the runner's own -DryRun output, so a drift in either is found
    before anything is built.
    """
    arguments = [action, target, f"-m:{max_nodes}", "-nodeReuse:false"]
    if action != "restore":
        arguments += ["-c", configuration]
    if profile == "Bethesda" and not full:
        arguments.append("-p:BuildTestsOnly=true")
    if framework:
        if action == "restore":
            raise ValueError("-Framework cannot be combined with -Action restore.")
        arguments.append(f"-p:TargetFramework={framework}")
    arguments += [f"-p:{item}" for item in properties]
    arguments += [item for item in build_args if item != "--"]
    if action in ("publish", "pack") and analyzer_profile != "Full":
        raise ValueError("Pack, publish and CI quality gates require AnalyzerProfile=Full.")
    arguments += [f"-p:AnalyzerProfile={analyzer_profile}", f"-p:SkipAnalyzers={'true' if analyzer_profile == 'Fast' else 'false'}"]
    isolated_compiler = isolated or profile in ("Bethesda", "Corpus")
    arguments.append(f"-p:UseSharedCompilation={'false' if isolated_compiler else 'true'}")
    if not isolated_compiler:
        arguments.append(f"-p:SharedCompilationId=multitool-v1-{key}")
    return arguments


def logger_arguments(log_dir: str = "{attempt}") -> list[str]:
    """One full text log and one warnings-only log per dotnet command; the folder must not need quoting."""
    check_log_folder(log_dir)
    return [f"-flp:LogFile={log_dir}/msbuild.log;Verbosity=normal;Encoding=UTF-8",
            f"-flp1:LogFile={log_dir}/warnings.log;WarningsOnly;Encoding=UTF-8"]


def check_log_folder(path: str) -> str:
    if any(character in path for character in ' ;"\''):
        raise ValueError(f"The run folder must not contain a space, semicolon or quote: {path}")
    return path


def pwsh_literal(value) -> str:
    """Render one PowerShell argument: numbers, quoted strings and @() arrays."""
    if isinstance(value, bool):
        return "$true" if value else "$false"
    if isinstance(value, (int, float)):
        return str(value)
    if isinstance(value, (list, tuple)):
        return "@(" + ",".join(pwsh_literal(item) for item in value) + ")"
    return "'" + str(value).replace("'", "''") + "'"


def pwsh_invocation(wrapper: str, parameters: dict) -> str:
    """The copy-and-paste form of a runner call; the child splats the same table from spec.json."""
    parts = ["&", pwsh_literal(wrapper)]
    for name, value in parameters.items():
        if value is False or value is None:
            continue
        parts.append("-" + name)
        if value is not True:
            parts.append(pwsh_literal(value))
    return " ".join(parts)


def shell_line(argv) -> str:
    """One command line for reading: arguments with a space or quote are double-quoted."""
    return " ".join(f'"{part}"' if (not part or any(c in part for c in ' "\t')) else part for part in map(str, argv))


# ---------------------------------------------------------------------------------------------- compose

def linux_label(context: dict, app: dict, attempt: int) -> str:
    """Give each run, application and attempt its own source archive and guest paths."""
    namespace = context.get("linux_namespace")
    prefix = f"reh{context['date']}-{namespace}" if namespace else f"reh{context['date']}"
    label = f"{prefix}-{app['label']}-a{attempt}"
    if not re.fullmatch(r"[A-Za-z0-9_-]+", label):
        raise ValueError(f"Not a portable validation label: {label}")
    return label


def windows_to_wsl_path(path: str) -> str:
    """The default WSL automount form of a local drive path (C:/x -> /mnt/c/x)."""
    match = re.fullmatch(r"([A-Za-z]):[\\/](.*)", path)
    if not match:
        raise ValueError(f"Not a local drive path: {path}")
    return f"/mnt/{match.group(1).lower()}/" + match.group(2).replace("\\", "/")


def builds_archive(app: dict) -> bool:
    """Whether an application's Windows links build its committed archive instead of its live checkout."""
    return app.get("windows_source") == "archive"


def windows_source_paths(context: dict, app: dict) -> tuple[str, str]:
    """The folder the Windows links of such an application build, and its manifest beside it. The folder is named
    after the first 12 digits of HEAD, which are read when the run starts."""
    folder = f"{context.get('build_sources_root') or BUILD_SOURCES_ROOT}/{app['key']}-{{fact:head12:{app['key']}}}"
    return folder, folder + ".manifest.json"


def _runner(table: dict, context: dict, entry: dict, kind: str, *, project=None, framework=None, properties=(),
            extra_args=(), full=False, root=None) -> dict:
    spec, floor = table["kinds"][kind]["runner"], table["floors"]["build"]
    root = root or f"{context['workspace']}/{entry['folder']}"
    build_args = [*spec["build_args"], *extra_args, *logger_arguments()]
    properties = [*spec["properties"], *properties]
    parameters = {"Action": spec["action"], "AnalyzerProfile": "Full", "Isolated": True, "Full": full,
                  "MaxNodes": spec["max_nodes"], "MinFreeGB": floor["free_gb"], "MinCommitHeadroomGB": floor["commit_gb"],
                  "TimeoutMinutes": table["defaults"]["admission_minutes"],
                  "MultitoolBuildSessionId": context.get("session_id") or None, "Project": project, "Framework": framework,
                  "Property": properties or None, "BuildArgs": build_args}
    target = f"{root}/{project or entry['solution']}".replace("/", "\\")
    dotnet = runner_dotnet_arguments(profile=entry["profile"], action=spec["action"], target=target, framework=framework,
                                     max_nodes=spec["max_nodes"], properties=properties, build_args=build_args, full=full)
    kept = {name: value for name, value in parameters.items() if value is not None and value is not False}
    return {"wrapper": f"{root}/tools/scripts/build.ps1", "parameters": kept, "dotnet": dotnet}


def compose_links(table: dict, context: dict, attempts: dict | None = None) -> list[dict]:
    """Every link of one rehearsal, in running order, with its commands, gate, outputs and input facts."""
    attempts = attempts or {}
    delivery, workspace, run_root = context["delivery_root"], context["workspace"], context["run_root"]
    tools = f"{workspace}/Multitool.Shared/tools/validation"
    effective_table = context.get("effective_table")
    table_path = effective_table or f"{tools}/rehearsal-links.json"
    effective_table_args = ["--table", effective_table] if effective_table else []
    delivery_tools = load_sibling("rehearsal_delivery")
    linux_acceptance = f"{workspace}/Multitool.Shared/TestOutput/linux-acceptance"
    sidecar = table["delivery"]["binding_sidecar"]
    py = ["{python}", "-I", "-B"]
    chain_py = [*py, f"{tools}/rehearsal_chain.py"]
    delivery_py = [*py, f"{tools}/rehearsal_delivery.py"]
    linux_ready = bool(context.get("distribution")) and bool(context.get("user"))
    links: list[dict] = []

    def add(link_id, kind, depends, inputs, *, entry, app=None, commands=(), runner=None, outputs=(), cwd="{attempt}",
            unavailable=None, minutes=None, **extra):
        settings = kind_settings(table, entry, kind, minutes)
        links.append({"id": link_id, "kind": kind, "app": app, "depends": list(depends),
                      "minutes": settings["minutes"], "timeout_minutes": settings["limit"],
                      "inputs": list(inputs), "row2": settings["row2"], "gate": settings["gate"],
                      "hold_slot": settings["hold"], "floor": settings["floor"], "min_free_gb": settings["min_free_gb"],
                      "min_commit_gb": settings["min_commit_gb"], "runner": runner,
                      "commands": [dict(item) for item in commands], "outputs": [dict(item) for item in outputs],
                      "cwd": cwd, "unavailable": unavailable, **extra})

    add("preflight", "preflight", [], ["heads", "pins", "sdk", "tooling", "delivery_root"], entry={},
        commands=[{"argv": [*chain_py, "preflight", "--context", f"{run_root}/context.json", "--attempt", "{attempt}",
                            *effective_table_args]}])

    labels = {app["key"]: linux_label(context, app, int(attempts.get(app["key"], 1))) for app in table["apps"]}
    label_links = lambda key: [f"{key}.linux-archive", f"{key}.linux-prepare", f"{key}.linux-phase"]
    for app in table["apps"]:
        key, label = app["key"], labels[app["key"]]
        evidence = f"{linux_acceptance}/{label}"
        prepare = [*py, f"{tools}/prepare-linux-acceptance.py", "--source-only", "--label", label,
                   "--apps", app["label"], "--committed-app", app["label"],
                   "--repository", f"{app['label']}={workspace}/{app['folder']}"]
        if app.get("corpus"):
            prepare += ["--corpus", f"{app['label']}={workspace}/{app['folder']}/Sample"]
        if app.get("nmt_records"):
            prepare.append("--nmt-records")
        for fixture in app.get("fixtures", []):
            prepare += ["--fixture", fixture]
        check = [*chain_py, "check-archive", "--manifest", f"{evidence}/source-manifest.json", "--label", app["label"],
                 "--head", f"{{fact:head:{key}}}", "--shared", context["shared_commit"]]
        if builds_archive(app):
            # The same committed, allowlisted source as its Windows links and its delivered source archive.
            revision = context.get("revisions", {}).get(key)
            prepare += [*(["--commit", f"{app['label']}={revision}"] if revision else []),
                        *(part for path in app.get("source_exclude", []) for part in ("--app-exclude", f"{app['label']}={path}")),
                        *(part for path in delivery_tools.shared_archive_paths(app)
                          for part in ("--shared-include", f"{app['label']}={path}"))]
            check += ["--table", table_path, "--app", key]
        add(f"{key}.linux-archive", "linux-archive", ["preflight"], [f"head:{key}", f"pin:{key}", "tooling"], entry=app,
            app=key, commands=[{"argv": prepare}, {"argv": check}], label=label, uses_label=True,
            label_links=label_links(key),
            outputs=[{"path": f"{evidence}/source.tar"}, {"path": f"{evidence}/source-manifest.json"}])

    shared = table["shared"]
    shared_root = f"{workspace}/{shared['folder']}"
    locks = lambda key, root: {"argv": [*chain_py, "check-locks", "--root", root, "--expected", f"{{fact:locks:{key}}}"]}
    add("shared.restore", "restore", ["preflight"], ["pin:awe", "dirty:shared", "locks:shared", "sdk", "tooling"], entry=shared,
        app="shared", runner=_runner(table, context, shared, "restore"), commands=[locks("shared", shared_root)],
        cwd=shared_root, scope_root=shared_root, scope_shared=False)
    add("shared.build", "build", ["shared.restore"], ["pin:awe", "dirty:shared", "sdk", "tooling", "result:shared.restore"],
        entry=shared, app="shared", runner=_runner(table, context, shared, "build"), cwd=shared_root,
        scope_root=shared_root, scope_shared=False)

    for app in table["apps"]:
        key, name = app["key"], app["name"]
        checkout = f"{workspace}/{app['folder']}"
        root, first, marks, stamp = checkout, ["preflight"], {}, []
        full = bool(app.get("full"))
        source = [f"head:{key}", f"pin:{key}", f"dirty:{key}", "sdk", "tooling"]
        # The consumer check reads the pin identity of the producing repository, whatever folder the build uses.
        consumer = {"argv": [*py, f"{tools}/check-shared-consumer.py", "--root", checkout,
                             "--expected-commit", context["shared_commit"], "--out", "{attempt}/consumer.json"]}
        lock_check, restore_inputs = (lambda: locks(key, root)), [*source, f"locks:{key}"]
        if builds_archive(app):
            # The committed archive instead of the live checkout: the build folder is extracted outside every repository,
            # the lock files are checked against its manifest, and the commit the SDK would read from .git is given.
            root, manifest = windows_source_paths(context, app)
            add(f"{key}.windows-source", "windows-source", ["preflight"], [f"head:{key}", f"pin:{key}", "tooling"], entry=app,
                app=key, commands=[
                    {"argv": [*delivery_py, "windows-source", "--table", table_path, "--app", key, "--workspace", workspace,
                              "--root", root, "--run-root", run_root, "--manifest", manifest, "--attempt", "{attempt}",
                              "--evidence", "{attempt}/windows-source.json"]},
                    {"argv": [*chain_py, "check-dry-runs", "--context", f"{run_root}/context.json", "--app", key,
                              "--attempt", "{attempt}", *effective_table_args]}],
                outputs=[{"path": manifest}, {"path": root, "listed_in": manifest}], source_root=root, manifest=manifest)
            first, marks = [f"{key}.windows-source"], {"source_link": f"{key}.windows-source"}
            # A global SourceRevisionId also marks each Shared DLL with the app's
            # commit. Apply the two identities locally in each archived project.
            stamp = [f"CustomAfterMicrosoftCommonTargets={tools}/ArchiveRevisions.targets",
                     f"MultitoolArchiveRoot={root}", f"MultitoolAppRevision={{fact:head:{key}}}",
                     f"MultitoolSharedRevision={context['shared_commit']}"]
            source = [f"head:{key}", f"pin:{key}", f"result:{key}.windows-source", "sdk", "tooling"]
            lock_check = lambda: {"argv": [*chain_py, "check-locks", "--root", root, "--manifest", manifest]}
            restore_inputs = source
        consumer["argv"] += ["--require-assets"]
        if root != checkout:
            consumer["argv"] += ["--restore-root", root]
        add(f"{key}.restore", "restore", first, restore_inputs, entry=app, app=key,
            runner=_runner(table, context, app, "restore", full=full, root=root), commands=[lock_check(), consumer],
            cwd=root, scope_root=root, scope_shared=True, **marks)
        add(f"{key}.build", "build", [f"{key}.restore"], [*source, f"result:{key}.restore"], entry=app, app=key,
            runner=_runner(table, context, app, "build", full=full, root=root, properties=stamp), cwd=root, scope_root=root,
            scope_shared=True, **marks)
        gui_properties = [*app.get("properties", []), *delivery_tools.WINUI_PROPERTIES]
        publishes = [("gui", f"{name}-GUI", app["gui_framework"], gui_properties, full, app["project"], [], None),
                     ("cli", f"{name}-CLI", "net10.0", [*app.get("properties", []), *app.get("cli_properties", [])], False,
                      app["project"], [], None)]
        publishes += [(extra["id"], extra["name"], None, gui_properties, full, extra["project"],
                       list(extra.get("texts", [])), extra.get("minutes")) for extra in app.get("extra", [])]
        for publish_id, folder, framework, properties, publish_full, project, added_texts, estimate in publishes:
            output = f"{delivery}/{name}/{folder}/win-x64"
            verify = {"argv": [*delivery_py, "check-publish", "--table", table_path, "--app", key, "--program", publish_id,
                               "--folder", output, "--log", "{attempt}/msbuild.log", "--source-root", root,
                               "--commit", f"{{fact:head:{key}}}", "--shared-commit", context["shared_commit"],
                               "--pwsh", "{pwsh}", "--tools", tools,
                               "--evidence", "{attempt}/publish-check.json"]}
            add(f"{key}.publish-{publish_id}", f"publish-{publish_id}", [f"{key}.restore"], [*source, f"result:{key}.restore"],
                entry=app, app=key, minutes=estimate, output=output, cwd=root, scope_root=root, scope_shared=True,
                runner=_runner(table, context, app, "publish", project=project, framework=framework,
                               properties=[*properties, *stamp], full=publish_full, extra_args=["-o", output], root=root),
                commands=[lock_check(), verify],
                outputs=[{"path": output, "exclude": [sidecar, *added_texts]}], **marks)
        exe = f"{delivery}/{name}/{name}-CLI/win-x64/{app['exe']}.exe"
        sample = f"{workspace}/{app['folder']}/Sample"
        place = lambda text: text.replace("{exe}", exe).replace("{tools}", tools).replace("{sample}", sample)
        smoke = [{name_: (place(value) if isinstance(value, str) else [place(part) for part in value]
                          if isinstance(value, list) else value) for name_, value in item.items()} for item in app["smoke"]]
        add(f"{key}.smoke-cli", "smoke-cli", [f"{key}.publish-cli"], [f"result:{key}.publish-cli", "tooling"], entry=app,
            app=key, commands=smoke)

    for app in table["apps"]:
        key, label, name = app["key"], labels[app["key"]], app["name"]
        evidence = f"{linux_acceptance}/{label}"
        launcher = ["{pwsh}", "-NoProfile", "-NonInteractive", "-File", f"{tools}/run-linux-acceptance.ps1", "-Label", label,
                    "-Distribution", context.get("distribution") or "", "-User", context.get("user") or ""]
        missing = None if linux_ready else "--distribution and --user were not given"
        guest = {"argv": [*chain_py, "check-guest", "--environment", f"{evidence}/environment.log",
                          "--expected-sdk", context["sdk_version"]]}
        add(f"{key}.linux-prepare", "linux-prepare", [f"{key}.linux-archive"], [f"result:{key}.linux-archive"], entry=app,
            app=key, commands=[{"argv": [*launcher, "-Phase", "prepare"]}, guest], label=label, unavailable=missing,
            uses_label=True, label_links=label_links(key), outputs=[{"path": f"{evidence}/environment.log"}])
        summary = app["summary"]
        phase_check = {"argv": [*chain_py, "check-phase", "--evidence", evidence, "--phase", app["phase"],
                                "--summary", summary["file"]]}
        if app.get("nmt_records"):
            phase_check["argv"].append("--nmt-records")
        add(f"{key}.linux-phase", "linux-phase", [f"{key}.linux-prepare"],
            [f"result:{key}.linux-prepare", f"guest_sdk:{key}", "guest_memory"], entry=app, app=key,
            commands=[{"argv": [*launcher, "-Phase", app["phase"]]}, phase_check], label=label, unavailable=missing,
            uses_label=True, label_links=label_links(key), evidence=evidence, guest_label=app["label"],
            outputs=[{"path": f"{evidence}/source-only-{app['phase']}-final.json"}, {"path": f"{evidence}/{summary['file']}"}])
        output = f"{delivery}/{name}/{name}-CLI/linux-x64"
        export = ["{wsl}", "-d", context.get("distribution") or "", "-u", context.get("user") or "", "--exec", "bash",
                  windows_to_wsl_path(f"{tools}/export-linux-publish.sh"), label, app["label"], output]
        verify = [*delivery_py, "verify-export", "--folder", output, "--summary", f"{evidence}/{summary['file']}",
                  "--key", summary["key"], "--exe", app["exe"]]
        add(f"{key}.linux-export", "linux-export", [f"{key}.linux-phase"], [f"result:{key}.linux-phase"], entry=app,
            app=key, commands=[{"argv": export}, {"argv": verify}], label=label, unavailable=missing, output=output,
            outputs=[{"path": output, "exclude": [sidecar]}, {"path": output + ".executables.txt"},
                     {"path": output + ".sha256.txt"}])

    common = lambda key, folder: ["--table", table_path, "--app", key, "--workspace", workspace, "--root", folder,
                                  "--run-root", run_root]
    for app in table["apps"]:
        key, name = app["key"], app["name"]
        folder = f"{delivery}/{name}"
        publishes = [f"{key}.publish-gui", f"{key}.publish-cli", *(f"{key}.publish-{extra['id']}" for extra in app.get("extra", []))]
        delivered = [*publishes, f"{key}.linux-export"]
        add(f"{key}.source-archive", "source-archive", ["preflight"], [f"head:{key}", f"pin:{key}"], entry=app, app=key,
            commands=[{"argv": [*delivery_py, "source-archive", *common(key, folder), "--tag", "a{attempt_n}",
                                "--evidence", "{attempt}/source-archive.json"]}],
            outputs=[{"path": f"{folder}/source", "include": "*.tar.gz"}])
        materials = context.get("materials") or ""
        relink = [*delivery_py, "relink", *common(key, folder), "--materials", materials,
                  "--inventory-sha256", context.get("inventory_sha256") or "", "--tag", "a{attempt_n}",
                  "--evidence", "{attempt}/relink.json"]
        add(f"{key}.relink", "relink", delivered, [*(f"result:{link}" for link in delivered), "materials"], entry=app, app=key,
            commands=[{"argv": relink}],
            unavailable=None if materials and context.get("inventory_sha256") else
            "materials absent: --relink-materials and --inventory-sha256 were not given",
            outputs=[{"path": f"{folder}/{table['delivery']['materials_folder']}/inventory-provenance.json"}])
        add(f"{key}.assemble", "assemble", [*delivered, f"{key}.source-archive"],
            [*(f"result:{link}" for link in [*delivered, f"{key}.source-archive"]), f"binding:{key}"], entry=app, app=key,
            commands=[{"argv": [*delivery_py, "assemble", *common(key, folder), "--tag", "a{attempt_n}",
                                "--evidence", "{attempt}/assemble.json"]}],
            outputs=[{"path": folder}])
        add(f"{key}.check", "check", [f"{key}.assemble"], [f"result:{key}.assemble", f"binding:{key}"], entry=app, app=key,
            commands=[{"argv": [*delivery_py, "check", *common(key, folder), "--evidence", "{attempt}/check.json"]}])
    add("delivery.check", "delivery-check", [f"{app['key']}.check" for app in table["apps"]],
        ["delivery_root", *(f"result:{app['key']}.check" for app in table["apps"])], entry={},
        commands=[{"argv": [*delivery_py, "check-root", "--table", table_path, "--workspace", workspace, "--root", delivery,
                            "--run-root", run_root, "--evidence", "{attempt}/check.json"]}])
    return links


def select_links(links: list[dict], only=(), start: str | None = None, through: str | None = None) -> set[str]:
    """The ids a run may touch: --only names links (or prefixes such as 'nmt.'), --from and --through bound a range."""
    ids = [link["id"] for link in links]
    for name in (start, through):
        if name and name not in ids:
            raise ValueError(f"Unknown link: {name}")
    low = ids.index(start) if start else 0
    high = ids.index(through) if through else len(ids) - 1
    chosen = set(ids[low:high + 1])
    if only:
        wanted = set()
        for name in only:
            matches = [link_id for link_id in ids if link_id == name or (name.endswith(".") and link_id.startswith(name))]
            if not matches:
                raise ValueError(f"Unknown link or prefix: {name}")
            wanted.update(matches)
        chosen &= wanted
    return chosen


# --------------------------------------------------------------------------------------- substitution

def substitute(value, mapping: dict):
    """Replace {attempt}, {python}, {fact:...} and the like inside a command or parameter table."""
    if isinstance(value, dict):
        return {key: substitute(item, mapping) for key, item in value.items()}
    if isinstance(value, list):
        return [substitute(item, mapping) for item in value]
    if not isinstance(value, str):
        return value

    def replace(match: re.Match) -> str:
        name = match.group(1)
        if name not in mapping:
            raise KeyError(f"No value for {{{name}}}")
        return str(mapping[name])
    return PLACEHOLDER.sub(replace, value)


def fact_mapping(facts: dict | None) -> dict:
    return {f"fact:{name}": value for name, value in (facts or {}).items()}


def resolved_path(text: str, facts: dict | None) -> str:
    """A composed path with its {fact:...} placeholders filled in; one without a value stays as it is (and so names
    nothing on disk)."""
    mapping = fact_mapping(facts)
    return PLACEHOLDER.sub(lambda match: str(mapping.get(match.group(1), match.group(0))), text)


def gate_block(table: dict, context: dict, link: dict) -> dict:
    defaults = table["defaults"]
    return {"module": f"{context['workspace']}/{defaults['build_module']}", "lease_root": context["run_root"],
            "probe_root": f"{context['run_root']}/gate", "timeout_seconds": defaults["gate_timeout_seconds"],
            "probe_timeout_seconds": defaults["probe_timeout_seconds"], "min_free_gb": link["min_free_gb"],
            "min_commit_gb": link["min_commit_gb"], "busy": defaults["busy"], "session_id": context.get("session_id") or ""}


def link_spec(link: dict, *, attempt_dir: str, attempt: int, tools: dict, facts: dict, context: dict, table: dict) -> dict:
    """What Invoke-RehearsalLink.ps1 (or the driver, for a link without a gate) receives, every placeholder resolved."""
    check_log_folder(attempt_dir)
    mapping = {"attempt": attempt_dir, "attempt_n": attempt, **tools}
    mapping.update({f"fact:{name}": value for name, value in facts.items()})
    cwd = substitute(link["cwd"], mapping)
    spec = {"link": link["id"], "attempt": attempt, "cwd": cwd, "pwsh": tools.get("pwsh"),
            "gate": gate_block(table, context, link) if link["gate"] else None,
            "runner": None, "commands": [{**command, "cwd": cwd} for command in substitute(link["commands"], mapping)],
            "hold_slot": None, "environment": sdk_environment(context)}
    if link["runner"]:
        spec["runner"] = {"wrapper": substitute(link["runner"]["wrapper"], mapping),
                          "parameters": substitute(link["runner"]["parameters"], mapping)}
    if link["hold_slot"]:
        gate = gate_block(table, context, link)
        spec["hold_slot"] = {"module": gate["module"], "lease_root": gate["probe_root"],
                             "timeout_seconds": gate["probe_timeout_seconds"], "session_id": gate["session_id"]}
    return spec


def dry_run_spec(link: dict, folder: str, facts: dict | None = None) -> dict:
    """The runner call of one link with -DryRun: no lock, no SDK, no environment change (Invoke-MultitoolBuild)."""
    mapping = {"attempt": folder, **fact_mapping(facts)}
    parameters = substitute(link["runner"]["parameters"], mapping)
    return {"link": link["id"], "attempt": 0, "cwd": None, "pwsh": None, "gate": None, "commands": [], "hold_slot": None,
            "runner": {"wrapper": substitute(link["runner"]["wrapper"], mapping), "parameters": {**parameters, "DryRun": True}},
            "environment": {}}


def expected_dotnet(link: dict, attempt_dir: str, facts: dict | None = None) -> list[str]:
    return substitute(link["runner"]["dotnet"], {"attempt": attempt_dir, **fact_mapping(facts)})


def sdk_environment(context: dict) -> dict:
    """The process-scoped toolchain of every child: the exact SDK of --dotnet-root, nothing machine-wide."""
    root = str(PureWindowsPath(context["dotnet_root"])) if re.match(r"^[A-Za-z]:", context["dotnet_root"]) else context["dotnet_root"]
    environment = {"DOTNET_ROOT": root, "DOTNET_MULTILEVEL_LOOKUP": "0", "PATH_PREPEND": root}
    if context.get("session_id"):
        environment["MULTITOOL_BUILD_SESSION_ID"] = context["session_id"]
    return environment


def child_environment(context: dict, base: dict | None = None) -> dict:
    """os.environ with the SDK environment applied: DOTNET_ROOT, DOTNET_MULTILEVEL_LOOKUP=0, the SDK first on PATH."""
    environment = dict(os.environ if base is None else base)
    wanted = sdk_environment(context)
    path_key = next((name for name in environment if name.upper() == "PATH"), "PATH")
    environment[path_key] = wanted.pop("PATH_PREPEND") + os.pathsep + environment.get(path_key, "")
    environment.update(wanted)
    return environment


# ------------------------------------------------------------------------------------- decide and walk

def _without_logs(value):
    """Log file arguments name the attempt's folder; they are not inputs."""
    if isinstance(value, dict):
        return {key: _without_logs(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [_without_logs(item) for item in value if not (isinstance(item, str) and item.startswith("-flp"))]
    return value


def fingerprint(link: dict, facts: dict) -> str:
    """A link's identity: its commands and the value of every fact it reads. A missing fact is an error."""
    missing = [name for name in link["inputs"] if name not in facts]
    if missing:
        raise KeyError(f"{link['id']} lacks input facts: {', '.join(missing)}")
    command = _without_logs({"runner": (link["runner"] or {}).get("parameters"), "wrapper": (link["runner"] or {}).get("wrapper"),
                             "commands": link["commands"]})
    payload = {"id": link["id"], "command": command, "inputs": {name: facts[name] for name in sorted(link["inputs"])}}
    return hashlib.sha256(json.dumps(payload, sort_keys=True, separators=(",", ":")).encode("utf-8")).hexdigest()


def changed_inputs(link: dict, record: dict | None, facts: dict) -> list[str]:
    recorded = (record or {}).get("facts", {})
    return [name for name in sorted(link["inputs"]) if recorded.get(name) != facts.get(name)]


def decide(link: dict, records: dict, facts: dict, outputs_present: bool = True) -> tuple[str, str]:
    """run, skip or blocked for one link. A passed link is skipped while its inputs and outputs are unchanged."""
    if link.get("unavailable"):
        return "blocked", link["unavailable"]
    for dependency in link["depends"]:
        if records.get(dependency, {}).get("status") != "pass":
            return "blocked", f"{dependency} has not passed"
    record = records.get(link["id"])
    if record is None:
        return "run", "never run"
    if record.get("status") != "pass":
        return "run", f"previous result: {record.get('status', 'unknown')}"
    if record.get("fingerprint") != fingerprint(link, facts):
        differing = changed_inputs(link, record, facts)
        return "run", "inputs changed: " + (", ".join(differing) if differing else "command")
    if not outputs_present:
        return "run", "recorded outputs are missing or changed"
    return "skip", "passed with the same inputs"


def result_fact(record: dict) -> str:
    """What a downstream link reads of an upstream one: its fingerprint and what it produced."""
    return f"{record.get('fingerprint', '')}:{record.get('outputs', '')}"


def with_result_facts(records: dict, facts: dict) -> dict:
    facts = dict(facts)
    for link_id, record in records.items():
        if record.get("status") == "pass":
            facts[f"result:{link_id}"] = result_fact(record)
    return facts


def next_step(links: list[dict], records: dict, facts: dict, *, after: str | None = None, selected: set | None = None,
              outputs_present: dict | None = None) -> tuple[dict, dict | None, str]:
    """From the link after `after`, mark skipped and blocked links and return the first that must run.

    One run of the driver passes over the chain once, so a link that failed is not retried in the same run.
    """
    records = {key: dict(value) for key, value in records.items()}
    ids = [link["id"] for link in links]
    start = ids.index(after) + 1 if after else 0
    for link in links[start:]:
        if selected is not None and link["id"] not in selected:
            continue
        current = with_result_facts(records, facts)
        present = (outputs_present or {}).get(link["id"], True)
        action, reason = decide(link, records, current, present)
        if action == "skip":
            continue
        if action == "blocked":
            previous = records.get(link["id"], {})
            records[link["id"]] = {"status": "not run", "reason": reason, "attempt": previous.get("attempt", 0)}
            continue
        return records, link, reason
    return records, None, "end of chain"


def apply_outcome(link: dict, records: dict, facts: dict, outcome: str, *, reason: str = "", details: dict | None = None,
                  attempts: dict | None = None) -> tuple[dict, dict]:
    """Record one outcome. refused leaves the link 'not run'; a failed Linux link uses up its label."""
    if outcome not in OUTCOMES:
        raise ValueError(f"Unknown outcome: {outcome}")
    records = {key: dict(value) for key, value in records.items()}
    attempts = dict(attempts or {})
    previous = records.get(link["id"], {})
    if outcome == "refused":
        records[link["id"]] = {**previous, "status": "not run", "reason": "refused: " + (reason or "the machine is held")}
        if previous.get("status") == "pass":
            records[link["id"]]["status"] = "pass"  # a refused rerun leaves an earlier pass standing
        return records, attempts
    current = with_result_facts(records, facts)
    record = {"status": "pass" if outcome == "pass" else "fail",
              "reason": reason or ("" if outcome == "pass" else outcome),
              "fingerprint": fingerprint(link, current), "facts": {name: current[name] for name in link["inputs"]},
              "attempt": (details or {}).get("attempt", previous.get("attempt", 0) + 1)}
    record.update({key: value for key, value in (details or {}).items() if key != "attempt"})
    if outcome == "timeout":
        record["reason"] = reason or "over its time limit"
    records[link["id"]] = record
    if outcome != "pass" and link.get("uses_label"):
        # prepare-linux-acceptance.py and linux-acceptance.sh refuse an existing label: the next run takes a new one.
        for stale in link.get("label_links", []):
            if stale != link["id"] and stale in records:
                records[stale] = {**records[stale], "status": "stale", "reason": f"{link['id']} failed: a new label is needed"}
        if link.get("app"):
            attempts[link["app"]] = int(attempts.get(link["app"], 1)) + 1
    return records, attempts


def walk(links: list[dict], records: dict, facts: dict, outcome, *, selected: set | None = None) -> tuple[dict, str]:
    """Run the chain in order with outcome(link) -> pass, fail, refused or timeout (used by the tests)."""
    after = None
    while True:
        records, link, reason = next_step(links, records, facts, after=after, selected=selected)
        if link is None:
            return records, "end of chain"
        status = outcome(link)
        records, _ = apply_outcome(link, records, facts, status, reason="" if status != "pass" else reason)
        if status == "refused":
            return records, f"stopped at {link['id']}: refused"
        if status == "timeout":
            return records, f"stopped at {link['id']}: over its time limit"
        after = link["id"]


def attempt_number(record: dict | None, existing: list[int]) -> int:
    """The next attempt folder: one more than both the record and any folder already on disk."""
    return max([int((record or {}).get("attempt", 0)), *existing, 0]) + 1


def classify(link: dict, *, exit_code: int | None, timed_out: bool, console: str) -> tuple[str, str]:
    """pass, fail, refused or timeout from what the link left in console.log.

    A refusal leaves the link "not run" and stops the chain: the gate saw another session's process ("held"),
    or memory or a build slot was not there in time ("not admitted"), or the link's own command was not admitted.
    """
    if timed_out:
        return "timeout", f"over its time limit of {link['timeout_minutes']} minutes; the process was left running"
    console = console.replace("\r\n", "\n")
    if link["gate"]:
        marks = [(word, rest.strip()) for word, rest in GATE_LINE.findall(console)]
        words = [word for word, _ in marks]
        for word, rest in marks:
            if word == "HELD":
                return "refused", "held " + rest.lstrip(": ")
            if word == "NOT ADMITTED":
                return "refused", "not admitted " + rest.lstrip(": ")
        if "admitted" not in words or "started" not in words:
            return "refused", "not admitted: the gate did not report admission (see console.log)"
    if link["runner"] and not RUNNER_ADMITTED.search(console):
        if "Timed out waiting for" in console:
            return "refused", "not admitted: the runner found no build slot within its admission time"
        return "fail", f"exit {exit_code}: the runner stopped before admission (see console.log)"
    if link["hold_slot"] and not HOLD_ADMITTED.search(console):
        return "refused", "not admitted: the link's child could not acquire an additional build slot"
    if exit_code == 0:
        return "pass", ""
    return "fail", f"exit {exit_code}"


def refusal_exit(reason: str) -> int:
    return EXIT["held"] if reason.startswith("held") else EXIT["not admitted"]


def dotnet_lines(console: str) -> list[str]:
    return [line.rstrip() for line in DOTNET_LINE.findall(console)]


# ------------------------------------------------------------------------------------------- the record

def status_of(link: dict, records: dict) -> str:
    """The record's three words: pass, fail or not run."""
    status = records.get(link["id"], {}).get("status", "not run")
    return status if status in ("pass", "fail") else "not run"


def row2_verdict(links: list[dict], records: dict, eligibility: dict) -> dict:
    """Row 2 is proposed only when every row 2 link passed and every tree's build inputs were committed."""
    open_links = [link["id"] for link in links if link["row2"] and status_of(link, records) != "pass"]
    reasons = [name for name, ok in sorted(eligibility.items()) if not ok]
    return {"accept": not open_links and not reasons, "open_links": open_links, "unrecorded_inputs": reasons}


def verdict_line(links: list[dict], records: dict, eligibility: dict) -> str:
    verdict = row2_verdict(links, records, eligibility)
    counts = {word: sum(status_of(link, records) == word for link in links) for word in WORDS}
    head = f"Links: {counts['pass']} pass, {counts['fail']} fail, {counts['not run']} not run. Row 2: "
    if verdict["accept"]:
        return head + "every link passed on recorded inputs; proposed for acceptance."
    parts = []
    if verdict["open_links"]:
        parts.append("links " + ", ".join(verdict["open_links"]))
    if verdict["unrecorded_inputs"]:
        parts.append("inputs not recorded: " + ", ".join(verdict["unrecorded_inputs"]))
    return head + "open (" + "; ".join(parts) + ")."


def commit_of(link: dict, entry: dict) -> str:
    facts = entry.get("facts") or {}
    if link.get("app") == "shared":
        parts = str(facts.get("pin:awe", "")).split("|")
        return parts[1][:8] if len(parts) > 1 else ""
    return str(facts.get(f"head:{link.get('app')}", ""))[:8] if link.get("app") else ""


def record_lines(links: list[dict], records: dict, eligibility: dict) -> list[str]:
    """The link table and the one-line verdict for the checklist."""
    lines = ["| Link | Result | Commit | Attempt | Minutes | Warnings | Note |",
             "| --- | --- | --- | ---: | ---: | ---: | --- |"]
    for link in links:
        entry = records.get(link["id"], {})
        minutes = entry.get("minutes")
        warnings = (entry.get("warnings") or {}).get("events")
        note = str(entry.get("reason", "")).replace("|", "/")
        if entry.get("label"):
            note = (note + "; " if note else "") + f"label {entry['label']}"
        lines.append(f"| {link['id']} | {status_of(link, records)} | {commit_of(link, entry)} | {entry.get('attempt') or ''} | "
                     f"{'' if minutes is None else minutes} | {'' if warnings is None else f'{warnings:,}'} | {note} |")
    lines += ["", verdict_line(links, records, eligibility)]
    return lines


ROW2_CLAUSES = [
    ("recursive, no sibling dependency", "preflight pins; consumer receipts of the four restores; source-only-<phase>-final.json of the four phases"),
    ("locked", "five restores with --locked-mode and lock files unchanged; the guest's locked restores"),
    ("Windows source builds", "shared.build and the four builds (an application marked windows_source builds the committed "
                              "archive its <key>.windows-source link extracted)"),
    ("Linux source builds", "the four phases"),
    ("Windows publishes", "nine publishes with --no-restore"),
    ("recorded inputs", "one Shared commit, one SDK, committed build inputs in every tree"),
    ("command-line behaviour", "four Windows smokes; the published checks of the four phases"),
]


def eligibility_of(observations: dict) -> dict:
    return {tree: not item.get("dirty_inputs") for tree, item in sorted(observations.get("trees", {}).items())}


def toolchain_statement(context: dict, observations: dict) -> str:
    selected = ", ".join(f"{tree} {version}" for tree, version in sorted(observations.get("sdk", {}).items())) or "not read"
    guest = ", ".join(f"{key} {value}" for key, value in sorted(observations.get("guest", {}).get("sdk", {}).items())) or "not read"
    return (f"The Windows SDK configured for this rehearsal is {context.get('sdk_version')} at "
            f"{context.get('dotnet_root')}. The rehearsal sets DOTNET_ROOT to that folder, sets DOTNET_MULTILEVEL_LOOKUP=0 "
            f"and puts that folder first on PATH for its child processes. "
            f"SDKs observed in the input trees: {selected}. Guest: {guest}.")


def archive_builds(links: list[dict], observations: dict) -> dict:
    """{key: {commit, root, uncommitted build inputs}} of every application whose Windows links build its committed
    archive, with the build folder named after the HEAD the run read."""
    result = {}
    for link in links:
        if link["kind"] != "windows-source":
            continue
        key = link["app"]
        tree = observations.get("trees", {}).get(key, {})
        head = str(tree.get("head", ""))
        result[key] = {"commit": head, "root": resolved_path(link["source_root"], {f"head12:{key}": head[:12]} if head else {}),
                       "uncommitted_build_inputs": len(tree.get("dirty_inputs") or [])}
        if tree.get("revision"):
            result[key]["revision"] = tree["revision"]
    return result


def archive_build_lines(links: list[dict], observations: dict) -> list[str]:
    """Describe the archive inputs. The link table records extraction and build outcomes."""
    return [f"- {key} Windows source: committed archive at {item['commit'] or '(HEAD not read)'}"
            + (" (selected by --revision)" if item.get("revision") else "")
            + f" with Shared S's allowlisted paths. Extraction destination is {item['root']}. "
            f"The live checkout has {item['uncommitted_build_inputs']} uncommitted build inputs outside the archive."
            for key, item in sorted(archive_builds(links, observations).items())]


def record_document(links: list[dict], records: dict, observations: dict, context: dict, stop: str,
                    extra: dict | None = None) -> dict:
    eligibility = eligibility_of(observations)
    return {"schema": 1, "run": context.get("run_id"), "written": context.get("now"), "stop": stop,
            "inputs": {"shared_commit": context.get("shared_commit"), "sdk_version": context.get("sdk_version"),
                       "toolchain": {"dotnet_root": context.get("dotnet_root"), "environment": sdk_environment(context),
                                     "statement": toolchain_statement(context, observations),
                                     "basis": context.get("toolchain_basis", "")},
                       "windows_builds_from_archive": archive_builds(links, observations),
                       "trees": observations.get("trees", {}), "sdk": observations.get("sdk", {}),
                       "sdk_root": observations.get("sdk_root", {}), "guest": observations.get("guest", {}),
                       "tools": observations.get("tools", {}), "tooling": observations.get("tooling", {})},
            "links": [{"id": link["id"], "result": status_of(link, records), **records.get(link["id"], {})} for link in links],
            "row2": row2_verdict(links, records, eligibility), "verdict": verdict_line(links, records, eligibility),
            **(extra or {})}


def record_markdown(links: list[dict], records: dict, observations: dict, context: dict, stop: str,
                    extra: dict | None = None) -> str:
    eligibility, extra = eligibility_of(observations), extra or {}
    lines = [f"# Chain rehearsal {context.get('run_id', '')}", "", f"Written {context.get('now', '')}. Stopped: {stop}.", "",
             "## Inputs", "", "| Tree | Commit | Pin | Build inputs |", "| --- | --- | --- | --- |",
             f"| Shared S | {context.get('shared_commit', '')} | | |"]
    archived = archive_builds(links, observations)
    for tree, item in sorted(observations.get("trees", {}).items()):
        dirty = item.get("dirty_inputs") or []
        pin = item.get("gitlink") or ""
        pin_word = "" if tree == "shared" else ("pin S" if pin == context.get("shared_commit") else f"pin {pin[:8]}")
        lines.append(f"| {tree} | {item.get('head', '')} | {pin_word} | "
                     + ("clean" if not dirty else f"{len(dirty)} uncommitted build inputs"
                        + (" (recorded; not built)" if tree in archived else "")) + " |")
    if archived:
        lines += ["", *archive_build_lines(links, observations)]
    lines += ["", "SDK: " + toolchain_statement(context, observations), "", "## Links", "",
              *record_lines(links, records, eligibility), "", "## Warnings per rule", ""]
    for link in links:
        warnings = records.get(link["id"], {}).get("warnings")
        if warnings and warnings.get("events"):
            top = ", ".join(f"{code} {count:,}" for code, count in warnings.get("top", []))
            scopes = ", ".join(f"{name} {count:,}" for name, count in sorted(warnings.get("scopes", {}).items()))
            agree = {True: "agrees with the log", False: "DIFFERS from the log", None: "the log has no summary"}[warnings.get("consistent")]
            lines.append(f"- {link['id']}: {warnings['events']:,} events, {warnings.get('sites', 0):,} sites ({scopes}); {agree}. {top}")
    lines += ["", "## Row 2, clause by clause", ""]
    lines += [f"- {clause}: {evidence}" for clause, evidence in ROW2_CLAUSES]
    if extra.get("left_running"):
        lines += ["", "## Left running", "", *(f"- {item}" for item in extra["left_running"])]
    removable = [*(f"superseded folder {item}" for item in extra.get("superseded", [])),
                 *(f"Linux label {item} (Windows evidence and guest cache)" for item in extra.get("used_labels", []))]
    if removable:
        lines += ["", "## For a person to remove (no script deletes)", "", *(f"- {item}" for item in removable)]
    lines += ["", verdict_line(links, records, eligibility), "",
              "Proposing is all this record does; accepting a row is the owner's.", ""]
    return "\n".join(lines)


def delivery_readme(context: dict, table: dict) -> str:
    names = ", ".join(app["name"] for app in table["apps"])
    return "\n".join([
        f"# Rehearsal delivery folder ({context.get('run_id')})", "",
        f"Made by the chain rehearsal {context.get('run_id')} from Shared {context.get('shared_commit')} with the exact "
        f"SDK {context.get('sdk_version')} ({context.get('dotnet_root')}). It is a rehearsal of the December delivery, "
        "not the delivery: nothing in it was pushed, uploaded or handed over.", "",
        f"One folder per application ({names}), each with its Windows GUI publish, its Windows and Linux command-line "
        "publishes, a source archive made with git archive from the exact commits, the notices and the relink materials "
        "(when supplied), and a MANIFEST.json of every file.", "",
        "REHEARSAL-RESULT.md and REHEARSAL-RESULT.json are the record of the run. A `.superseded` folder, when present, "
        "holds earlier attempts that were moved aside instead of deleted: remove it by hand before any handover.", ""])


# ------------------------------------------------------------------------------------- facts (pure part)

def parse_porcelain_z(data: bytes) -> list[tuple[str, str]]:
    """`git status --porcelain=v1 -z` as (status, path); a rename gives its new path."""
    items, parts, index = [], data.split(b"\0"), 0
    while index < len(parts):
        entry = parts[index]
        index += 1
        if not entry:
            continue
        status, path = entry[:2].decode("ascii"), entry[3:].decode("utf-8")
        if status[0] in "RC":
            index += 1  # the original path follows a rename or copy
        items.append((status, path))
    return items


def dirty_build_inputs(entries: list[tuple[str, str]], input_roots: list[str], input_files=(), input_suffixes=()) -> list[str]:
    """Paths of `git status` that this tree's build or publish reads.

    Inputs are the folders of the solution's projects, the published notices and the root build files.
    Documents, research tools and outputs are not inputs, so they do not make a run ineligible.
    """
    result = []
    files = {name.casefold() for name in input_files}
    suffixes = tuple(suffix.casefold() for suffix in input_suffixes)
    for _, path in entries:
        path = path.strip().strip('"')
        if not path:
            continue
        top_level = "/" not in path.rstrip("/")
        if (path.startswith(tuple(input_roots)) or (top_level and path.casefold() in files)
                or (top_level and path.casefold().endswith(suffixes))):
            result.append(path)
    return sorted(result)


def parse_gitlink(ls_tree: str) -> str | None:
    """The commit of one `git ls-tree HEAD <path>` line for a submodule, or None."""
    fields = ls_tree.strip().split()
    if len(fields) >= 3 and fields[0] == "160000" and fields[1] == "commit" and COMMIT.match(fields[2]):
        return fields[2]
    return None


def illink_version(lock: dict) -> str | None:
    for dependencies in lock.get("dependencies", {}).values():
        entry = dependencies.get("Microsoft.NET.ILLink.Tasks")
        if entry and entry.get("resolved"):
            return entry["resolved"]
    return None


def environment_sdk(text: str) -> str | None:
    """The SDK version in a guest environment.log, from `dotnet --info` (".NET SDK:" then "Version: x")."""
    lines = text.splitlines()
    for index, line in enumerate(lines):
        if line.strip().startswith(".NET SDK"):
            for following in lines[index + 1:index + 6]:
                match = re.match(r"^\s*Version:\s*(\S+)", following)
                if match:
                    return match.group(1)
    return None


def wslconfig_memory(text: str) -> str:
    """The memory line of [wsl2] in .wslconfig, or 'not set'."""
    section = None
    for line in text.splitlines():
        stripped = line.strip()
        if stripped.startswith("[") and stripped.endswith("]"):
            section = stripped[1:-1].strip().lower()
        elif section == "wsl2" and re.match(r"^memory\s*=", stripped, re.IGNORECASE):
            return stripped.split("=", 1)[1].strip()
    return "not set"


def digest_of(value) -> str:
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":")).encode("utf-8")).hexdigest()


def listing_digest(entries: list[tuple[str, int, int]]) -> str:
    """Digest of a folder listing: (relative path, size, modification time in ns); empty means nothing there."""
    if not entries:
        return ""
    return digest_of(sorted([path, size, mtime] for path, size, mtime in entries))


def facts_from_observations(observations: dict, context: dict) -> dict:
    """Every input fact of the chain from one set of observations; pure, so a run can be replayed."""
    facts: dict[str, str] = {}
    trees = observations["trees"]
    for key, tree in trees.items():
        facts[f"head:{key}"] = tree["head"]
        legacy = ",".join(f"{item['path']}={item['gitlink']}|{item['head']}|{'clean' if item['clean'] else 'dirty'}"
                          for item in tree.get("legacy", []))
        facts[f"pin:{key}"] = (f"{tree.get('gitlink')}|{tree.get('submodule_head')}|"
                               f"{'clean' if tree.get('submodule_clean') else 'dirty'}" + (f"|{legacy}" if legacy else ""))
        facts[f"dirty:{key}"] = digest_of(tree.get("dirty_entries", []))
        facts[f"locks:{key}"] = digest_of(tree.get("locks", {}))
    facts["heads"] = digest_of({key: tree["head"] for key, tree in trees.items()})
    facts["pins"] = digest_of({key: facts[f"pin:{key}"] for key in trees})
    facts["sdk"] = digest_of({"selected": observations.get("sdk", {}), "root": observations.get("sdk_root", {}),
                              "required": context.get("sdk_version")})
    facts["tooling"] = digest_of(observations.get("tooling", {}))
    guest = observations.get("guest", {})
    for key, value in guest.get("sdk", {}).items():
        facts[f"guest_sdk:{key}"] = value
    facts["guest_memory"] = guest.get("memory", "not read")
    facts["materials"] = observations.get("materials", "absent")
    for key, value in observations.get("bindings", {}).items():
        facts[f"binding:{key}"] = value
    facts["delivery_root"] = digest_of({"root": context["delivery_root"], "findings": observations.get("delivery_findings", [])})
    return derived_facts(facts)


def derived_facts(facts: dict) -> dict:
    """Facts computed from others: head12:<key>, the first 12 digits of head:<key>, names a build folder."""
    facts = dict(facts)
    for name, value in list(facts.items()):
        if name.startswith("head:"):
            facts["head12:" + name[len("head:"):]] = str(value)[:12]
    return facts


def preflight_findings(observations: dict, context: dict, dry_runs: dict | None = None) -> list[str]:
    """Everything that stops the chain at the preflight; dirty build inputs are recorded, not findings."""
    findings, shared = [], context["shared_commit"]
    for key, tree in sorted(observations["trees"].items()):
        if key == "shared":
            if tree["head"] != shared:
                findings.append(f"shared: the pinned checkout is at {tree['head']}, not S")
            if tree.get("dirty_inputs"):
                findings.append("shared: the pinned checkout has uncommitted build inputs")
            continue
        if tree.get("gitlink") != shared:
            findings.append(f"{key}: the committed gitlink is {tree.get('gitlink')}, not S")
        if tree.get("submodule_head") != tree.get("gitlink") or not tree.get("submodule_clean"):
            findings.append(f"{key}: the submodule checkout is not clean at its gitlink")
        for item in tree.get("legacy", []):
            if item["head"] != item["gitlink"] or not item["clean"]:
                findings.append(f"{key}: {item['path']} is not clean at its gitlink")
    sdk_root = observations.get("sdk_root", {})
    if not sdk_root.get("host"):
        findings.append(f"the SDK root {context.get('dotnet_root')} holds no dotnet host")
    elif context["sdk_version"] not in sdk_root.get("sdks", []):
        findings.append(f"the SDK root {context.get('dotnet_root')} holds no SDK {context['sdk_version']} "
                        f"(found {', '.join(sdk_root.get('sdks', [])) or 'none'})")
    for tree, version in sorted(observations.get("sdk", {}).items()):
        if version != context["sdk_version"]:
            findings.append(f"{tree}: selects SDK {version}, not {context['sdk_version']}")
    tooling = observations.get("tooling", {})
    if tooling.get("differs_from_s") is not False:
        findings.append("the tooling in use differs from the tooling at S (or S is not known to canonical Shared)")
    if tooling.get("dirty"):
        findings.append("uncommitted tooling: " + ", ".join(tooling["dirty"]))
    findings += [f"delivery root: {item}" for item in observations.get("delivery_findings", [])]
    findings += [f"build sources root: {item}" for item in observations.get("build_sources_findings", [])]
    tools = observations.get("tools", {})
    if not str(tools.get("pwsh", "")).startswith(("7.", "8.", "9.")):
        findings.append(f"PowerShell 7 is required, found {tools.get('pwsh')}")
    if not tools.get("python"):
        findings.append("Python was not found")
    for link_id, difference in sorted((dry_runs or {}).items()):
        if difference:
            findings.append(f"{link_id}: the dry run differs: {difference}")
    return findings


def external_input_notes(table: dict, context: dict) -> list[str]:
    """Flag missing local media before archiving, without blocking independent Windows builds."""
    notes = []
    for app in table["apps"]:
        link = app["key"] + ".linux-archive"
        if app.get("corpus"):
            folder = Path(context["workspace"]) / app["folder"] / "Sample"
            if not folder.is_dir():
                notes.append(f"{link}: missing original game folder {folder}. Attach the external Sample folder before archiving.")
        for declaration in app.get("fixtures", []):
            name, _, path = declaration.partition("=")
            if not Path(path).is_file():
                notes.append(f"{link}: missing external fixture {name} at {path}.")
    return notes


def lock_notes(observations: dict) -> list[str]:
    """Lock files whose ILLink version differs from HEAD's: a locked restore with the exact SDK will refuse them."""
    notes = []
    for tree, item in sorted(observations.get("trees", {}).items()):
        for name, version in sorted(item.get("illink", {}).items()):
            committed = item.get("illink_head", {}).get(name)
            if committed != version:
                notes.append(f"{tree}: {name} names ILLink {version} in the working tree, {committed} at HEAD")
    return notes


def compare_dry_run(expected: list[str], printed: list[str] | None) -> str:
    """'' when the runner's dry run prints the composed list (the target compared without case)."""
    if printed is None:
        return "the dry run printed no plan"
    if len(expected) != len(printed):
        return f"{len(printed)} arguments printed, {len(expected)} expected"
    for index, (want, got) in enumerate(zip(expected, printed)):
        same = want.casefold() == got.casefold() if index == 1 else want == got
        if not same:
            return f"argument {index}: printed {got!r}, expected {want!r}"
    return ""


def dry_run_arguments(console: str) -> list[str] | None:
    """The Arguments array of the plan JSON the runner writes after 'Dry run:'."""
    start = console.find("{", console.find("Dry run:") if "Dry run:" in console else 0)
    if start < 0:
        return None
    depth, end = 0, None
    for index in range(start, len(console)):
        character = console[index]
        if character == "{":
            depth += 1
        elif character == "}":
            depth -= 1
            if depth == 0:
                end = index + 1
                break
    try:
        plan = json.loads(console[start:end])
    except (TypeError, ValueError):
        return None
    arguments = plan.get("Arguments")
    return [str(item) for item in arguments] if isinstance(arguments, list) else None


def linux_archive_findings(manifest: dict, label: str, head: str, shared: str, app: dict | None = None) -> list[str]:
    """What is wrong with one Linux source archive; with `app` (an application built from its committed archive), the
    manifest must also name the table's release allowlist."""
    source = manifest.get("sources", {}).get(label)
    if not source:
        return [f"the manifest has no source {label}"]
    findings = []
    if source.get("baseCommit") != head:
        findings.append(f"baseCommit {source.get('baseCommit')} is not HEAD {head}")
    if app is not None:
        if app.get("nmt_records") and manifest.get("nmtRecords") is not True:
            findings.append("the archive omits the original Neversoft Records check")
        allowlist = source.get("releaseAllowlist") or {}
        shared_paths = load_sibling("rehearsal_delivery").shared_archive_paths(app)
        if allowlist.get("applicationExcluded") != list(app.get("source_exclude", [])) or allowlist.get("sharedIncluded") != shared_paths:
            findings.append(f"the archive does not name the table's release allowlist of {app['key']}")
    commits = [item.get("commit") for item in source.get("submodules", []) if str(item.get("path", SHARED)) == SHARED]
    if commits[:1] != [shared]:
        findings.append(f"the Shared submodule commit is {commits[:1]}, not S")
    if not manifest.get("archiveSha256"):
        findings.append("the manifest records no archive hash")
    return findings


# ------------------------------------------------------------------------------------- impure helpers

def git(repository: Path, *arguments: str, timeout: int = 600) -> bytes:
    """Read-only git; no optional locks, no network."""
    return subprocess.run(["git", "--no-optional-locks", "-C", str(repository), *arguments], check=True,
                          capture_output=True, timeout=timeout, creationflags=NO_WINDOW).stdout


def file_sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def lock_files(root: Path) -> dict[str, str]:
    names = [item for item in git(root, "ls-files", "-z", "--", LOCK_FILES).decode("utf-8").split("\0") if item]
    return {name: (file_sha256(root / name) if (root / name).is_file() else "missing") for name in sorted(names)}


def manifest_lock_findings(root: Path, manifest: dict) -> list[str]:
    """The lock files of a build folder's manifest (LOCK_FILES, as git matches it: `*` crosses folders), each still the
    git blob its commit records. A build folder is not a checkout, so its manifest stands for git ls-files."""
    blob_of = load_sibling("rehearsal_delivery").file_blob_id
    rows = [row for row in manifest.get("files", []) if fnmatch.fnmatchcase(row["path"].casefold(), LOCK_FILES)]
    findings = [] if rows else ["the manifest lists no lock file"]
    for row in rows:
        path = Path(root).joinpath(*row["path"].split("/"))
        if not path.is_file():
            findings.append(f"missing: {row['path']}")
        elif blob_of(path) != row["blob"]:
            findings.append(f"not the committed blob {row['blob']}: {row['path']}")
    return findings


def observe_tree(root: Path, entry: dict, table: dict, legacy=(), revision: str | None = None) -> dict:
    """The facts of one tree at HEAD, or at --revision's commit (an application marked windows_source only): then the
    head, the committed lock files and the gitlinks are that commit's, and the live checkout is only recorded."""
    ref = revision or "HEAD"
    if revision:
        try:
            head = git(root, "rev-parse", "--verify", "--quiet", f"{revision}^{{commit}}").decode().strip()
        except subprocess.CalledProcessError:
            raise SystemExit(f"--revision {revision} is not a commit of {root}") from None
    else:
        head = git(root, "rev-parse", "HEAD").decode().strip()
    tree = {"root": str(root), "head": head}
    if revision:
        tree["revision"] = revision
    entries = parse_porcelain_z(git(root, "status", "--porcelain=v1", "-z", "--untracked-files=all"))
    inputs = dirty_build_inputs(entries, entry["input_roots"], table.get("input_files", ()), table.get("input_suffixes", ()))
    status = dict((path, code) for code, path in entries)
    tree["dirty_inputs"] = inputs
    tree["dirty_entries"] = [[status.get(path, ""), path, file_sha256(root / path) if (root / path).is_file() else "absent"]
                             for path in inputs]
    tree["uncommitted"] = len(entries)
    tree["locks"] = lock_files(root)
    tree["illink"], tree["illink_head"] = {}, {}
    for name in tree["locks"]:
        try:
            tree["illink"][name] = illink_version(json.loads((root / name).read_text(encoding="utf-8-sig")))
        except (OSError, ValueError):
            tree["illink"][name] = "unreadable"
        try:
            tree["illink_head"][name] = illink_version(json.loads(git(root, "show", f"{ref}:{name}").decode("utf-8-sig")))
        except (subprocess.CalledProcessError, ValueError):
            tree["illink_head"][name] = "not at HEAD"
    if (root / SHARED).exists():
        tree["gitlink"] = parse_gitlink(git(root, "ls-tree", ref, SHARED).decode())
        module = root / SHARED
        tree["submodule_head"] = git(module, "rev-parse", "HEAD").decode().strip()
        tree["submodule_clean"] = not git(module, "status", "--porcelain=v1", "--untracked-files=all").strip()
    tree["legacy"] = []
    for item in legacy:
        path = root / item["path"]
        tree["legacy"].append({"path": item["path"], "gitlink": parse_gitlink(git(root, "ls-tree", ref, item["path"]).decode()),
                               "head": git(path, "rev-parse", "HEAD").decode().strip(),
                               "clean": not git(path, "status", "--porcelain=v1", "--untracked-files=all").strip()})
    return tree


def dotnet_host(context: dict) -> Path | None:
    root = Path(context["dotnet_root"])
    for name in ("dotnet.exe", "dotnet"):
        if (root / name).is_file():
            return root / name
    return None


def dotnet_version(root: Path, context: dict) -> str:
    """`dotnet --version` in one tree, with the exact SDK's host and environment."""
    host = dotnet_host(context)
    if host is None:
        return "unavailable (no dotnet host in the SDK root)"
    try:
        result = subprocess.run([str(host), "--version"], cwd=root, capture_output=True, text=True, timeout=120,
                                env=child_environment(context), creationflags=NO_WINDOW)
    except (OSError, subprocess.TimeoutExpired) as error:
        return f"unavailable ({error.__class__.__name__})"
    return result.stdout.strip().splitlines()[-1] if result.returncode == 0 and result.stdout.strip() else f"failed (exit {result.returncode})"


def tool_versions(context: dict) -> dict:
    versions = {"python": platform.python_version()}
    for name, argv in (("git", ["git", "--version"]),
                       ("pwsh", [context["tools"]["pwsh"], "-NoProfile", "-NonInteractive", "-Command",
                                 "$PSVersionTable.PSVersion.ToString()"])):
        try:
            result = subprocess.run(argv, capture_output=True, text=True, timeout=120, creationflags=NO_WINDOW)
            versions[name] = result.stdout.strip().replace("git version ", "") if result.returncode == 0 else None
        except (OSError, subprocess.TimeoutExpired):
            versions[name] = None
    return versions


def available_memory_gb() -> float | None:
    """Free physical memory now (GlobalMemoryStatusEx); None where it cannot be read."""
    if os.name != "nt":
        return None
    import ctypes

    class MemoryStatus(ctypes.Structure):
        _fields_ = [("dwLength", ctypes.c_ulong), ("dwMemoryLoad", ctypes.c_ulong), ("ullTotalPhys", ctypes.c_ulonglong),
                    ("ullAvailPhys", ctypes.c_ulonglong), ("ullTotalPageFile", ctypes.c_ulonglong),
                    ("ullAvailPageFile", ctypes.c_ulonglong), ("ullTotalVirtual", ctypes.c_ulonglong),
                    ("ullAvailVirtual", ctypes.c_ulonglong), ("ullAvailExtendedVirtual", ctypes.c_ulonglong)]
    status = MemoryStatus()
    status.dwLength = ctypes.sizeof(MemoryStatus)
    if not ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status)):
        return None
    return round(status.ullAvailPhys / 2 ** 30, 2)


def observe_files(table: dict, context: dict, observations: dict) -> dict:
    """The facts that links change while the chain runs: guest SDKs, .wslconfig, materials, bindings. Reads files only."""
    observations = dict(observations)
    guest = {"sdk": {}, "memory": "not read"}
    evidence = Path(context["workspace"]) / "Multitool.Shared/TestOutput/linux-acceptance"
    for app in table["apps"]:
        label = linux_label(context, app, int(context.get("attempts", {}).get(app["key"], 1)))
        log = evidence / label / "environment.log"
        guest["sdk"][app["key"]] = ((environment_sdk(log.read_text(encoding="utf-8", errors="replace")) or "unreadable")
                                    if log.is_file() else "not prepared")
    config = Path(os.environ.get("USERPROFILE", str(Path.home()))) / ".wslconfig"
    guest["memory"] = wslconfig_memory(config.read_text(encoding="utf-8", errors="replace")) if config.is_file() else "no .wslconfig"
    observations["guest"] = guest
    materials = context.get("materials")
    inventory = Path(materials) / "inventory-provenance.json" if materials else None
    observations["materials"] = file_sha256(inventory) if inventory and inventory.is_file() else "absent"
    observations["bindings"] = {}
    for app in table["apps"]:
        bound = Path(context["delivery_root"]) / app["name"] / table["delivery"]["materials_folder"] / "inventory-provenance.json"
        observations["bindings"][app["key"]] = file_sha256(bound) if bound.is_file() else "absent"
    return observations


def observe(table: dict, context: dict, *, previous: dict | None = None) -> dict:
    """Read every input fact: read-only git in the five trees, file hashes, the exact SDK in each tree."""
    workspace = Path(context["workspace"])
    trees = {"shared": observe_tree(workspace / table["shared"]["folder"], table["shared"], table)}
    for app in table["apps"]:
        trees[app["key"]] = observe_tree(workspace / app["folder"], app, table, app.get("legacy_submodules", []),
                                         context.get("revisions", {}).get(app["key"]))
    canonical = workspace / "Multitool.Shared"
    blobs = {}
    for line in git(canonical, "ls-tree", "-r", "HEAD", "--", *table["tooling"]).decode().splitlines():
        meta, name = line.split("\t", 1)
        blobs[name] = meta.split()[2]
    dirty = [path for _, path in parse_porcelain_z(git(canonical, "status", "--porcelain=v1", "-z", "--untracked-files=all",
                                                       "--", *table["tooling"]))]
    # The rehearsal's own files are identified by their blob ids instead, and the mailbox files are not build tooling.
    compare = [*table["tooling_compare"],
               *(f":(exclude){path}" for path in [*table.get("tooling_own", []), *table.get("tooling_ignore", [])])]
    try:
        differs = subprocess.run(["git", "--no-optional-locks", "-C", str(canonical), "diff", "--quiet", context["shared_commit"],
                                  "HEAD", "--", *compare], capture_output=True, timeout=600, creationflags=NO_WINDOW).returncode
        differs_from_s = {0: False, 1: True}.get(differs)
    except (OSError, subprocess.TimeoutExpired):
        differs_from_s = None
    host = dotnet_host(context)
    sdk_folder = Path(context["dotnet_root"]) / "sdk"
    observations = {
        "trees": trees,
        "tooling": {"head": git(canonical, "rev-parse", "HEAD").decode().strip(), "blobs": blobs, "dirty": sorted(dirty),
                    "differs_from_s": differs_from_s, "compared": compare},
        "sdk_root": {"root": context["dotnet_root"], "host": str(host) if host else None,
                     "sdks": sorted(item.name for item in sdk_folder.iterdir() if item.is_dir()) if sdk_folder.is_dir() else []},
        "sdk": {key: dotnet_version(Path(tree["root"]), context) for key, tree in trees.items()},
        "tools": tool_versions(context), "free_gb": available_memory_gb(),
        "delivery_findings": delivery_findings(context, table), "build_sources_findings": build_sources_findings(context, table)}
    return observe_files(table, context, observations)


def location_findings(root: str, context: dict, table: dict) -> list[str]:
    """Why a folder the rehearsal writes may not be used: inside a repository (by name, or a .git on the way up),
    a network or synced folder, a link on the way, a .nuget folder, not a fixed local disk."""
    delivery = load_sibling("rehearsal_delivery")
    workspace = context["workspace"]
    repositories = [f"{workspace}/Multitool.Shared", *(f"{workspace}/{app['folder']}" for app in table["apps"])]
    return delivery.delivery_root_findings(root, repositories, delivery.synced_folders()) + delivery.disk_findings(root)


def delivery_findings(context: dict, table: dict) -> list[str]:
    return location_findings(context["delivery_root"], context, table)


def build_sources_findings(context: dict, table: dict) -> list[str]:
    """The delivery root's refusal, for the folder the archive builds extract into: MSBuild looks up the folders for
    Directory.Build.props, global.json and NuGet.Config, so no repository may hold it. Empty when no application
    builds its archive."""
    if not any(builds_archive(app) for app in table["apps"]):
        return []
    return location_findings(context.get("build_sources_root") or BUILD_SOURCES_ROOT, context, table)


def folder_listing(path: Path, include: str | None = None, exclude=()) -> list[tuple[str, int, int]]:
    """(relative path, size, mtime) of every file; `exclude` names relative paths, `include` a file-name pattern."""
    if path.is_file():
        info = path.stat()
        return [(path.name, info.st_size, info.st_mtime_ns)]
    if not path.is_dir():
        return []
    entries = []
    for current, folders, files in os.walk(path):
        folders[:] = sorted(folders)
        for name in files:
            full = Path(current) / name
            relative = full.relative_to(path).as_posix()
            if relative in exclude or (include and not fnmatch.fnmatch(name, include)):
                continue
            info = full.stat()
            entries.append((relative, info.st_size, info.st_mtime_ns))
    return entries


def listed_files(folder: Path, manifest: Path) -> list[tuple[str, int, int]]:
    """(relative path, size, mtime) of the files a manifest lists that are in the folder; the build's own outputs
    beside them do not count."""
    document = read_json(manifest, {}) if manifest.is_file() else {}
    entries = []
    for row in document.get("files", []):
        path = folder.joinpath(*row["path"].split("/"))
        if path.is_file():
            info = path.stat()
            entries.append((row["path"], info.st_size, info.st_mtime_ns))
    return entries


def outputs_digest(link: dict, facts: dict | None = None) -> str:
    if not link["outputs"]:
        return ""
    parts = []
    for item in link["outputs"]:
        path = Path(resolved_path(item["path"], facts))
        if item.get("listed_in"):
            parts.append(listing_digest(listed_files(path, Path(resolved_path(item["listed_in"], facts)))))
        else:
            parts.append(listing_digest(folder_listing(path, item.get("include"), item.get("exclude", ()))))
    return "" if not any(parts) else digest_of(parts)


def write_json(path: Path, value) -> None:
    """Replace a JSON file of the run folder whole (temporary file in the same folder, then rename)."""
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    descriptor, temporary = tempfile.mkstemp(prefix=path.name + ".", dir=path.parent)
    try:
        with os.fdopen(descriptor, "w", encoding="utf-8", newline="\n") as stream:
            json.dump(value, stream, indent=2, sort_keys=False)
            stream.write("\n")
        os.replace(temporary, path)
    finally:
        if os.path.exists(temporary):
            os.unlink(temporary)


def write_text(path: Path, text: str) -> None:
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    descriptor, temporary = tempfile.mkstemp(prefix=path.name + ".", dir=path.parent)
    try:
        with os.fdopen(descriptor, "w", encoding="utf-8", newline="\n") as stream:
            stream.write(text)
        os.replace(temporary, path)
    finally:
        if os.path.exists(temporary):
            os.unlink(temporary)


def read_json(path: Path, default=None):
    path = Path(path)
    if not path.is_file():
        return default
    return json.loads(path.read_text(encoding="utf-8-sig"))


def move_aside(target: Path, delivery_root: Path, tag: str) -> Path | None:
    """Move an earlier output into <delivery>/.superseded with the same relative path; never delete, never replace."""
    return load_sibling("rehearsal_delivery").move_aside(target, delivery_root, tag)


def prepare_outputs(link: dict, attempt: int, context: dict) -> list[str]:
    """Before a publish or an export writes its folder: move a non-empty earlier one (and its lists) aside."""
    output = link.get("output")
    if not output:
        return []
    moved = []
    delivery = Path(context["delivery_root"])
    suffixes = ["", ".executables.txt", ".sha256.txt"]
    if link["kind"] == "linux-export":
        suffixes += [".executables.txt.part", ".sha256.txt.part"]
    for suffix in suffixes:
        path = Path(output + suffix)
        aside = move_aside(path, delivery, f"a{attempt}")
        if aside:
            moved.append(str(aside))
    return moved


def superseded_entries(delivery_root: Path) -> list[str]:
    root = Path(delivery_root) / ".superseded"
    if not root.is_dir():
        return []
    return sorted(str(path) for path in root.rglob("*-before-a*") if path.exists())


def warnings_for(link: dict, attempt_dir: Path, facts: dict | None = None) -> dict | None:
    logs = load_sibling("build_log_warnings")
    paths = []
    if link["runner"]:
        paths = [attempt_dir / "msbuild.log"]
    elif link["kind"] == "linux-phase" and link.get("evidence"):
        paths = sorted(path for path in Path(link["evidence"]).glob("*.log")
                       if re.search(r"(build|publish|restore)", path.name))
    paths = [path for path in paths if path.is_file()]
    if not paths:
        return None
    parsed = logs.combine([logs.parse_build_log(logs.read_text(path)) for path in paths])
    root = resolved_path(link["scope_root"], facts) if link.get("scope_root") else link.get("scope_root")
    if link["kind"] == "linux-phase":
        root = logs.guest_root(parsed["events"], link["label"], link["guest_label"]) or f"/{link['label']}/{link['guest_label']}"
    result = logs.report(parsed, root or "", logs.SHARED_PREFIX if link.get("scope_shared", True) else None)
    write_json(attempt_dir / "warnings.json", result)
    return {"events": result["events"], "sites": result["sites"], "scopes": result["scopes"],
            "consistent": result["consistent"], "log_warnings": result["summary"]["warnings"],
            "errors": result["summary"]["errors"], "top": logs.top_rules(result)}


# -------------------------------------------------------------------------------------------- launching

def run_logged(argv: list[str], log: Path, *, cwd, env, timeout_seconds: float, stdout_path: Path | None = None,
               clock=time.monotonic, on_wait=None) -> dict:
    """Start one command with its output in `log` (or `stdout_path`); wait at most timeout_seconds; never end it."""
    log.parent.mkdir(parents=True, exist_ok=True)
    with log.open("ab") as stream:
        stream.write(f"REHEARSAL-LINK: run {shell_line(argv)}\n".encode("utf-8"))
        stream.flush()
        target = stdout_path.open("wb") if stdout_path else stream
        try:
            process = subprocess.Popen(argv, cwd=cwd, env=env, stdin=subprocess.DEVNULL, stdout=target,
                                       stderr=stream, creationflags=NO_WINDOW)
        except OSError as error:
            stream.write(f"REHEARSAL-LINK: could not start: {error}\n".encode("utf-8"))
            return {"exit_code": 127, "timed_out": False}
        finally:
            if stdout_path:
                target.close()
        deadline = clock() + timeout_seconds
        while True:
            remaining = deadline - clock()
            if remaining <= 0:
                stream.write(f"REHEARSAL-LINK: over the time limit; process {process.pid} left running\n".encode("utf-8"))
                return {"exit_code": None, "timed_out": True, "pid": process.pid}
            try:
                code = process.wait(timeout=min(15.0, remaining))
                return {"exit_code": code, "timed_out": False}
            except subprocess.TimeoutExpired:
                if on_wait:
                    on_wait()


def launch_link(link: dict, spec: dict, spec_path: Path, attempt_dir: Path, context: dict) -> dict:
    """Run one link: a gated link through Invoke-RehearsalLink.ps1, any other one command by command."""
    console = attempt_dir / "console.log"
    env = child_environment(context)
    limit = link["timeout_minutes"] * 60.0
    started = time.monotonic()
    lowest = [available_memory_gb()]

    def sample():
        free = available_memory_gb()
        if free is not None and (lowest[0] is None or free < lowest[0]):
            lowest[0] = free
    if link["gate"]:
        argv = [context["tools"]["pwsh"], "-NoProfile", "-NonInteractive", "-File", str(HERE / LINK_SCRIPT),
                "-SpecPath", str(spec_path)]
        result = run_logged(argv, console, cwd=spec["cwd"], env=env, timeout_seconds=limit, on_wait=sample)
    else:
        result = {"exit_code": 0, "timed_out": False}
        for command in spec["commands"]:
            remaining = limit - (time.monotonic() - started)
            stdout = Path(command["stdout"]) if command.get("stdout") else None
            result = run_logged(command["argv"], console, cwd=command["cwd"], env=env, timeout_seconds=max(remaining, 0.0),
                                stdout_path=stdout, on_wait=sample)
            if result["timed_out"] or result["exit_code"] != 0:
                break
    result["min_free_gb"] = lowest[0]
    return result


# ---------------------------------------------------------------------------------------------- the run

def build_session_id(value: str | None) -> str:
    """Refuse permanent identity errors before a build request enters the retry queue."""
    token = (value or "").strip()
    origin = "--session-id"
    if not token:
        origin = "MULTITOOL_BUILD_SESSION_ID"
        token = os.environ.get(origin, "").strip()
    if not token:
        return ""  # The PowerShell gate resolves an ambient CODEX_THREAD_ID or admits anonymously.
    if token.startswith("(") and token.endswith(")"):
        token = token[1:-1]
    try:
        session = UUID(token)
    except ValueError:
        session = None
    if not session or not session.int or token.lower() not in (session.hex, str(session), "{" + str(session) + "}"):
        raise SystemExit(f"{origin} must be a nonempty root-thread GUID.")
    return str(session)


def make_context(arguments, table: dict, stored: dict | None) -> dict:
    """The parameters of one rehearsal; a run folder keeps its Shared commit, SDK, delivery root and date."""
    def normal(path: str) -> str:
        return str(path).replace("\\", "/").rstrip("/")
    sources = getattr(arguments, "build_sources_root", "") or BUILD_SOURCES_ROOT
    for name in ("run_root", "delivery_root", "dotnet_root", "workspace", "build_sources_root"):
        value = sources if name == "build_sources_root" else getattr(arguments, name)
        if not re.match(r"^[A-Za-z]:/", normal(value)) and not normal(value).startswith("/"):
            raise SystemExit(f"--{name.replace('_', '-')} must be an absolute path: {value}")
    if not COMMIT.match(arguments.shared_commit):
        raise SystemExit("--shared-commit must be a full 40-character commit id.")
    if not SDK_VERSION.match(arguments.sdk_version):
        raise SystemExit(f"--sdk-version is not an SDK version: {arguments.sdk_version}")
    if bool(arguments.relink_materials) != bool(arguments.inventory_sha256):
        raise SystemExit("--relink-materials and --inventory-sha256 go together.")
    if arguments.inventory_sha256 and not re.fullmatch(r"[0-9a-f]{64}", arguments.inventory_sha256):
        raise SystemExit("--inventory-sha256 must be 64 lower-case hex digits.")
    revisions = {}
    for item in getattr(arguments, "revision", None) or []:
        key, _, commit = item.partition("=")
        app = next((row for row in table["apps"] if row["key"] == key), None)
        if app is None or not builds_archive(app):
            raise SystemExit(f"--revision {item}: only an application marked windows_source builds a revision "
                             f"({', '.join(row['key'] for row in table['apps'] if builds_archive(row)) or 'none'})")
        if not COMMIT.match(commit):
            raise SystemExit(f"--revision {item}: the commit must be a full 40-character commit id")
        if key in revisions:
            raise SystemExit(f"--revision {key} was given twice")
        revisions[key] = commit
    run_root = normal(arguments.run_root)
    check_log_folder(run_root)
    context = {"workspace": normal(arguments.workspace), "run_root": run_root, "delivery_root": normal(arguments.delivery_root),
               "build_sources_root": normal(sources), "shared_commit": arguments.shared_commit, "sdk_version": arguments.sdk_version,
               "dotnet_root": normal(arguments.dotnet_root), "distribution": arguments.distribution or "",
               "user": arguments.user or "", "session_id": build_session_id(arguments.session_id),
               "materials": normal(arguments.relink_materials) if arguments.relink_materials else "",
               "inventory_sha256": arguments.inventory_sha256 or "", "revisions": revisions,
               "date": arguments.date or datetime.now().strftime("%Y%m%d"),
               "toolchain_basis": table.get("toolchain", {}).get("basis", ""),
               "tools": {"python": Path(sys.executable).as_posix(), "pwsh": (shutil.which("pwsh") or "pwsh").replace("\\", "/"),
                         "wsl": (shutil.which("wsl") or "wsl").replace("\\", "/")}}
    if stored:
        for name in ("workspace", "delivery_root", "shared_commit", "sdk_version", "dotnet_root"):
            if normal(stored.get(name, "")) != normal(context[name]):
                raise SystemExit(f"This run folder belongs to {name} {stored.get(name)}; use a new run folder for {context[name]}.")
        if stored.get("revisions", {}) != revisions:
            raise SystemExit(f"This run folder belongs to the revisions {stored.get('revisions', {})}; use a new run folder "
                             f"for {revisions}.")
        context["date"] = stored.get("date", context["date"])
        # Earlier runs already refer to the original labels in their archive and guest receipts.
        context["linux_namespace"] = stored.get("linux_namespace", "")
    else:
        # The global Linux acceptance directory also holds other runs made on the same day.
        context["linux_namespace"] = digest_of(os.path.normcase(os.path.normpath(run_root)))[:16]
    if not re.fullmatch(r"\d{8}", context["date"]):
        raise SystemExit(f"--date must be YYYYMMDD: {context['date']}")
    context["run_id"] = f"reh-{context['date']}-{Path(run_root).name}"
    return context


def plan_text(table: dict, context: dict, links: list[dict], state: dict, facts: dict | None, selected: set) -> str:
    """Every link in order with its command lines, working folder, gate, limit and outputs. Starts nothing."""
    defaults = table["defaults"]
    run = context["run_root"]
    busy = defaults["busy"].strip("^$()").replace(".*", "").split("|")
    environment = sdk_environment(context)
    facts = derived_facts(facts) if facts else facts
    archived = [app["key"] for app in table["apps"] if builds_archive(app)]
    lines = [f"Chain rehearsal plan, {context['run_id']} (nothing was started; nothing was written)", "",
             f"Shared commit S     {context['shared_commit']}",
             f"Run folder          {run}",
             f"Delivery folder     {context['delivery_root']}",
             f"Build sources       {context.get('build_sources_root') or BUILD_SOURCES_ROOT}"
             + (f" ({', '.join(archived)}: the Windows links build the committed archive extracted there, not the live "
                "checkout)" if archived else " (unused: every application builds its checkout)"),
             *([f"Revisions           " + "; ".join(f"{key} builds {commit}, not HEAD, on Windows and Linux"
                                                   for key, commit in sorted(context["revisions"].items()))]
               if context.get("revisions") else []),
             f"SDK                 exact {context['sdk_version']} from {context['dotnet_root']}",
             f"Child environment   DOTNET_ROOT={environment['DOTNET_ROOT']}; DOTNET_MULTILEVEL_LOOKUP=0; "
             f"PATH={environment['PATH_PREPEND']};<inherited PATH>"
             + (f"; MULTITOOL_BUILD_SESSION_ID={context['session_id']}" if context.get("session_id") else ""),
             f"Linux guest         {context.get('distribution') or '(not given)'} as {context.get('user') or '(not given)'}",
             f"Relink materials    {context.get('materials') or '(not given)'}",
             f"Tools               python {context['tools']['python']}; pwsh {context['tools']['pwsh']}; wsl {context['tools']['wsl']}",
             f"Basis of the SDK    {context.get('toolchain_basis', '')}", ""]
    records = {key: dict(value) for key, value in state.get("records", {}).items()}
    decisions = {}
    for link in links:
        if link["id"] not in selected:
            decisions[link["id"]] = ("not selected", "")
            continue
        try:
            action, reason = decide(link, records, with_result_facts(records, facts or {}), True)
        except KeyError:
            action, reason = "run", "decided at the run: the input facts are read when the run starts"
        decisions[link["id"]] = (action, reason)
        if action == "blocked":
            records[link["id"]] = {"status": "not run"}
        elif action == "run":
            records[link["id"]] = {"status": "pass", "fingerprint": "assumed for the plan", "facts": {}, "outputs": ""}
    groups: dict[str, list[int]] = {}
    total = [0, 0]
    for number, link in enumerate(links, 1):
        record = state.get("records", {}).get(link["id"])
        folder = Path(run) / "links" / link["id"]
        existing = [int(item.name[1:]) for item in folder.glob("a*") if item.name[1:].isdigit()] if folder.is_dir() else []
        attempt = attempt_number(record, existing)
        attempt_dir = f"{run}/links/{link['id']}/a{attempt}"
        mapping = {"attempt": attempt_dir, "attempt_n": attempt, **context["tools"]}

        def shown(value: str) -> str:
            def replace(match: re.Match) -> str:
                name = match.group(1)
                if name in mapping:
                    return str(mapping[name])
                fact = name[5:]
                return str((facts or {}).get(fact) or f"<{fact} as read when the run starts>")
            return PLACEHOLDER.sub(replace, value)

        def shown_value(value):
            if isinstance(value, dict):
                return {key: shown_value(item) for key, item in value.items()}
            if isinstance(value, list):
                return [shown_value(item) for item in value]
            return shown(value) if isinstance(value, str) else value
        lo, hi = link["minutes"]
        total[0], total[1] = total[0] + lo, total[1] + hi
        group = ("preflight" if link["id"] == "preflight" else "Linux archives" if link["kind"] == "linux-archive"
                 else "Windows" if link["kind"] in ("windows-source", "restore", "build", "smoke-cli")
                 or link["kind"].startswith("publish-")
                 else "Linux" if link["kind"].startswith("linux-") else "delivery")
        groups.setdefault(group, [0, 0])
        groups[group][0] += lo
        groups[group][1] += hi
        lines.append(f"{number:2}. {link['id']}" + ("   [decides row 2]" if link["row2"] else ""))
        lines.append(f"    needs    {', '.join(link['depends']) or 'nothing'}")
        if link["gate"]:
            second = ("the runner (build.ps1) takes an additional slot, admission within "
                      f"{defaults['admission_minutes']} min" if link["runner"] else
                      "the link's child holds an additional slot while its commands run" if link["hold_slot"] else
                      "run-linux-acceptance.ps1 takes an additional slot (module defaults) for the guest phase"
                      if link["kind"] == "linux-phase" else
                      "no additional slot is taken (the dry runs after the extraction take no lock)" if link["kind"] == "windows-source"
                      else "no additional slot is taken (the preflight's dry runs take no lock)")
            lines.append(f"    gate     Invoke-RehearsalLink.ps1: no running {', '.join(busy)}; one build slot for the chain "
                         f"keyed by the run folder, admitted within {defaults['gate_timeout_seconds']} s at "
                         f"{link['min_free_gb']} GiB free physical memory and {link['min_commit_gb']} GiB commit headroom; "
                         f"one additional slot available; look again; then {second}")
        else:
            lines.append("    gate     none: no build slot and no memory floor (git, Python and file work only)")
        lines.append(f"    limit    {link['timeout_minutes']} min wall clock; estimate {lo} to {hi} min")
        lines.append(f"    folder   {shown(link['cwd'])}")
        step = 0
        if link["runner"]:
            step += 1
            parameters = shown_value(link["runner"]["parameters"])
            lines.append(f"    {step}.       pwsh: {pwsh_invocation(shown(link['runner']['wrapper']), parameters)}")
            lines.append(f"             dotnet {' '.join(shown_value(link['runner']['dotnet']))}")
        for command in link["commands"]:
            step += 1
            text = shell_line([shown(part) for part in command["argv"]])
            if command.get("stdout"):
                text += f"  > {shown(command['stdout'])}"
            lines.append(f"    {step}.       {text}")
        if link["runner"] or link["gate"]:
            lines.append(f"    logs     {attempt_dir}/console.log" + (", msbuild.log, warnings.log" if link["runner"] else ""))
        else:
            lines.append(f"    logs     {attempt_dir}/console.log")
        outputs = [shown(item["path"]) + (f" (files {item['include']})" if item.get("include") else "")
                   + (f" (not counting {', '.join(item['exclude'])})" if item.get("exclude") else "")
                   + (f" (the files {shown(item['listed_in'])} lists)" if item.get("listed_in") else "") for item in link["outputs"]]
        lines.append(f"    outputs  {'; '.join(outputs) if outputs else 'none kept as outputs (evidence in the attempt folder)'}")
        action, reason = decisions[link["id"]]
        lines.append(f"    would    {action}" + (f": {reason}" if reason else ""))
        lines.append("")
    running = [link for link in links if decisions[link["id"]][0] == "run"]
    lines.append(f"{len(links)} links. Estimates: {total[0]} to {total[1]} minutes of machine time "
                 f"({total[0] / 60:.1f} to {total[1] / 60:.1f} hours), never two links at once.")
    lines.append("By stage: " + "; ".join(f"{name} {low} to {high}" for name, (low, high) in groups.items()) + ".")
    lines.append(f"This run would start {len(running)} links ({sum(l['minutes'][0] for l in running)} to "
                 f"{sum(l['minutes'][1] for l in running)} minutes); "
                 f"{sum(1 for v in decisions.values() if v[0] == 'blocked')} are not run as things stand "
                 f"({', '.join(sorted({v[1] for v in decisions.values() if v[0] == 'blocked'})) or 'none'}).")
    return "\n".join(lines) + "\n"


class RunLock:
    """One driver per run folder: an OS file lock, released when the process ends (nothing to delete)."""

    def __init__(self, path: Path):
        self.path, self.stream = path, None

    def __enter__(self):
        self.stream = self.path.open("a+b")
        try:
            if os.name == "nt":
                import msvcrt
                self.stream.seek(0)
                msvcrt.locking(self.stream.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(self.stream.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            self.stream.close()
            raise SystemExit(f"Another driver holds this run folder ({self.path}).")
        return self

    def __exit__(self, *exc):
        try:
            if os.name == "nt":
                import msvcrt
                self.stream.seek(0)
                msvcrt.locking(self.stream.fileno(), msvcrt.LK_UNLCK, 1)
        finally:
            self.stream.close()


def used_labels(table: dict, context: dict, attempts: dict) -> list[str]:
    labels = []
    for app in table["apps"]:
        for attempt in range(1, int(attempts.get(app["key"], 1))):
            labels.append(linux_label(context, app, attempt))
    return labels


def write_record(table, context, links, state, observations, stop, left_running) -> str:
    context = {**context, "now": datetime.now(timezone.utc).isoformat(timespec="seconds")}
    run, delivery = Path(context["run_root"]), Path(context["delivery_root"])
    extra = {"left_running": left_running, "superseded": superseded_entries(delivery),
             "used_labels": used_labels(table, context, state.get("attempts", {}))}
    document = record_document(links, state["records"], observations, context, stop, extra)
    markdown = record_markdown(links, state["records"], observations, context, stop, extra)
    write_json(run / "rehearsal-result.json", document)
    write_text(run / "rehearsal-result.md", markdown)
    if delivery.is_dir():
        write_json(delivery / "REHEARSAL-RESULT.json", document)
        write_text(delivery / "REHEARSAL-RESULT.md", markdown)
        write_text(delivery / "README.md", delivery_readme(context, table))
    return document["verdict"]


def select_shared_archive_inputs(table: dict, context: dict) -> dict:
    """Select conditional source inputs from the pinned Git tree, without inspecting working-tree files."""
    root = Path(context["workspace"]) / table["shared"]["folder"]
    selected = copy.deepcopy(table)
    for app in selected["apps"]:
        conditional = app.get("shared_include_if_present")
        if not conditional:
            continue
        target = conditional["target"]
        present = git(root, "ls-tree", "--name-only", context["shared_commit"], "--", target)
        if present:
            conditional["active"] = True
    return selected


def run_chain(arguments, *, table: dict | None = None, observe_fn=None, launch_fn=None, sleep=time.sleep,
              clock=time.monotonic, out=print) -> int:
    """The driver. observe_fn, launch_fn, sleep and clock are replaced by the unit tests."""
    read_committed_inputs = table is None
    table = table or load_table()
    run = Path(arguments.run_root)
    stored = read_json(run / "context.json") if run.is_dir() else None
    context = make_context(arguments, table, stored)
    if read_committed_inputs:
        try:
            selected_table = select_shared_archive_inputs(table, context)
        except (OSError, subprocess.SubprocessError) as error:
            out(f"PREFLIGHT: cannot read the Shared source archive inputs at {context['shared_commit']}: {error}")
            return EXIT["preflight"]
        if selected_table != table:
            context["effective_table"] = f"{context['run_root']}/source-table.json"
            table = selected_table
    state = read_json(run / "state.json", {"schema": 1, "records": {}, "attempts": {}}) if run.is_dir() else \
        {"schema": 1, "records": {}, "attempts": {}}
    context["attempts"] = state.get("attempts", {})
    links = compose_links(table, context, state["attempts"])
    only = [item for item in (arguments.only or "").split(",") if item]
    selected = select_links(links, only, arguments.start or None, arguments.through or None)
    if arguments.plan:
        out(plan_text(table, context, links, state, read_json(run / "facts.json") if run.is_dir() else None,
                      selected).rstrip("\n"))
        return 0
    delivery = Path(context["delivery_root"])
    refused = [("DELIVERY ROOT", item) for item in delivery_findings(context, table)] +         [("BUILD SOURCES ROOT", item) for item in build_sources_findings(context, table)] if observe_fn is None else []
    if refused:
        for which, finding in refused:
            out(f"{which} REFUSED: {finding}")
        return EXIT["preflight"]
    run.mkdir(parents=True, exist_ok=True)
    (run / "gate").mkdir(exist_ok=True)
    delivery.mkdir(parents=True, exist_ok=True)
    observe_fn = observe_fn or (lambda t, c, previous: observe(t, c, previous=previous))
    launch_fn = launch_fn or launch_link
    with RunLock(run / "driver.lock"):
        if context.get("effective_table"):
            write_json(Path(context["effective_table"]), table)
        write_json(run / "context.json", {key: value for key, value in context.items() if key != "attempts"})
        out(f"{context['run_id']}: reading the input facts (read-only git, file hashes, dotnet --version with "
            f"{context['dotnet_root']}) ...")
        observations = observe_fn(table, context, read_json(run / "observations.json"))
        write_json(run / "observations.json", observations)
        facts = facts_from_observations(observations, context)
        write_json(run / "facts.json", facts)
        present = {}
        for link in links:
            record = state["records"].get(link["id"])
            if record and record.get("status") == "pass":
                present[link["id"]] = outputs_digest(link, facts) == record.get("outputs", "")
        after, stop, code, failed, left_running = None, "end of chain", EXIT["pass"], False, []
        wait_until = clock() + float(arguments.wait_minutes or 0) * 60.0
        interval = table["defaults"]["wait_interval_seconds"]
        number = {link["id"]: index for index, link in enumerate(links, 1)}
        while True:
            records, link, reason = next_step(links, state["records"], facts, after=after, selected=selected,
                                              outputs_present=present)
            state["records"] = records
            write_json(run / "state.json", state)
            if link is None:
                break
            folder = run / "links" / link["id"]
            existing = [int(item.name[1:]) for item in folder.glob("a*") if item.name[1:].isdigit()] if folder.is_dir() else []
            attempt = attempt_number(records.get(link["id"]), existing)
            attempt_dir = folder / f"a{attempt}"
            attempt_dir.mkdir(parents=True, exist_ok=True)
            current = with_result_facts(records, facts)
            spec = link_spec(link, attempt_dir=attempt_dir.as_posix(), attempt=attempt, tools=context["tools"], facts=current,
                             context=context, table=table)
            write_json(attempt_dir / "spec.json", spec)
            moved = prepare_outputs(link, attempt, context)
            refusals = 0
            while True:
                started = datetime.now(timezone.utc).isoformat(timespec="seconds")
                began = clock()
                result = launch_fn(link, spec, attempt_dir / "spec.json", attempt_dir, context)
                console_path = attempt_dir / "console.log"
                console = console_path.read_bytes().decode("utf-8", errors="replace") if console_path.is_file() else ""
                outcome, why = classify(link, exit_code=result.get("exit_code"), timed_out=bool(result.get("timed_out")),
                                        console=console)
                if outcome == "refused" and clock() + interval <= wait_until:
                    refusals += 1
                    if console_path.is_file():
                        os.replace(console_path, attempt_dir / f"console.refused-{refusals}.log")
                    out(f"[{number[link['id']]:2}/{len(links)}] {link['id']}: refused ({why}); the gate is tried again in {interval} s")
                    sleep(interval)
                    continue
                break
            minutes = round((clock() - began) / 60.0, 1)
            details = {"attempt": attempt, "started": started, "ended": datetime.now(timezone.utc).isoformat(timespec="seconds"),
                       "minutes": minutes, "exit_code": result.get("exit_code"), "attempt_dir": attempt_dir.as_posix(),
                       "dotnet": dotnet_lines(console), "min_free_gb": result.get("min_free_gb"), "moved_aside": moved}
            if link.get("label"):
                details["label"] = link["label"]
            if outcome in ("pass", "fail"):
                details["warnings"] = warnings_for(link, attempt_dir, current)
                details["outputs"] = outputs_digest(link, current) if outcome == "pass" else ""
            if outcome == "timeout":
                left_running.append(f"{link['id']}: process {result.get('pid')} started {started}, limit {link['timeout_minutes']} min")
            records, attempts = apply_outcome(link, records, current, outcome, reason=why if outcome != "pass" else reason,
                                              details=details if outcome != "refused" else {}, attempts=state["attempts"])
            state["records"], state["attempts"] = records, attempts
            write_json(run / "state.json", state)
            # Links change some facts as they run (the guest's environment.log, the binding): read those files again.
            observations = observe_files(table, {**context, "attempts": attempts}, observations)
            write_json(run / "observations.json", observations)
            facts = facts_from_observations(observations, context)
            write_json(run / "facts.json", facts)
            warnings = (details.get("warnings") or {}).get("events")
            out(f"[{number[link['id']]:2}/{len(links)}] {link['id']}: {status_of(link, records)}"
                + (f" ({why})" if outcome != "pass" else "") + f", {minutes} min"
                + (f", {warnings:,} warnings" if warnings else "") + f"; log {attempt_dir.as_posix()}/console.log")
            write_record(table, context, links, state, observations, "running", left_running)
            if outcome == "refused":
                stop, code = f"stopped at {link['id']}: refused ({why})", refusal_exit(why)
                break
            if outcome == "timeout":
                stop, code = f"stopped at {link['id']}: over its time limit", EXIT["timeout"]
                break
            if link["id"] == "preflight" and outcome != "pass":
                stop, code = "stopped: the preflight failed", EXIT["preflight"]
                break
            failed = failed or outcome == "fail"
            after = link["id"]
        if code == EXIT["pass"] and failed:
            code = EXIT["fail"]
        verdict = write_record(table, context, links, state, observations, stop, left_running)
        for link in links:
            entry = state["records"].get(link["id"], {})
            if link["id"] in selected and entry.get("status") == "not run" and entry.get("reason"):
                out(f"     {link['id']}: not run ({entry['reason']})")
        out(f"{stop}. {verdict}")
        out(f"Record: {run.as_posix()}/rehearsal-result.md")
    return code


# ------------------------------------------------------------------------------------ link subcommands

def run_dry_runs(links: list[dict], context: dict, table: dict, attempt: Path, facts: dict | None = None) -> dict:
    """Each runner link's -DryRun (no lock, no SDK) against its composed dotnet arguments: {link id: '' or the
    difference}. The facts fill in a build folder named after HEAD."""
    env = child_environment(context)
    differences = {}
    for link in links:
        folder = f"{attempt.as_posix()}/dryrun/{link['id']}"
        spec_path = attempt / "dryrun" / f"{link['id']}.json"
        write_json(spec_path, dry_run_spec(link, folder, facts))
        log = attempt / "dryrun" / f"{link['id']}.log"
        result = run_logged([context["tools"]["pwsh"], "-NoProfile", "-NonInteractive", "-File", str(HERE / LINK_SCRIPT),
                             "-SpecPath", str(spec_path), "-Child"], log, cwd=str(attempt), env=env,
                            timeout_seconds=table["defaults"]["dry_run_timeout_seconds"])
        printed = dry_run_arguments(log.read_text(encoding="utf-8", errors="replace")) if log.is_file() else None
        difference = compare_dry_run(expected_dotnet(link, folder, facts), printed)
        if result["timed_out"]:
            difference = "the dry run did not end in time (left running)"
        elif result["exit_code"] != 0 and not difference:
            difference = f"the dry run ended with exit {result['exit_code']}"
        differences[link["id"]] = difference
    return differences


def command_check_dry_runs(arguments) -> int:
    """The windows-source link, after the extraction: the dry runs the preflight leaves to it, in the build folder."""
    context = read_json(Path(arguments.context))
    table = load_table(Path(arguments.table)) if arguments.table else load_table()
    run = Path(context["run_root"])
    state = read_json(run / "state.json", {"records": {}, "attempts": {}})
    context["attempts"] = state.get("attempts", {})
    links = compose_links(table, context, state.get("attempts", {}))
    facts = facts_from_observations(read_json(run / "observations.json"), context)
    chosen = [link for link in links if link["runner"] and link.get("source_link") == f"{arguments.app}.windows-source"]
    if not chosen:
        print(f"DRY RUN: no runner link of {arguments.app} builds an extracted folder", file=sys.stderr)
        return 1
    differences = run_dry_runs(chosen, context, table, Path(arguments.attempt), facts)
    write_json(Path(arguments.attempt) / "dry-runs.json", differences)
    for link_id, difference in differences.items():
        print(f"DRY RUN: {link_id}: " + (f"differs: {difference}" if difference else "the runner prints the composed arguments"))
    return 1 if any(differences.values()) else 0


def command_preflight(arguments) -> int:
    """The preflight link: every dry run, the toolchain, the pins and the delivery root against what one rehearsal needs."""
    context = read_json(Path(arguments.context))
    table = load_table(Path(arguments.table)) if arguments.table else load_table()
    run = Path(context["run_root"])
    state = read_json(run / "state.json", {"records": {}, "attempts": {}})
    context["attempts"] = state.get("attempts", {})
    links = compose_links(table, context, state.get("attempts", {}))
    observations = read_json(run / "observations.json")
    attempt = Path(arguments.attempt)
    # A link that builds an extracted archive has no folder yet: its dry run is in its <key>.windows-source link.
    later = [link["id"] for link in links if link["runner"] and link.get("source_link")]
    differences = run_dry_runs([link for link in links if link["runner"] and not link.get("source_link")], context, table,
                               attempt)
    findings = preflight_findings(observations, context, differences)
    notes = lock_notes(observations) + external_input_notes(table, context)
    if later:
        print("Dry runs after the extraction of the build folder (in the windows-source links): " + ", ".join(later) + ".")
    write_json(attempt / "preflight.json", {"findings": findings, "notes": notes, "dry_runs": differences,
                                            "observations": observations})
    for finding in findings:
        print(f"PREFLIGHT: {finding}")
    for note in notes:
        print(f"PREFLIGHT NOTE: {note}")
    dirty = {key: len(tree["dirty_inputs"]) for key, tree in observations["trees"].items() if tree["dirty_inputs"]}
    if dirty:
        print("Recorded, not a stop: uncommitted build inputs " + ", ".join(f"{key} {count}" for key, count in sorted(dirty.items()))
              + ". Row 2 stays open.")
    print(f"PREFLIGHT: {len(differences)} dry runs compared; " + ("pass" if not findings else f"{len(findings)} finding(s)"))
    return 0 if not findings else 1


def command_check_locks(arguments) -> int:
    if arguments.manifest:
        manifest = read_json(Path(arguments.manifest))
        findings = manifest_lock_findings(Path(arguments.root), manifest) if manifest else [f"no manifest: {arguments.manifest}"]
        for finding in findings:
            print(f"LOCKS: {finding}", file=sys.stderr)
        if findings:
            print("Lock files changed during the link (or the build folder's manifest lists none).", file=sys.stderr)
            return 1
        print("Lock files unchanged: each is the committed blob the build folder's manifest records.")
        return 0
    current = digest_of(lock_files(Path(arguments.root)))
    if current != arguments.expected:
        print("Lock files changed during the link.", file=sys.stderr)
        return 1
    print("Lock files unchanged.")
    return 0


def command_check_archive(arguments) -> int:
    app = None
    if arguments.table and arguments.app:
        app = next((row for row in load_table(Path(arguments.table))["apps"] if row["key"] == arguments.app), None)
        if app is None:
            print(f"ARCHIVE: the table has no application {arguments.app}", file=sys.stderr)
            return 1
    findings = linux_archive_findings(read_json(Path(arguments.manifest), {}), arguments.label, arguments.head, arguments.shared,
                                      app)
    for finding in findings:
        print(f"ARCHIVE: {finding}", file=sys.stderr)
    return 1 if findings else 0


def command_check_guest(arguments) -> int:
    path = Path(arguments.environment)
    version = environment_sdk(path.read_text(encoding="utf-8", errors="replace")) if path.is_file() else None
    print(f"Guest SDK: {version or 'not found in ' + str(path)}; required {arguments.expected_sdk}.")
    return 0 if version == arguments.expected_sdk else 1


def command_check_phase(arguments) -> int:
    evidence = Path(arguments.evidence)
    missing = [name for name in (f"source-only-{arguments.phase}-final.json", arguments.summary) if not (evidence / name).is_file()]
    if not missing and arguments.nmt_records:
        summary = json.loads((evidence / arguments.summary).read_bytes())
        if summary.get("OriginalRecordsChecked") is not True:
            missing.append("original Neversoft Records check")
    for name in missing:
        print(f"PHASE: missing evidence {name}", file=sys.stderr)
    return 1 if missing else 0


def command_check_json(arguments) -> int:
    path = Path(arguments.path)
    try:
        json.loads(path.read_bytes().decode("utf-8-sig"))
    except (OSError, ValueError) as error:
        print(f"Not a JSON document: {path} ({error})", file=sys.stderr)
        return 1
    print(f"JSON parses: {path}")
    return 0


def driver_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--run-root", required=True, help="The run folder (no space, semicolon or quote), e.g. "
                        "C:/dev/Multitool/Multitool.Shared/TestOutput/rehearsal-20261201/run-01")
    parser.add_argument("--delivery-root", required=True, help="The delivery folder, outside every repository.")
    parser.add_argument("--build-sources-root", default=BUILD_SOURCES_ROOT,
                        help="Where an application marked windows_source has its committed archive extracted for its "
                             "Windows links, outside every repository (refused like --delivery-root).")
    parser.add_argument("--shared-commit", required=True, help="S: the one Shared commit every application pins.")
    parser.add_argument("--sdk-version", required=True, help="The exact SDK every tree must select, e.g. 10.0.401.")
    parser.add_argument("--dotnet-root", required=True, help="The folder of that SDK, e.g. C:/dev/tools/dotnet10.0.401.")
    parser.add_argument("--workspace", default="C:/dev/Multitool")
    parser.add_argument("--distribution", default="", help="WSL distribution for the Linux links.")
    parser.add_argument("--user", default="", help="WSL user for the Linux links.")
    parser.add_argument("--session-id", default="", help="Root-thread GUID for the build admission queue (MULTITOOL_BUILD_SESSION_ID).")
    parser.add_argument("--relink-materials", default="", help="Folder of the native image material set.")
    parser.add_argument("--inventory-sha256", default="", help="Trusted SHA-256 of that set's inventory-provenance.json.")
    parser.add_argument("--revision", action="append", default=[], metavar="KEY=COMMIT",
                        help="An application marked windows_source builds this full commit id of its repository instead "
                             "of HEAD, on Windows and Linux; nothing is checked out.")
    parser.add_argument("--only", default="", help="Comma-separated link ids or prefixes ending in '.', e.g. nmt.")
    parser.add_argument("--from", dest="start", default="")
    parser.add_argument("--through", default="")
    parser.add_argument("--wait-minutes", type=float, default=0, help="Try a refused gate again every 30 s for this long.")
    parser.add_argument("--date", default="", help="YYYYMMDD for the Linux labels; a run folder keeps its first date.")
    parser.add_argument("--plan", action="store_true", help="Print every link, its commands, gate and outputs; start nothing.")
    return parser


def main(argv: list[str] | None = None) -> int:
    argv = sys.argv[1:] if argv is None else argv
    subcommands = {"preflight", "check-locks", "check-archive", "check-guest", "check-phase", "check-json", "check-dry-runs"}
    if not argv or argv[0] not in subcommands:
        arguments = driver_parser().parse_args(argv)
        try:
            return run_chain(arguments)
        except SystemExit as error:
            if isinstance(error.code, str):  # a refused parameter or run folder: nothing was started
                print(f"REFUSED: {error.code}", file=sys.stderr)
                return EXIT["preflight"]
            raise
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    commands = parser.add_subparsers(dest="command", required=True)
    sub = commands.add_parser("preflight")
    sub.add_argument("--context", required=True)
    sub.add_argument("--attempt", required=True)
    sub.add_argument("--table")
    sub.set_defaults(function=command_preflight)
    sub = commands.add_parser("check-locks")
    sub.add_argument("--root", required=True)
    against = sub.add_mutually_exclusive_group(required=True)
    against.add_argument("--expected", help="Digest of the checkout's tracked lock files when the run started.")
    against.add_argument("--manifest", help="The manifest of a build folder extracted from the committed archive.")
    sub.set_defaults(function=command_check_locks)
    sub = commands.add_parser("check-dry-runs")
    sub.add_argument("--context", required=True)
    sub.add_argument("--app", required=True)
    sub.add_argument("--attempt", required=True)
    sub.add_argument("--table")
    sub.set_defaults(function=command_check_dry_runs)
    sub = commands.add_parser("check-archive")
    for name in ("--manifest", "--label", "--head", "--shared"):
        sub.add_argument(name, required=True)
    sub.add_argument("--table")
    sub.add_argument("--app")
    sub.set_defaults(function=command_check_archive)
    sub = commands.add_parser("check-guest")
    sub.add_argument("--environment", required=True)
    sub.add_argument("--expected-sdk", required=True)
    sub.set_defaults(function=command_check_guest)
    sub = commands.add_parser("check-phase")
    for name in ("--evidence", "--phase", "--summary"):
        sub.add_argument(name, required=True)
    sub.add_argument("--nmt-records", action="store_true")
    sub.set_defaults(function=command_check_phase)
    sub = commands.add_parser("check-json")
    sub.add_argument("--path", required=True)
    sub.set_defaults(function=command_check_json)
    arguments = parser.parse_args(argv)
    return arguments.function(arguments)


if __name__ == "__main__":
    sys.exit(main())
