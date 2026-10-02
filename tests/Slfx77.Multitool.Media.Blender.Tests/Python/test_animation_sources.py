# SPDX-License-Identifier: 0BSD
"""Exercise v12 source metadata retention through production importer functions without launching Blender."""

import ast
import copy
import json
from pathlib import Path
import re
import types
import unittest

from test_numeric_animation import Owner, Package, channel, clip, load_module, manifest


def load_sources_module():
    """Extend the established fake Blender harness with actual JSON parsing and scene metadata persistence."""
    module, actions = load_module()
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    names = {"RawJson", "AnimationMetadataJson", "_parse_manifest_text", "_json", "_json_write", "_set_prop", "_is_number_list",
             "_apply_document_metadata", "_native_owners"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names]
    module.update(json=json, re=re, _RAW_MEMBERS=frozenset(("payload", "extras", "details")),
                  _FAST_MEMBERS=frozenset(("fidelity",)), _WHITESPACE=re.compile(r"[ \t\n\r]*"))
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), module)
    scene = Owner()
    scene.render = types.SimpleNamespace()
    scene.frames = []
    scene.frame_set = scene.frames.append
    module["bpy"].context.scene = scene
    return module, actions


def source_manifest(package=None):
    """Keep three duplicate-name originals while only sources one and two have executable numeric channels."""
    if package is None:
        return {"packageVersion": 12, "evaluationVersion": 2, "animationCount": 1,
                "animationSources": [{"sourceIndex": 0, "name": "same", "outputAnimationIndex": None,
                                      "metadata": {"events": [{"text": "retained\r\n", "timeBits": -2147483648}]}}]}
    outputs = [clip(1, [channel(package)]), clip(2, [channel(package, node=1)])]
    result = manifest(outputs)
    result.update(packageVersion=12, evaluationVersion=4)
    sources = [{"sourceIndex": 0, "name": "same", "metadata": {"events": [{"text": "retained\r\n"}]}}]
    for index, output in enumerate(outputs):
        output["metadata"]["bits"] = [-2147483648, 1, 1065353216]
        output["extras"] = {"original": output["sourceIndex"]}
        sources.append({"sourceIndex": output["sourceIndex"], "name": output["name"],
                        "outputAnimationIndex": index, "metadata": copy.deepcopy(output["metadata"]),
                        "extras": copy.deepcopy(output["extras"])})
    result["animationSources"] = sources
    return result


