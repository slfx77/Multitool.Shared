# SPDX-License-Identifier: 0BSD
"""Check the importer's unclocked key-time rule on Float32 bit patterns, without launching Blender.

Blender 5.3 runs Python on a thread that flushes subnormal numbers to zero, so a Float32 comparison sees the
writer's adjacent-Float32 bridge after a knot at 0 (1.4e-45 s) as a repeated time. The rule must order times by
their bit patterns instead, and give the same verdict as exact comparison for every other time.
"""

import ast
import random
import struct
import unittest
from pathlib import Path

import numpy as np

F32 = np.dtype("<f4")
SMALLEST_SUBNORMAL = struct.unpack("<f", struct.pack("<I", 1))[0]


def load_rule():
    path = (Path(__file__).resolve().parents[3]
            / "src/Slfx77.Multitool.Media.Blender/Python/blender_import/animation_preparation.py")
    tree = ast.parse(path.read_text(encoding="utf-8"))
    names = {"_animation_time_keys", "_animation_times_increase"}
    body = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name in names]
    if {node.name for node in body} != names:
        raise AssertionError("The importer no longer defines its Float32 key-time rule.")
    namespace = {"np": np, "F32": F32}
    exec(compile(ast.Module(body=body, type_ignores=[]), str(path), "exec"), namespace)
    return namespace["_animation_times_increase"]


def f32(value):
    return float(np.float32(value))


def reference(times, duration):
    """Exact comparison of the same Float32 values as binary64, where no subnormal is flushed."""
    values = [float(value) for value in times]
    return (values[0] >= 0 and values[-1] <= f32(duration)
            and all(earlier < later for earlier, later in zip(values, values[1:])))


class AnimationTimeOrderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.increase = staticmethod(load_rule())

    def test_a_bridge_after_a_knot_at_zero_is_a_later_time(self):
        times = np.array([0, SMALLEST_SUBNORMAL, 1 / 32, 1], dtype=F32)
        self.assertTrue(self.increase(times, 1.0))
        # A thread that treats subnormals as zero compares these Float32 values as equal: the 5.3 refusal.
        flushed = np.where(np.abs(times.astype(np.float64)) < np.finfo(F32).tiny, 0, times)
        self.assertTrue(np.any(flushed[1:] <= flushed[:-1]))

    def test_repeated_decreasing_negative_and_late_times_are_refused(self):
        for times, duration in (([0, 0], 1), ([0, .5, .25], 1), ([-1 / 64, 1], 1), ([0, 1.5], 1),
                                ([-SMALLEST_SUBNORMAL, 1], 1), ([-0.0, 0.0], 1), ([SMALLEST_SUBNORMAL, 0], 1)):
            with self.subTest(times=times, duration=duration):
                self.assertFalse(self.increase(np.array(times, dtype=F32), duration))

    def test_signed_zero_start_and_exact_duration_are_accepted(self):
        self.assertTrue(self.increase(np.array([-0.0, 1], dtype=F32), 1))
        self.assertTrue(self.increase(np.array([0], dtype=F32), 0))
        # The duration is compared at Float32, as numpy compares a Float32 key with a Python float.
        third = np.float32(1 / 3)
        self.assertTrue(self.increase(np.array([0, third], dtype=F32), 1 / 3))
        later = np.nextafter(third, np.float32(1))
        self.assertFalse(self.increase(np.array([0, later], dtype=F32), 1 / 3))

    def test_verdict_equals_exact_comparison_for_normal_times(self):
        generator = random.Random(18)
        for _ in range(500):
            count = generator.randint(1, 8)
            values = sorted(f32(generator.uniform(-.01, 4)) for _ in range(count))
            if generator.random() < .3 and count > 1:
                values[generator.randrange(1, count)] = values[0]
            if generator.random() < .2:
                generator.shuffle(values)
            duration = generator.choice([values[-1], generator.uniform(0, 4), f32(values[-1] * (1 - 1e-7))])
            times = np.array(values, dtype=F32)
            with self.subTest(times=values, duration=duration):
                self.assertEqual(reference(times, duration), self.increase(times, duration))


if __name__ == "__main__":
    unittest.main()
