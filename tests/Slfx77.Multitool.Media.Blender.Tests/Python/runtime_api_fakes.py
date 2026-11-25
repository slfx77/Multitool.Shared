# SPDX-License-Identifier: 0BSD
"""Class-level RNA doubles for the Blender API probe: type, property, enum item and function names, no data."""

from types import SimpleNamespace


def fake_bpy(routes, version=(5, 1, 1), build=b"b70da489d7f4", missing=()):
    """A bpy double declaring every probe entry of ``routes`` except the ones named in ``missing``.

    ``routes`` maps route names to entry spellings, as RUNTIME_API_ROUTES does. ``missing`` holds entry spellings
    ("Mesh.corner_normals", "GeometryNodeIndexSwitch.data_type=MATRIX", "Image.pack()") or bare type names
    ("GeometryNodeSetMeshNormal"), which remove the whole type. Enum items are offered only as static items.
    """
    structs = {}
    for entries in routes.values():
        for entry in entries:
            struct, _, member = entry.partition(".")
            if struct in missing:
                continue
            rna = structs.setdefault(struct, SimpleNamespace(properties={}, functions={}))
            if not member or entry in missing:
                continue
            if member.endswith("()"):
                rna.functions[member[:-2]] = SimpleNamespace(identifier=member[:-2])
                continue
            name, _, item = member.partition("=")
            prop = rna.properties.setdefault(name, SimpleNamespace(identifier=name, enum_items_static={}))
            if item:
                prop.enum_items_static[item] = SimpleNamespace(identifier=item)
    types = SimpleNamespace(**{name: SimpleNamespace(bl_rna=rna) for name, rna in structs.items()})
    app = SimpleNamespace(version=tuple(version), version_string=".".join(str(part) for part in version),
                          build_hash=build)
    return SimpleNamespace(types=types, app=app)