class AnimationSourceTests(unittest.TestCase):
    """Check ordered identities, preflight rejection and one scene-level copy independent of action fanout."""

    def setUp(self):
        """Create independent production function globals and fake native action owners."""
        self.module, self.actions = load_sources_module()

    def context(self, source, package):
        """Prepare real importer channels while keeping scene and node owners observable."""
        return types.SimpleNamespace(manifest=source, package=package,
            animations=self.module["_animation_prepare"](source, package), root=Owner(),
            nodes=[types.SimpleNamespace(object=Owner(), entry=entry) for entry in source.get("nodes", [])],
            primitive_objects=[], property_targets={}, property_bindings={}, material_keys=[], materials={})

    def test_every_source_persists_once_and_missing_numeric_clip_has_no_action(self):
        """Round-trip actual JSON custom properties; playable actions retain exact original indices despite duplicate names."""
        package = Package()
        source = self.module["_parse_manifest_text"](json.dumps(source_manifest(package)))
        self.module["_check_manifest"](source)
        context = self.context(source, package)
        self.module["_apply_document_metadata"](context)
        scene = self.module["bpy"].context.scene
        before = scene["mt_animation_sources"]
        self.module["_make_animations"](context)
        self.assertEqual(before, scene["mt_animation_sources"])
        saved = json.loads(before)
        self.assertEqual([0, 1, 2], [entry["sourceIndex"] for entry in saved])
        self.assertEqual([None, 0, 1], [entry.get("outputAnimationIndex") for entry in saved])
        self.assertEqual(["same"] * 3, [entry["name"] for entry in saved])
        self.assertEqual("retained\r\n", saved[0]["metadata"]["events"][0]["text"])
        self.assertEqual([-2147483648, 1, 1065353216], saved[1]["metadata"]["bits"])
        self.assertEqual({1, 2}, {action["mt_animation_index"] for action in self.actions})
        self.assertNotIn("mt_animation_sources", context.root)
        self.assertTrue(all("mt_animation_sources" not in record.object for record in context.nodes))
        self.assertTrue(all("mt_animation_sources" not in action for action in self.actions))

    def test_metadata_only_package_retains_records_without_reading_streams_or_making_actions(self):
        """A retained event clip requires neither fabricated duration nor native numeric channels."""
        source = source_manifest()
        source["animationSources"][0]["extras"] = self.module["RawJson"]('{ "keep" : 1e0 }')
        self.module["_check_manifest"](source)
        package = Package()
        context = self.context(source, package)
        self.module["_apply_document_metadata"](context)
        self.module["_make_animations"](context)
        saved = self.module["bpy"].context.scene["mt_animation_sources"]
        self.assertIn('{ "keep" : 1e0 }', saved)
        self.assertEqual(-2147483648, json.loads(saved)[0]["metadata"]["events"][0]["timeBits"])
        self.assertEqual(0, package.opens)
        self.assertEqual([], self.actions)

    def test_reordered_playable_actions_keep_exact_output_ordinals(self):
        """The all-source table remains ordered even when executable clips are written in a different order."""
        package = Package()
        source = source_manifest(package)
        source["animations"].reverse()
        source["animationSources"][1]["outputAnimationIndex"] = 1
        source["animationSources"][2]["outputAnimationIndex"] = 0
        self.module["_check_manifest"](source)
        context = self.context(source, package)
        self.module["_apply_document_metadata"](context)
        self.module["_make_animations"](context)
        scene = self.module["bpy"].context.scene
        saved = json.loads(scene["mt_animation_sources"])
        self.assertEqual([None, 1, 0], [entry.get("outputAnimationIndex") for entry in saved])
        self.assertEqual(2, scene["mt_active_animation_index"])
        self.assertEqual({1, 2}, {action["mt_animation_index"] for action in self.actions})

    def test_original_metadata_bytes_survive_number_spelling_expansion_at_limits(self):
        """Actual package parsing budgets and persists the writer's JSON while standalone dictionaries use their own spelling."""
        original = '{"value":1E+10,"negative":-0.0}'
        source = source_manifest()
        source["animationSources"][0]["metadata"] = "replace-original-metadata"
        text = json.dumps(source).replace('"replace-original-metadata"', original)
        parsed = self.module["_parse_manifest_text"](text)
        self.module["ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES"] = len(original.encode("utf-8"))
        self.module["ANIMATION_SOURCE_MAXIMUM_BYTES"] = len(original.encode("utf-8")) + len("same")
        self.module["_check_manifest"](parsed)
        context = self.context(parsed, Package())
        self.module["_apply_document_metadata"](context)
        self.assertIn(original, self.module["bpy"].context.scene["mt_animation_sources"])
        plain = source_manifest()
        plain["animationSources"][0]["metadata"] = json.loads(original)
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_sources_validate"](plain)
        self.module["ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES"] -= 1
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_sources_validate"](parsed)

    def test_mutated_decoded_metadata_cannot_reuse_old_byte_counts_or_persist_old_text(self):
        """Top-level, nested and signed-zero changes are rejected even when a caller mutates both playable copies alike."""
        for mutation in (lambda metadata: metadata.update(extra="new"),
                         lambda metadata: metadata["nested"].append(2),
                         lambda metadata: metadata.update(zero=0.0)):
            with self.subTest(mutation=mutation):
                source = source_manifest(Package())
                for metadata in (source["animationSources"][1]["metadata"], source["animations"][0]["metadata"]):
                    metadata.update(nested=[1], zero=-0.0)
                parsed = self.module["_parse_manifest_text"](json.dumps(source))
                for metadata in (parsed["animationSources"][1]["metadata"], parsed["animations"][0]["metadata"]):
                    mutation(metadata)
                with self.assertRaises(self.module["PackageError"]):
                    self.module["_animation_sources_validate"](parsed)
                with self.assertRaises(self.module["PackageError"]):
                    self.module["_json"](parsed["animationSources"])

    def test_invalid_source_shapes_and_mappings_fail_before_numeric_streams(self):
        """Unordered, missing, duplicate and incorrectly mapped identities never become partial native playback."""
        mutations = [
            lambda item: item.pop("animationSources"),
            lambda item: item.update(animationCount=4),
            lambda item: item.update(animationCount=True),
            lambda item: item["animationSources"].reverse(),
            lambda item: item["animationSources"][1].update(sourceIndex=0),
            lambda item: item["animationSources"][1].update(outputAnimationIndex=1),
            lambda item: item["animationSources"][2].update(outputAnimationIndex=None),
            lambda item: item["animationSources"][0].update(outputAnimationIndex=False),
            lambda item: item["animationSources"][1].update(name="different"),
            lambda item: item["animationSources"][1].update(metadata={}),
            lambda item: item["animationSources"][1].update(extras={}),
            lambda item: item["animationSources"][0].update(metadata=[]),
            lambda item: item["animationSources"][0].update(extras=[]),
            lambda item: item["animationSources"][0].update(unbounded="ignored"),
        ]
        for mutate in mutations:
            with self.subTest(mutation=mutate):
                package = Package()
                source = source_manifest(package)
                mutate(source)
                with self.assertRaises(self.module["PackageError"]):
                    self.module["_animation_prepare"](source, package)
                self.assertEqual(0, package.opens)
                self.assertEqual([], self.actions)

    def test_unicode_numeric_depth_and_aggregate_limits_are_checked_without_large_fixtures(self):
        """Small configured caps exercise byte/visit failures, including both serialized copies of playable metadata."""
        check = self.module["_animation_sources_validate"]
        for value in (float("nan"), float("inf"), "\ud800"):
            with self.subTest(value=repr(value)), self.assertRaises(self.module["PackageError"]):
                source = source_manifest()
                source["animationSources"][0]["metadata"] = {"bad": value}
                check(source)
        source = source_manifest()
        source["animationSources"][0]["name"] = "\ud800"
        with self.assertRaises(self.module["PackageError"]):
            check(source)
        self.module["ANIMATION_SOURCE_MAXIMUM_DEPTH"] = 2
        source = source_manifest()
        source["animationSources"][0]["metadata"] = {"a": {"b": {"c": 1}}}
        with self.assertRaises(self.module["PackageError"]):
            check(source)
        self.module["ANIMATION_SOURCE_MAXIMUM_DEPTH"] = 64
        self.module["ANIMATION_SOURCE_MAXIMUM_VISITS"] = 2
        with self.assertRaises(self.module["PackageError"]):
            check(source_manifest())
        self.module["ANIMATION_SOURCE_MAXIMUM_VISITS"] = 1_048_576
        source = source_manifest(Package())
        self.module["ANIMATION_SOURCE_MAXIMUM_BYTES"] = 200
        with self.assertRaises(self.module["PackageError"]):
            check(source)
        self.module["ANIMATION_SOURCE_MAXIMUM_BYTES"] = 128 * 1024 * 1024
        self.module["ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES"] = 8
        with self.assertRaises(self.module["PackageError"]):
            check(source_manifest())

    def test_signed_zero_and_bool_are_not_equal_playable_metadata(self):
        """Correspondence compares retained values without Python's ordinary numeric equality shortcuts."""
        for original, changed in ((-0.0, 0.0), (1, True), (1, 1.0)):
            with self.subTest(original=original, changed=changed):
                source = source_manifest(Package())
                source["animationSources"][1]["metadata"]["typed"] = original
                source["animations"][0]["metadata"]["typed"] = changed
                with self.assertRaises(self.module["PackageError"]):
                    self.module["_animation_sources_validate"](source)

    def test_revision_twelve_requires_evaluation_version_and_sources_but_keeps_latest_features(self):
        """All existing capability declarations can coexist with the metadata revision without downgrading behavior."""
        check = self.module["_check_manifest"]
        source = source_manifest()
        source.update(cameras=[{"perspective": {}}], materials=[{"source": {"transmissionFactor": .5}}],
                      nodes=[{"visible": False, "camera": 0,
                              "billboard": {"roll": "NodeUp", "lockedAxisFrame": "World"}}],
                      reflectedFaces={"rule": "DrawnWinding"},
                      nativeStates=[{"target": {"kind": "Palette", "index": 0}}])
        check(source)
        self.assertEqual("DrawnWinding", self.module["_reflection_rule"](source))
        for evaluation in (None, True, 1, 5):
            with self.subTest(evaluation=evaluation), self.assertRaises(self.module["PackageError"]):
                check(dict(source, evaluationVersion=evaluation))
        with self.assertRaises(self.module["PackageError"]):
            check(dict(source, animationCount=0, animationSources=[]))
        with self.assertRaises(self.module["PackageError"]):
            check(dict(source, packageVersion=11))
        projected = source_manifest()
        projected.update(evaluationVersion=3, skins=[{"bindProjection": {}}])
        check(projected)

    def test_legacy_revision_gates_remain_accepted(self):
        """Older package revisions retain their original minimum capability declarations and evaluation contracts."""
        check = self.module["_check_manifest"]
        cases = [
            {"packageVersion": 2},
            {"packageVersion": 3, "skins": [{"bindProjection": {}}]},
            manifest([clip(0, [channel(Package())])]),
            {"packageVersion": 5, "evaluationVersion": 2},
            {"packageVersion": 6, "evaluationVersion": 2},
            {"packageVersion": 7, "evaluationVersion": 2, "reflectedFaces": {"rule": "AuthoredFront"}},
            {"packageVersion": 8, "evaluationVersion": 2, "nativeStates": [{"target": {"kind": "Palette"}}]},
            {"packageVersion": 9, "evaluationVersion": 2, "nodes": [{"visible": False}]},
            {"packageVersion": 10, "evaluationVersion": 2, "cameras": [{"perspective": {}}]},
            {"packageVersion": 11, "evaluationVersion": 2, "materials": [{"source": {"transmissionFactor": .5}}]},
        ]
        for source in cases:
            with self.subTest(version=source["packageVersion"]):
                check(source)


if __name__ == "__main__":
    unittest.main()
