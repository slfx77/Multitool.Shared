# SPDX-License-Identifier: 0BSD
"""Exercise the actual importer duplicate/group projection; RNA storage is explicitly mocked."""

import ast
from pathlib import Path
import types
import unittest

import numpy as np


def _write_weights():
    """Load the production function without starting Blender or constructing fixture files."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    tree = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    nodes = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name == "_write_weights"]
    if len(nodes) != 1:
        raise AssertionError("The importer must expose exactly one group writer.")
    namespace = {"np": np, "PackageError": ValueError,
                 "_optional_int": lambda value, default: default if value is None else int(value)}
    exec(compile(ast.Module(body=nodes, type_ignores=[]), str(path), "exec"), namespace)
    return namespace["_write_weights"]


class _Group:
    """Record group membership and model the declared RNA Float32 [0,1] storage contract."""

    def __init__(self):
        """Start without any implicit zero-weight memberships."""
        self.members = {}

    def add(self, vertices, weight, mode):
        """Store exactly the explicit REPLACE memberships supplied by the production projection."""
        if mode != "REPLACE":
            raise AssertionError("Unexpected vertex-group write mode.")
        for vertex in vertices:
            self.members[vertex] = np.float32(min(1, max(0, weight)))


class NativeSkinGroupsTests(unittest.TestCase):
    """Compare production group projection with the same explicit fixtures as the managed destination owner."""

    def run_writer(self, joints, weights, count=1):
        """Provide in-memory streams and an unwelded original vertex domain to the actual importer function."""
        arrays = {"joints": np.asarray(joints, dtype=np.int32), "weights": np.asarray(weights, dtype=np.float32)}
        package = types.SimpleNamespace(read_stream=lambda stream, *_: arrays[stream])
        geometry = types.SimpleNamespace(vertex_count=count, label="fixture", to_blender=lambda values, _: values)
        groups = [_Group() for _ in range(4)]
        clamped = _write_weights()(types.SimpleNamespace(package=package),
                                   types.SimpleNamespace(vertex_groups=groups), geometry,
                                   {"influencesPerVertex": 4, "joints": "joints", "weights": "weights"}, 4)
        return groups, clamped

    def test_original_duplicate_slots_merge_after_native_byte_decoding(self):
        """The importer's group values match stored byte conversion followed by one binary64 duplicate sum."""
        scale = np.asarray([0x3B808081], dtype=np.uint32).view(np.float32)[0]
        weights = (np.asarray([64, 128, 32, 31], dtype=np.float64) * float(scale)).astype(np.float32)
        groups, clamped = self.run_writer([3, 1, 3, 2], weights)
        self.assertEqual({}, groups[0].members)
        self.assertEqual(weights[1], groups[1].members[0])
        self.assertEqual(weights[3], groups[2].members[0])
        self.assertEqual(np.float32(float(weights[0]) + float(weights[2])), groups[3].members[0])
        self.assertEqual(0, clamped)

    def test_zero_sum_omission_is_distinct_from_clamped_zero_membership(self):
        """A negative group remains an explicit clamped membership; exact canceled sums are omitted."""
        groups, clamped = self.run_writer([2, 0, 1, 2], [1, -1, 2, -1])
        self.assertEqual({0: np.float32(0)}, groups[0].members)
        self.assertEqual({0: np.float32(1)}, groups[1].members)
        self.assertEqual({}, groups[2].members)
        self.assertEqual(2, clamped)

    def test_duplicate_accumulation_retains_binary64_interior_values(self):
        """Rounding after each Float32 lane would incorrectly erase both half-ulp contributions."""
        groups, clamped = self.run_writer([0, 0, 0, 0], [1, 2 ** -24, 2 ** -24, -1])
        self.assertEqual(np.float32(2 ** -23), groups[0].members[0])
        self.assertEqual(0, clamped)

    def test_zero_rows_and_partial_weights_are_not_normalized_by_the_writer(self):
        """The modifier, rather than group preparation, owns the zero/no-deformation and division branches."""
        groups, clamped = self.run_writer([0, 1, 2, 3, 3, 2, 1, 0], [0, 0, 0, 0, .25, 0, 0, 0], 2)
        self.assertTrue(all(0 not in group.members for group in groups))
        self.assertEqual({1: np.float32(.25)}, groups[3].members)
        self.assertEqual(0, clamped)


if __name__ == "__main__":
    unittest.main()
