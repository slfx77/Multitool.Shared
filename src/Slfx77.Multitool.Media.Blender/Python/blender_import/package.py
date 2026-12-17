# SPDX-License-Identifier: 0BSD
"""Package for the Multitool Blender importer."""

import os
import zipfile
import numpy as np

from .contract import PackageError, SOURCE_CARRIER_MAXIMUM_JSON_BYTES
from .document_geometry_streams import DocumentStream
from .manifest_json import _parse_manifest_text
from .source_snapshot import _check_source_carrier_budget
from .transport import COMPONENT_DTYPES, _PackedRangeReader, _read_transport_manifest, _transport_json_guard
from .values import _optional_int


class Package:
    """Reads manifest and streams from the package zip by entry path."""

    def __init__(self, path):
        try:
            self._zip = zipfile.ZipFile(path, "r")
        except (OSError, zipfile.BadZipFile) as error:
            raise PackageError("The package '%s' cannot be opened: %s" % (path, error))
        self._names = frozenset(self._zip.namelist())
        self._ranges = {}
        self.document_geometry_path = None

    def close(self):
        """Close the underlying archive."""
        self._zip.close()

    def has(self, name):
        """Whether an entry exists under exactly this path."""
        return name in self._names or name in self._ranges

    def read(self, name):
        """Return an entry's bytes or raise a PackageError naming the entry."""
        if name in self._ranges:
            offset, length = self._ranges[name]
            with _PackedRangeReader(self._zip.open("streams/packed.bin", "r"), offset, length) as source:
                return source.read()
        if name not in self._names:
            raise PackageError("The package has no entry '%s'." % name)
        return self._zip.read(name)

    def _physical_length(self, name):
        """Inspect physical entry length without loading data or accepting logical aliases."""
        return self._zip.getinfo(name).file_size if name in self._names else -1

    def _read_transport_json(self, name):
        """Validate the unchanged per-JSON allocation/work bounds before decoding one physical member."""
        if not 0 <= self._physical_length(name) <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise PackageError("Missing or oversized transport JSON member: " + name)
        try:
            text = self._zip.read(name).decode("utf-8")
        except UnicodeDecodeError as error:
            raise PackageError("Transport JSON is not UTF-8: %s" % error)
        _transport_json_guard(text)
        return _parse_manifest_text(text, strict_fast_members=True)

    def read_manifest(self):
        """Parse ordinary semantic JSON or a completely bounded lossless transport wrapper."""
        _check_source_carrier_budget(self)
        try:
            text = self.read("manifest.json").decode("utf-8")
        except UnicodeDecodeError as error:
            raise PackageError("manifest.json is not UTF-8: %s" % error)
        _transport_json_guard(text)
        manifest = _parse_manifest_text(text)
        if manifest.get("packageVersion") == 19:
            return _read_transport_manifest(self, manifest)
        return manifest

    def open_stream(self, stream, component_type, components, count, what):
        """Open a checked packed stream for bounded sequential reads; the caller owns its lifetime."""
        path = _stream_path(stream, what)
        dtype = COMPONENT_DTYPES[component_type]
        stride = components * dtype.itemsize
        if (str(stream.get("componentType")) != component_type
                or _optional_int(stream.get("components")) != components
                or _optional_int(stream.get("count")) != count
                or _optional_int(stream.get("byteStride")) != stride
                or _optional_int(stream.get("byteLength")) != count * stride):
            raise PackageError("%s has a mismatched packed stream declaration." % what)
        if self.document_geometry_path is not None and isinstance(stream, DocumentStream):
            return _PackedRangeReader(open(self.document_geometry_path, "rb"), stream.offset, count * stride)
        if path in self._ranges:
            offset, length = self._ranges[path]
            if length != count * stride:
                raise PackageError("%s has mismatched packed range bytes." % what)
            return _PackedRangeReader(self._zip.open("streams/packed.bin", "r"), offset, length)
        if path not in self._names or self._zip.getinfo(path).file_size != count * stride:
            raise PackageError("%s has missing or mismatched encoded bytes." % what)
        return self._zip.open(path, "r")

    def read_stream(self, stream, component_type, components, count, what):
        """Read one packed stream as an (count, components) array after checking its manifest.

        The declared component type, components, count, stride and byte
        length must all agree with what the caller requires; the entry's
        size must equal the declared byte length.
        """
        path = _stream_path(stream, what)
        declared_type = str(stream.get("componentType"))
        if declared_type != component_type:
            raise PackageError("%s is %s; %s is required." % (what, declared_type, component_type))
        dtype = COMPONENT_DTYPES[component_type]
        if _optional_int(stream.get("components")) != components:
            raise PackageError("%s declares %s components; %d are required."
                               % (what, stream.get("components"), components))
        if _optional_int(stream.get("count")) != count:
            raise PackageError("%s declares %s tuples; %d are required." % (what, stream.get("count"), count))
        stride = components * dtype.itemsize
        if _optional_int(stream.get("byteStride")) != stride:
            raise PackageError("%s declares stride %s; %d is required." % (what, stream.get("byteStride"), stride))
        if self.document_geometry_path is not None and isinstance(stream, DocumentStream):
            with self.open_stream(stream, component_type, components, count, what) as source:
                data = source.read()
        else:
            data = self.read(path)
        if len(data) != count * stride or _optional_int(stream.get("byteLength")) != len(data):
            raise PackageError("%s has %d bytes; %d are declared and %d required."
                               % (what, len(data), _optional_int(stream.get("byteLength"), -1), count * stride))
        values = np.frombuffer(data, dtype=dtype)
        return values.reshape((count, components)) if components != 1 else values

    def read_tuples(self, stream, what):
        """Read a possibly padded attribute stream as (count, components) values of its own type."""
        path = _stream_path(stream, what)
        component_type = str(stream.get("componentType"))
        dtype = COMPONENT_DTYPES.get(component_type)
        if dtype is None:
            raise PackageError("%s has the unknown component type '%s'." % (what, component_type))
        components = _optional_int(stream.get("components"), 0)
        count = _optional_int(stream.get("count"), -1)
        stride = _optional_int(stream.get("byteStride"), 0)
        if not 1 <= components <= 16 or count < 0 or stride < components * dtype.itemsize:
            raise PackageError("%s declares an impossible layout (%s x %d, stride %d)."
                               % (what, component_type, components, stride))
        data = self.read(path)
        if len(data) != count * stride or _optional_int(stream.get("byteLength")) != len(data):
            raise PackageError("%s has %d bytes; %d are declared." % (what, len(data), count * stride))
        rows = np.frombuffer(data, dtype=np.uint8).reshape((count, stride))
        packed = np.ascontiguousarray(rows[:, :components * dtype.itemsize])
        return packed.view(dtype).reshape((count, components))

    def extract(self, name, directory):
        """Write one entry into a directory (flat file name) and return its path."""
        data = self.read(name)
        target = os.path.join(directory, os.path.basename(name.replace("\\", "/")))
        with open(target, "wb") as handle:
            handle.write(data)
        return target


def _stream_path(stream, what):
    """The entry path of a stream manifest; refuses a missing or non-relative path."""
    if not isinstance(stream, dict):
        raise PackageError("%s has no stream manifest." % what)
    path = stream.get("path")
    if not isinstance(path, str) or not path or path.startswith("/") or "\\" in path or ".." in path.split("/"):
        raise PackageError("%s names the invalid entry %r." % (what, path))
    return path
