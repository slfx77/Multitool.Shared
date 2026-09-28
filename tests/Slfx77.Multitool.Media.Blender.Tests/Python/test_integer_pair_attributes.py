# SPDX-License-Identifier: 0BSD
"""Exercise source-byte decoding and integer-pair widening through the actual importer attribute writer.

The ordinary tests record the RNA boundary. When run by Blender, the additional test reads both components back
from native INT32_2D storage; no mock claims to validate Blender's storage implementation.
"""

import ast
import io
from pathlib import Path
import types
import unittest
import zipfile

import numpy as np

try:
    import bpy
except ImportError:
    bpy = None


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
FUNCTIONS = {"Package", "PackageError", "_stream_path", "_optional_int", "_enum", "_attribute_layout",
             "_attribute_elements", "_write_attributes"}
CONSTANTS = {"F32", "I32", "COMPONENT_DTYPES", "ATTRIBUTE_DOMAINS", "ATTRIBUTE_COMPONENT_TYPES"}
CASES = (
    ("Int16", "<i2", [[-32768, 32767], [-1, 0], [1, -2], [255, -256]]),
    ("UInt16", "<u2", [[0, 65535], [32768, 32767], [1, 65534], [255, 256]]),
)


def _load_functions():
    """Select the real package decoder, layout decision and writer without loading Blender application setup."""
    parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
    selected, found = [], set()
    for node in parsed.body:
        if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in FUNCTIONS:
            selected.append(node)
            found.add(node.name)
        elif isinstance(node, ast.Assign):
            names = {target.id for target in node.targets if isinstance(target, ast.Name)} & CONSTANTS
            if names:
                selected.append(node)
                found.update(names)
    if missing := (FUNCTIONS | CONSTANTS) - found:
        raise AssertionError("Missing importer definitions: %s." % sorted(missing))
    namespace = {"np": np, "zipfile": zipfile}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


class _AttributeData:
    """Record the exact contiguous integer buffer passed to Blender's RNA setter."""

    def foreach_set(self, property_name, values):
        """Copy the boundary values before the importer retires its temporary array."""
        self.property_name = property_name
        self.values = values.copy()


class _Attributes(list):
    """Capture named attribute creation without emulating native attribute storage."""

    def new(self, name, data_type, domain):
        """Return a recording setter at the ordinary Blender construction boundary."""
        attribute = types.SimpleNamespace(name=name, data_type=data_type, domain=domain, data=_AttributeData())
        self.append(attribute)
        return attribute


def _write_pair(module, mesh, component_type, dtype, values, normalized=False, padding=0, corners=None):
    """Import exact little-endian source pairs from a real ZIP stream, optionally padded and corner-expanded."""
    packed = np.asarray(values, dtype=dtype)
    count, components = packed.shape
    stride = components * packed.dtype.itemsize + padding
    encoded = b"".join(row.tobytes() + b"\xa5" * padding for row in packed)
    stream = {"path": "attributes/pairs.bin", "componentType": component_type, "components": components,
              "count": count, "byteStride": stride, "byteLength": len(encoded)}
    declaration = {"name": "pair", "semantic": "custom", "domain": "Vertex", "componentType": component_type,
                   "components": components, "count": count, "normalized": normalized, "stream": stream}
    context = {"label": "pair fixture", "vertex_count": count, "welded": corners is not None, "corners": corners}
    with io.BytesIO() as archive:
        with zipfile.ZipFile(archive, "w") as writer:
            writer.writestr(stream["path"], encoded)
        archive.seek(0)
        package = module["Package"](archive)
        try:
            return module["_write_attributes"](types.SimpleNamespace(package=package), mesh,
                                                {"attributes": [declaration]}, context)
        finally:
            package.close()


class IntegerPairAttributeTests(unittest.TestCase):
    """Verify widening keeps both raw components, source signedness declarations and domain selection."""

    @classmethod
    def setUpClass(cls):
        """Load the importer once; each case still owns an independent package and destination."""
        cls.module = _load_functions()

    def test_signed_and_unsigned_bounds_reach_rna_as_exact_int32_pairs(self):
        """Negative values sign-extend; UInt16 65535 remains positive, including padded normalized declarations."""
        for component_type, dtype, values in CASES:
            for normalized in (False, True):
                for padding in (0, 3):
                    with self.subTest(component_type=component_type, normalized=normalized, padding=padding):
                        mesh = types.SimpleNamespace(attributes=_Attributes())
                        rows = _write_pair(self.module, mesh, component_type, dtype, values, normalized, padding)
                        self.assertEqual(1, len(mesh.attributes))
                        attribute = mesh.attributes[0]
                        self.assertEqual(("INT32_2D", "POINT", "value"),
                                         (attribute.data_type, attribute.domain, attribute.data.property_name))
                        self.assertEqual(np.dtype("<i4"), attribute.data.values.dtype)
                        np.testing.assert_array_equal(np.asarray(values).ravel(), attribute.data.values)
                        self.assertEqual(component_type, rows[0]["componentType"])
                        self.assertEqual(2, rows[0]["components"])
                        self.assertEqual(normalized, rows[0]["normalized"])
                        self.assertEqual("INT32_2D", rows[0]["blenderType"])

    def test_welded_vertex_pairs_follow_corner_order_without_swapping_components(self):
        """Seam-preserving expansion selects whole integer pairs for repeated and reordered corners."""
        corners = np.asarray([3, 0, 2, 3, 2, 1], dtype=np.int32)
        for component_type, dtype, values in CASES:
            with self.subTest(component_type=component_type):
                mesh = types.SimpleNamespace(attributes=_Attributes())
                _write_pair(self.module, mesh, component_type, dtype, values, corners=corners)
                attribute = mesh.attributes[0]
                self.assertEqual("CORNER", attribute.domain)
                np.testing.assert_array_equal(np.asarray(values)[corners].ravel(), attribute.data.values)

    @unittest.skipUnless(bpy is not None, "Requires native Blender RNA storage.")
    def test_native_int32_2d_storage_retains_both_components(self):
        """Run under Blender to establish actual INT32_2D write/read parity at both 16-bit signedness limits."""
        for component_type, dtype, values in CASES:
            with self.subTest(component_type=component_type):
                mesh = bpy.data.meshes.new("integer-pair-fixture")
                try:
                    mesh.vertices.add(len(values))
                    rows = _write_pair(self.module, mesh, component_type, dtype, values, padding=3)
                    attribute = mesh.attributes[rows[0]["blenderName"]]
                    self.assertEqual("INT32_2D", attribute.data_type)
                    actual = np.empty(len(values) * 2, dtype=np.int32)
                    attribute.data.foreach_get("value", actual)
                    np.testing.assert_array_equal(np.asarray(values).ravel(), actual)
                finally:
                    bpy.data.meshes.remove(mesh)


if __name__ == "__main__":
    unittest.main(argv=[__file__])
