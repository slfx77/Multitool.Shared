# SPDX-License-Identifier: 0BSD
"""Manifest json for the Multitool Blender importer."""

import json
import re

from .contract import AnimationMetadataJson, PackageError, RawJson


# ---------------------------------------------------------------------------
# Manifest parsing with verbatim payloads
# ---------------------------------------------------------------------------


# Members whose values are stored verbatim (C# BlenderPackageRawJsonConverter).
_RAW_MEMBERS = frozenset(("payload", "extras", "details"))
# Members parsed in one C-level call because nothing inside them is kept raw
# (raw_decode parses whole objects and arrays, so a raw member's end is
# found at C speed too).
_FAST_MEMBERS = frozenset(("fidelity",))
_WHITESPACE = re.compile(r"[ \t\n\r]*")


def _parse_manifest_text(text, strict_fast_members=False):
    """Parse manifest JSON, keeping the exact text of payload/extras/details values.

    Objects keep member order. A duplicate member name is refused: the C#
    writer never emits one and a last-wins reading could hide a defect.
    """
    decoder = json.JSONDecoder()
    length = len(text)

    def skip(index):
        return _WHITESPACE.match(text, index).end()

    def fail(index, what):
        raise PackageError("manifest.json is malformed at offset %d: %s." % (index, what))

    def leaf(index):
        try:
            return decoder.raw_decode(text, index)
        except json.JSONDecodeError as error:
            fail(index, error.msg)

    def value(index):
        index = skip(index)
        if index >= length:
            fail(index, "unexpected end")
        if text[index] == "{":
            return parse_object(index + 1)
        if text[index] == "[":
            return parse_array(index + 1)
        return leaf(index)

    def parse_object(index):
        result = {}
        index = skip(index)
        if text.startswith("}", index):
            return result, index + 1
        while True:
            index = skip(index)
            if not text.startswith('"', index):
                fail(index, "a member name was expected")
            key, index = leaf(index)
            index = skip(index)
            if not text.startswith(":", index):
                fail(index, "':' was expected")
            index = skip(index + 1)
            if key in result:
                fail(index, "duplicate member '%s'" % key)
            if key in _RAW_MEMBERS:
                _, end = leaf(index)
                result[key] = RawJson(text[index:end])
                index = end
            elif key in _FAST_MEMBERS and not strict_fast_members:
                result[key], index = leaf(index)
            else:
                start = index
                result[key], index = value(index)
                if key == "metadata" and isinstance(result[key], dict):
                    result[key] = AnimationMetadataJson(result[key], text[start:index])
            index = skip(index)
            if text.startswith(",", index):
                index += 1
                continue
            if text.startswith("}", index):
                return result, index + 1
            fail(index, "',' or '}' was expected")

    def parse_array(index):
        result = []
        index = skip(index)
        if text.startswith("]", index):
            return result, index + 1
        while True:
            item, index = value(index)
            result.append(item)
            index = skip(index)
            if text.startswith(",", index):
                index += 1
                continue
            if text.startswith("]", index):
                return result, index + 1
            fail(index, "',' or ']' was expected")

    parsed, end = value(0)
    if skip(end) != length:
        fail(end, "trailing content")
    if not isinstance(parsed, dict):
        fail(0, "the root is not an object")
    return parsed
