"""Restore, locate and verify the pinned Khronos glTF Validator outside every work tree.

The validator payload is never committed, published or redistributed. `restore` places it in the per-user
Multitool tool cache, the directory Slfx77.Multitool.Core.Caching.ApplicationCacheLocation.GetDirectory(
"Multitool", "tool-cache") returns, under gltf-validator/<version>/<rid>/, and verifies every member against
gltf-validator.json beside this script. `locate` follows the same search order and reports the same statuses
as Slfx77.Multitool.Media.Validation.KhronosGltfValidator. Standard library only; Python 3.10 or later.
"""
from __future__ import annotations

import argparse
import contextlib
import dataclasses
import datetime
import errno
import functools
import hashlib
import io
import json
import ntpath
import os
import platform as platform_module
import posixpath
import re
import secrets
import select
import shutil
import signal
import stat
import struct
import subprocess
import sys
import sysconfig
import tarfile
import tempfile
import threading
import time
import types
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path
from typing import Callable, Iterable, Mapping, Sequence

PIN_PATH = Path(__file__).resolve().with_name("gltf-validator.json")
TOOL_ID = "gltf-validator"
APPLICATION_ID = "Multitool"
CACHE_CATEGORY = "tool-cache"
VENDOR_SEGMENT = "Slfx77"
DEFAULT_ENVIRONMENT_VARIABLE = "MULTITOOL_GLTF_VALIDATOR"
SUPPORTED_PLATFORMS = ("win-x64", "linux-x64", "osx-x64")
RECEIPT_SUFFIX = ".restore-receipt.json"
RESTORE_COMMAND = "python tools/vendor/gltf-validator/gltf_validator_tool.py restore"
VERSION_BANNER = re.compile(r"glTF 2\.0 Validator, version (\S+)")
DEFAULT_VERSION_PROBE_TIMEOUT = 10.0
MAXIMUM_PROBE_STDOUT_BYTES = 64 * 1024
MAXIMUM_RETAINED_STDERR_BYTES = 1024 * 1024
PROBE_CLEANUP_GRACE = 2.0
PIPE_READ_BYTES = 64 * 1024
DOWNLOAD_TIMEOUT = 60.0
COPY_BUFFER_BYTES = 1024 * 1024

STATUS_FOUND = "Found"
STATUS_NOT_FOUND = "NotFound"
STATUS_OVERRIDE_INVALID = "OverrideInvalid"
STATUS_PAYLOAD_INVALID = "PayloadInvalid"
STATUS_VERSION_MISMATCH = "VersionMismatch"
STATUS_UNSUPPORTED_PLATFORM = "UnsupportedPlatform"
STATUS_PROBE_FAILED = "ProbeFailed"

SOURCE_EXPLICIT = "Explicit"
SOURCE_ENVIRONMENT = "Environment"
SOURCE_USER_PAYLOAD = "UserPayload"
SOURCE_LEGACY = "Legacy"
SOURCE_SEARCH_PATH = "SearchPath"

_ID_INITIAL = frozenset("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789")
_ID_CHARACTERS = _ID_INITIAL | frozenset("-_")
_SHA256 = re.compile(r"[0-9a-f]{64}")
_VERSION = re.compile(r"[0-9A-Za-z][0-9A-Za-z._-]*")
_ARCHIVE_NAME = re.compile(r"[0-9A-Za-z][0-9A-Za-z._-]*")
_PIN_CONTEXT = "The pin"
_CACHE_ROOT_HELP = "replace the per-user tool-cache directory (a test seam)"
_PLATFORM_HELP = "runtime identifier (default: this host)"
_UNSET = object()
_PROBE_CACHE: dict[tuple[str, int, int], tuple[str, str]] = {}
_HASH_CACHE: dict[tuple[str, int, int], str] = {}
_CREATE_SUSPENDED = 0x00000004
_CREATE_NO_WINDOW = 0x08000000
_JOB_OBJECT_EXTENDED_LIMIT_INFORMATION = 9
_JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000
_PROCESS_TERMINATE = 0x0001
_PROCESS_SET_QUOTA = 0x0100
_TH32CS_SNAPTHREAD = 0x00000004
_THREAD_SUSPEND_RESUME = 0x0002
_RESUME_THREAD_FAILED = 0xFFFFFFFF
# How a POSIX probe observes its leader's exit without reaping it: waitid(WNOWAIT) where the platform has it (Linux;
# macOS only from Python 3.13), else a kqueue exit filter (macOS and the BSDs), else nothing.
if os.name != "posix":
    _POSIX_EXIT_WATCH: str | None = None
elif all(hasattr(os, name) for name in ("waitid", "P_PID", "WEXITED", "WNOWAIT")):
    _POSIX_EXIT_WATCH = "waitid"
elif all(hasattr(select, name) for name in ("kqueue", "kevent", "KQ_FILTER_PROC", "KQ_NOTE_EXIT")):
    _POSIX_EXIT_WATCH = "kqueue"
else:
    _POSIX_EXIT_WATCH = None
_WAIT_WITHOUT_REAPING = _POSIX_EXIT_WATCH is not None


class ToolError(Exception):
    """A restore, lookup or configuration failure reported as a message rather than a traceback."""


class PinError(ToolError):
    """The pin document is malformed or names an unsafe path, digest or URL."""


class IntegrityError(ToolError):
    """An archive, adopted directory or payload differs from the pin."""


class ProbeFailure(Exception):
    """A version probe could not start, timed out or produced unreadable output."""


@dataclasses.dataclass(frozen=True)
class Member:
    """One pinned payload file, addressed by a relative forward-slash path."""

    path: str
    bytes: int
    sha256: str
    executable: bool


@dataclasses.dataclass(frozen=True)
class PlatformPin:
    """The release archive and exact payload members pinned for one runtime identifier."""

    rid: str
    archive: str
    url: str
    bytes: int
    sha256: str
    members: tuple[Member, ...]
    asset_id: int | None = None

    @property
    def executable(self) -> Member:
        """Return the single member marked executable."""
        return next(member for member in self.members if member.executable)

    @property
    def archive_format(self) -> str:
        """Return "zip" or "tar.xz", derived from the pinned archive name."""
        return "zip" if self.archive.endswith(".zip") else "tar.xz"


@dataclasses.dataclass(frozen=True)
class Pin:
    """The parsed single source of truth for the validator release."""

    tool: str
    version: str
    tag: str
    commit: str
    platforms: Mapping[str, PlatformPin]


@dataclasses.dataclass(frozen=True)
class Layout:
    """Every per-user path one version and runtime identifier uses; nothing here is created on construction."""

    tool_cache: Path
    version_directory: Path
    payload: Path
    receipt: Path
    archives: Path
    archive: Path
    executable: Path


@dataclasses.dataclass(frozen=True)
class Location:
    """A located validator executable and how it was identified."""

    executable_path: str
    source: str
    version: str
    sha256: str
    matches_pin: bool


@dataclasses.dataclass(frozen=True)
class Lookup:
    """The outcome of one search, including every location probed before the result."""

    status: str
    location: Location | None
    probed: tuple[str, ...]
    problem: str | None

    def to_json_dict(self) -> dict:
        """Return a JSON-ready dictionary using the C# property names in camel case."""
        location = None
        if self.location is not None:
            location = {"executablePath": self.location.executable_path, "source": self.location.source,
                        "version": self.location.version, "sha256": self.location.sha256,
                        "matchesPin": self.location.matches_pin}
        return {"status": self.status, "location": location, "probed": list(self.probed), "problem": self.problem}


@dataclasses.dataclass(frozen=True)
class RestoreResult:
    """What a restore did, where the payload lives and which non-member files were ignored."""

    rid: str
    action: str
    source: str
    source_location: str | None
    payload: Path
    receipt: Path
    ignored: tuple[str, ...] = ()
    notes: tuple[str, ...] = ()


@dataclasses.dataclass(frozen=True)
class VerifyResult:
    """The outcome of re-hashing one restored payload."""

    rid: str
    payload: Path
    receipt: Path
    problems: tuple[str, ...]

    @property
    def ok(self) -> bool:
        """Return true when every pinned member matched and nothing else was present."""
        return not self.problems


# Per-user cache location, mirroring Slfx77.Multitool.Core.Caching.ApplicationCacheLocation.

def validate_application_id(value: str) -> None:
    """Reject identifiers that could redirect, alias or prevent creation of a child directory."""
    if not isinstance(value, str) or not value.strip():
        raise ValueError("Application cache identities cannot be empty or whitespace.")
    if len(value) > 64 or value[0] not in _ID_INITIAL or any(character not in _ID_CHARACTERS for character in value):
        raise ValueError("Application cache identities require 1 to 64 ASCII letters, digits, hyphens or underscores, "
                         "beginning with a letter or digit.")
    upper = value.upper()
    if upper in ("CON", "PRN", "AUX", "NUL") or (
            len(upper) == 4 and upper[:3] in ("COM", "LPT") and "1" <= upper[3] <= "9"):
        raise ValueError("Application cache identities cannot use reserved device names.")


def is_path_fully_qualified(path: str, system: str | None = None) -> bool:
    """Mirror .NET Path.IsPathFullyQualified for Windows ("win32") or Unix (anything else)."""
    system = host_system() if system is None else system
    if system == "win32":
        if len(path) < 2:
            return False
        if path[0] in "\\/":
            return path[1] == "?" or path[1] in "\\/"
        return len(path) >= 3 and path[1] == ":" and path[2] in "\\/" and path[0].isascii() and path[0].isalpha()
    return path.startswith("/")


def host_system() -> str:
    """Return "win32", "darwin", "linux" or the raw sys.platform value for other systems."""
    if sys.platform.startswith("linux"):
        return "linux"
    return sys.platform


def application_cache_directory(application_id: str, category: str, *, system: str | None = None,
                                environ: Mapping[str, str] | None = None, user_profile: str | None = None,
                                local_application_data: str | None = None) -> str:
    """Return the path ApplicationCacheLocation.GetDirectory(applicationId, category) returns, creating nothing.

    Windows uses the LocalAppData known folder, macOS ~/Library/Caches and Linux XDG_CACHE_HOME when it is a
    nonblank absolute path, otherwise ~/.cache; each is followed by Slfx77/<applicationId>/<category>. The
    keyword arguments are test seams standing in for the platform and for Environment.GetFolderPath results.
    """
    validate_application_id(application_id)
    validate_application_id(category)
    system = host_system() if system is None else system
    environ = os.environ if environ is None else environ
    join = ntpath.join if system == "win32" else posixpath.join
    if system == "win32":
        root = _windows_local_application_data() if local_application_data is None else local_application_data
    elif system == "darwin":
        root = join(_unix_user_profile(environ) if user_profile is None else user_profile, "Library", "Caches")
    else:
        configured = environ.get("XDG_CACHE_HOME")
        if configured is not None and configured.strip() and is_path_fully_qualified(configured, system):
            root = configured
        else:
            root = join(_unix_user_profile(environ) if user_profile is None else user_profile, ".cache")
    if not root or not root.strip() or not is_path_fully_qualified(root, system):
        raise ToolError("No per-user application cache directory is available.")
    return join(root, VENDOR_SEGMENT, application_id, category)


def _unix_user_profile(environ: Mapping[str, str]) -> str:
    """Mirror Environment.GetFolderPath(UserProfile) on Unix: HOME, then passwd, then "/", verified readable."""
    home = environ.get("HOME") or ""
    if not home:
        try:
            import pwd
            home = pwd.getpwuid(os.getuid()).pw_dir
        except (ImportError, KeyError, OSError):
            home = ""
    if not home:
        home = "/"
    return home if os.access(home, os.R_OK) else ""


def _windows_local_application_data() -> str:
    """Return SHGetKnownFolderPath(FOLDERID_LocalAppData), which .NET uses, or an empty string on failure."""
    import ctypes
    from ctypes import wintypes

    class Guid(ctypes.Structure):
        """The Win32 GUID layout."""

        _fields_ = [("data1", wintypes.DWORD), ("data2", wintypes.WORD), ("data3", wintypes.WORD),
                    ("data4", ctypes.c_ubyte * 8)]

    folder = Guid(0xF1B32785, 0x6FBA, 0x4FCF, (ctypes.c_ubyte * 8)(0x9D, 0x55, 0x7B, 0x8E, 0x7F, 0x15, 0x70, 0x91))
    shell32 = ctypes.WinDLL("shell32")
    ole32 = ctypes.WinDLL("ole32")
    shell32.SHGetKnownFolderPath.argtypes = [ctypes.POINTER(Guid), wintypes.DWORD, wintypes.HANDLE,
                                             ctypes.POINTER(ctypes.c_void_p)]
    shell32.SHGetKnownFolderPath.restype = ctypes.c_long
    ole32.CoTaskMemFree.argtypes = [ctypes.c_void_p]
    ole32.CoTaskMemFree.restype = None
    buffer = ctypes.c_void_p()
    try:
        if shell32.SHGetKnownFolderPath(ctypes.byref(folder), 0, None, ctypes.byref(buffer)) != 0 or not buffer.value:
            return ""
        return ctypes.wstring_at(buffer.value)
    finally:
        ole32.CoTaskMemFree(buffer)


def default_tool_cache_directory() -> Path:
    """Return the per-user Multitool tool cache directory without creating it."""
    return Path(application_cache_directory(APPLICATION_ID, CACHE_CATEGORY))


# Runtime identifier, mirroring the C# table built from the OS and the process architecture.

def process_architecture() -> str:
    """Return x64, x86, arm64, arm or the raw machine name for this Python process."""
    if sys.platform == "win32":
        value = sysconfig.get_platform()
        return {"win-amd64": "x64", "win-arm64": "arm64", "win32": "x86"}.get(value, value)
    machine = platform_module.machine().lower()
    wide = struct.calcsize("P") == 8
    if machine in ("x86_64", "amd64", "x64"):
        return "x64" if wide else "x86"
    if machine in ("arm64", "aarch64"):
        return "arm64" if wide else "arm"
    return machine


def current_rid(*, system: str | None = None, architecture: str | None = None) -> str | None:
    """Return win-x64, linux-x64 or osx-x64 for this process, or None when no pinned payload runs here."""
    system = host_system() if system is None else system
    architecture = process_architecture() if architecture is None else architecture
    if system == "win32":
        return "win-x64" if architecture in ("x64", "arm64") else None
    if system == "darwin":
        return "osx-x64" if architecture in ("x64", "arm64") else None
    if system == "linux":
        return "linux-x64" if architecture == "x64" else None
    return None


# Pin parsing.

def _reject_duplicate_keys(pairs: list[tuple[str, object]]) -> dict:
    """Refuse JSON objects that repeat a key, which json.loads would otherwise resolve silently."""
    result: dict = {}
    for key, value in pairs:
        if key in result:
            raise PinError(f"Duplicate JSON key in the pin: {key}")
        result[key] = value
    return result


def _field(document: Mapping, key: str, kind: type, context: str):
    """Return a required field of an exact JSON type (booleans never pass for integers)."""
    if key not in document:
        raise PinError(f"{context} is missing '{key}'.")
    value = document[key]
    if type(value) is not kind:
        raise PinError(f"{context} field '{key}' must be a {kind.__name__}.")
    return value


def validate_relative_path(path: str) -> tuple[str, ...]:
    """Return the parts of a safe relative forward-slash path, rejecting anything that could escape or alias."""
    if not path or any(ord(character) < 32 or character in "\\:*?\"<>|" for character in path):
        raise IntegrityError(f"Unsafe path: {path!r}")
    if path.startswith("/"):
        raise IntegrityError(f"Absolute path: {path!r}")
    parts = tuple(path.split("/"))
    if any(part in ("", ".", "..") for part in parts):
        raise IntegrityError(f"Path escapes or is not normalized: {path!r}")
    return parts


def parse_pin(document: Mapping) -> Pin:
    """Validate a decoded pin document and return its typed form."""
    if not isinstance(document, Mapping):
        raise PinError("The pin must be a JSON object.")
    if _field(document, "schemaVersion", int, _PIN_CONTEXT) != 1:
        raise PinError("Only pin schemaVersion 1 is supported.")
    tool = _field(document, "tool", str, _PIN_CONTEXT)
    if tool != TOOL_ID:
        raise PinError(f"The pin describes '{tool}', not '{TOOL_ID}'.")
    version = _field(document, "version", str, _PIN_CONTEXT)
    if not _VERSION.fullmatch(version) or ".." in version:
        raise PinError(f"The pinned version is not a safe directory name: {version!r}")
    tag = _field(document, "tag", str, _PIN_CONTEXT)
    commit = _field(document, "commit", str, _PIN_CONTEXT)
    if not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise PinError("The pinned commit must be a full lowercase SHA-1.")
    platforms_document = _field(document, "platforms", dict, _PIN_CONTEXT)
    if not platforms_document:
        raise PinError("The pin lists no platforms.")
    platforms: dict[str, PlatformPin] = {}
    for rid, entry in platforms_document.items():
        if rid not in SUPPORTED_PLATFORMS:
            raise PinError(f"Unknown runtime identifier in the pin: {rid}")
        platforms[rid] = _parse_platform(rid, entry)
    return Pin(tool, version, tag, commit, platforms)


def _parse_platform(rid: str, entry: object) -> PlatformPin:
    """Validate one platform entry: archive identity, download URL and the exact member table."""
    context = f"Platform {rid}"
    if not isinstance(entry, Mapping):
        raise PinError(f"{context} must be a JSON object.")
    archive = _field(entry, "archive", str, context)
    if not _ARCHIVE_NAME.fullmatch(archive) or not archive.endswith((".zip", ".tar.xz")):
        raise PinError(f"{context} archive must be a plain .zip or .tar.xz file name: {archive!r}")
    url = _field(entry, "url", str, context)
    parsed = urllib.parse.urlsplit(url)
    if parsed.scheme != "https" or parsed.netloc != "github.com" or not parsed.path.endswith("/" + archive):
        raise PinError(f"{context} url must be an https://github.com/ URL ending in the archive name.")
    size = _field(entry, "bytes", int, context)
    digest = _field(entry, "sha256", str, context)
    if size <= 0 or not _SHA256.fullmatch(digest):
        raise PinError(f"{context} needs a positive byte count and a lowercase SHA-256.")
    asset_id = entry.get("assetId")
    if asset_id is not None and type(asset_id) is not int:
        raise PinError(f"{context} assetId must be an integer when present.")
    members = _parse_members(_field(entry, "members", dict, context), context)
    return PlatformPin(rid, archive, url, size, digest, members, asset_id)


def _parse_members(document: Mapping, context: str) -> tuple[Member, ...]:
    """Validate a member table: safe unique paths, digests, sizes and exactly one executable."""
    members: list[Member] = []
    folded: set[str] = set()
    for path, member in document.items():
        member_context = f"{context} member {path}"
        try:
            validate_relative_path(path)
        except IntegrityError as error:
            raise PinError(f"{member_context}: {error}") from None
        if path.casefold() in folded:
            raise PinError(f"{member_context} collides with another member when case is ignored.")
        folded.add(path.casefold())
        if not isinstance(member, Mapping):
            raise PinError(f"{member_context} must be a JSON object.")
        member_bytes = _field(member, "bytes", int, member_context)
        member_digest = _field(member, "sha256", str, member_context)
        executable = _field(member, "executable", bool, member_context)
        if member_bytes < 0 or not _SHA256.fullmatch(member_digest):
            raise PinError(f"{member_context} needs a nonnegative byte count and a lowercase SHA-256.")
        members.append(Member(path, member_bytes, member_digest, executable))
    if not members or sum(member.executable for member in members) != 1:
        raise PinError(f"{context} must mark exactly one member executable.")
    directories = _ancestor_directories(members)
    for member in members:
        if member.path in directories:
            raise PinError(f"{context} member {member.path} is also used as a directory.")
    return tuple(members)


def load_pin(path: str | os.PathLike | None = None) -> Pin:
    """Read and validate gltf-validator.json (by default the file beside this script)."""
    source = PIN_PATH if path is None else Path(path)
    try:
        document = json.loads(Path(source).read_bytes().decode("utf-8"), object_pairs_hook=_reject_duplicate_keys)
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as error:
        raise PinError(f"Cannot read the pin {source}: {error}") from None
    return parse_pin(document)


def _platform(pin: Pin, rid: str) -> PlatformPin:
    """Return one platform or explain which identifiers the pin supports."""
    if rid not in pin.platforms:
        raise ToolError(f"The pin has no payload for '{rid}'; supported: {', '.join(sorted(pin.platforms))}.")
    return pin.platforms[rid]


def layout(pin: Pin, rid: str, cache_root: str | os.PathLike | None = None) -> Layout:
    """Return the payload, receipt and archive-cache paths for one runtime identifier, creating nothing.

    cache_root replaces the directory ApplicationCacheLocation.GetDirectory("Multitool", "tool-cache") returns.
    """
    platform = _platform(pin, rid)
    tool_cache = default_tool_cache_directory() if cache_root is None else Path(os.path.abspath(cache_root))
    tool_directory = tool_cache / TOOL_ID
    version_directory = tool_directory / pin.version
    payload = version_directory / rid
    archives = tool_directory / "archives"
    return Layout(tool_cache, version_directory, payload, version_directory / (rid + RECEIPT_SUFFIX), archives,
                  archives / platform.archive, payload.joinpath(*platform.executable.path.split("/")))


# Hashing and verification.

def _hash_file(path: str | os.PathLike) -> tuple[int, str]:
    """Return the length and SHA-256 of a file, streaming it."""
    digest = hashlib.sha256()
    size = 0
    with open(path, "rb") as stream:
        while chunk := stream.read(COPY_BUFFER_BYTES):
            size += len(chunk)
            digest.update(chunk)
    return size, digest.hexdigest()


def _ancestor_directories(members: Iterable[Member]) -> set[str]:
    """Return every directory implied by the members' relative paths."""
    directories: set[str] = set()
    for member in members:
        parts = member.path.split("/")
        for index in range(1, len(parts)):
            directories.add("/".join(parts[:index]))
    return directories


def _verify_tree(directory: Path, platform: PlatformPin) -> list[str]:
    """Return every difference between a directory and the pinned members; an empty list means it verifies."""
    try:
        information = os.lstat(directory)
    except FileNotFoundError:
        return [f"payload directory is missing: {directory}"]
    except OSError as error:
        return [f"payload directory cannot be read: {directory}: {error}"]
    if not stat.S_ISDIR(information.st_mode):
        return [f"payload path is not a directory: {directory}"]
    problems = _unexpected_entries(directory, platform)
    for member in platform.members:
        problem = _member_problem(directory, member)
        if problem is not None:
            problems.append(problem)
    return problems


def _walk_relative(directory: Path):
    """Yield (root, forward-slash prefix, subdirectories, files) for a walk that never follows links."""
    for root, subdirectories, files in os.walk(directory, followlinks=False):
        relative_root = Path(root).relative_to(directory).as_posix()
        yield root, ("" if relative_root == "." else relative_root + "/"), subdirectories, files


def _unexpected_entries(directory: Path, platform: PlatformPin) -> list[str]:
    """Report every link, directory or file in a payload directory that the pin does not account for."""
    problems: list[str] = []
    expected = {member.path for member in platform.members}
    directories = _ancestor_directories(platform.members)
    for root, prefix, subdirectories, files in _walk_relative(directory):
        for name in sorted(subdirectories):
            if os.path.islink(os.path.join(root, name)):
                problems.append(f"unexpected link: {prefix}{name}")
            elif prefix + name not in directories:
                problems.append(f"unexpected directory: {prefix}{name}/")
        problems.extend(f"unexpected file: {prefix}{name}" for name in sorted(files) if prefix + name not in expected)
    return problems


def _member_problem(directory: Path, member: Member) -> str | None:
    """Return why one pinned member is missing or differs, or None when it verifies."""
    path = directory.joinpath(*member.path.split("/"))
    try:
        information = os.lstat(path)
    except FileNotFoundError:
        return f"missing member: {member.path}"
    if not stat.S_ISREG(information.st_mode):
        return f"member is not a regular file: {member.path}"
    if information.st_size != member.bytes:
        return f"size mismatch: {member.path} is {information.st_size} bytes, pinned {member.bytes}"
    size, digest = _hash_file(path)
    if size != member.bytes or digest != member.sha256:
        return f"SHA-256 mismatch: {member.path} is {digest}, pinned {member.sha256}"
    if member.executable and os.name == "posix" and not information.st_mode & stat.S_IXUSR:
        return f"executable bit missing: {member.path}"
    return None


def verify(pin: Pin | None = None, rid: str | None = None, *, cache_root: str | os.PathLike | None = None) -> VerifyResult:
    """Re-hash a restored payload against the pin without modifying it."""
    pin = load_pin() if pin is None else pin
    rid = _require_rid(rid)
    paths = layout(pin, rid, cache_root)
    return VerifyResult(rid, paths.payload, paths.receipt, tuple(_verify_tree(paths.payload, _platform(pin, rid))))


def _require_rid(rid: str | None) -> str:
    """Return the requested runtime identifier or the current one, refusing unsupported hosts."""
    if rid is not None:
        return rid
    detected = current_rid()
    if detected is None:
        raise ToolError(f"No pinned payload runs on {host_system()} {process_architecture()}; "
                        f"pass --platform to name one of {', '.join(SUPPORTED_PLATFORMS)}.")
    return detected


# Restoration.

def _read_capped(stream, limit: int) -> bytes:
    """Read at most limit + 1 bytes so an oversized input is detected without reading all of it."""
    chunks: list[bytes] = []
    total = 0
    while total <= limit:
        chunk = stream.read(min(COPY_BUFFER_BYTES, limit + 1 - total))
        if not chunk:
            break
        chunks.append(chunk)
        total += len(chunk)
    return b"".join(chunks)


def _check_archive_bytes(data: bytes, platform: PlatformPin, origin: str) -> None:
    """Refuse an archive whose length or SHA-256 differs from the pin; nothing is extracted before this."""
    if len(data) != platform.bytes:
        raise IntegrityError(f"Archive {origin} is {len(data)}{'+' if len(data) > platform.bytes else ''} bytes; "
                             f"the pin requires {platform.bytes}.")
    digest = hashlib.sha256(data).hexdigest()
    if digest != platform.sha256:
        raise IntegrityError(f"Archive {origin} has SHA-256 {digest}; the pin requires {platform.sha256}.")


def _read_verified_archive(path: Path, platform: PlatformPin) -> bytes:
    """Read an archive into memory once and verify it, so the verified bytes are the extracted bytes."""
    try:
        with open(path, "rb") as stream:
            data = _read_capped(stream, platform.bytes)
    except OSError as error:
        raise ToolError(f"Cannot read archive {path}: {error}") from None
    _check_archive_bytes(data, platform, str(path))
    return data


def _open_url(request: urllib.request.Request, timeout: float):
    """Open an HTTPS request; tests replace this function to prove no network access happens."""
    return urllib.request.urlopen(request, timeout=timeout)


def _download(platform: PlatformPin) -> bytes:
    """Download the pinned archive over HTTPS into memory and verify it before anything uses it."""
    request = urllib.request.Request(platform.url, headers={"User-Agent": "Multitool-gltf-validator-tool/1"})
    try:
        with _open_url(request, DOWNLOAD_TIMEOUT) as response:
            final = urllib.parse.urlsplit(response.geturl())
            if final.scheme != "https":
                raise IntegrityError(f"The download was redirected to a non-HTTPS URL: {response.geturl()}")
            data = _read_capped(response, platform.bytes)
    except OSError as error:
        raise ToolError(f"Cannot download {platform.url}: {error}. Use --archive FILE or --adopt DIR offline.") from None
    _check_archive_bytes(data, platform, platform.url)
    return data


def _write_atomically(path: Path, data: bytes) -> None:
    """Write a file through a unique temporary sibling and an atomic replace."""
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(f".{path.name}.{secrets.token_hex(6)}.partial")
    try:
        with open(temporary, "xb") as output:
            output.write(data)
        os.replace(temporary, path)
    finally:
        if temporary.exists():
            temporary.unlink()


def _write_member(source, target: Path, member: Member) -> None:
    """Stream one member to a new file, bounded by and verified against its pinned size and SHA-256."""
    target.parent.mkdir(parents=True, exist_ok=True)
    digest = hashlib.sha256()
    total = 0
    with open(target, "xb") as output:
        while True:
            chunk = source.read(min(COPY_BUFFER_BYTES, member.bytes + 1 - total))
            if not chunk:
                break
            total += len(chunk)
            if total > member.bytes:
                raise IntegrityError(f"Member {member.path} exceeds its pinned {member.bytes} bytes.")
            digest.update(chunk)
            output.write(chunk)
    if total != member.bytes:
        raise IntegrityError(f"Member {member.path} is {total} bytes; the pin requires {member.bytes}.")
    if digest.hexdigest() != member.sha256:
        raise IntegrityError(f"Member {member.path} has SHA-256 {digest.hexdigest()}; the pin requires {member.sha256}.")
    if member.executable and os.name == "posix":
        os.chmod(target, 0o755)


def _entry_path(name: str, is_directory: bool) -> str:
    """Normalize an archive entry name, rejecting absolute, drive-qualified, backslash and parent paths."""
    candidate = name[:-1] if is_directory and name.endswith("/") else name
    try:
        validate_relative_path(candidate)
    except IntegrityError as error:
        raise IntegrityError(f"Archive entry escapes the payload directory: {error}") from None
    return candidate


class _EntryChecker:
    """Match archive entries to the pinned members exactly: no extra, missing, duplicate or unsafe entries."""

    def __init__(self, platform: PlatformPin) -> None:
        """Index the pinned members and the directories they imply."""
        self._expected = {member.path: member for member in platform.members}
        self._directories = _ancestor_directories(platform.members)
        self._seen: set[str] = set()

    def directory(self, name: str) -> None:
        """Accept a directory entry only when a pinned member lives beneath it."""
        path = _entry_path(name, True)
        if path not in self._directories:
            raise IntegrityError(f"Archive contains an unpinned directory: {name}")

    def file(self, name: str, size: int) -> Member:
        """Return the pinned member for a regular-file entry after checking its declared size."""
        path = _entry_path(name, False)
        member = self._expected.get(path)
        if member is None:
            raise IntegrityError(f"Archive contains an unpinned member: {name}")
        if path in self._seen:
            raise IntegrityError(f"Archive contains member {name} more than once.")
        if size != member.bytes:
            raise IntegrityError(f"Archive member {name} declares {size} bytes; the pin requires {member.bytes}.")
        self._seen.add(path)
        return member

    def finish(self) -> None:
        """Refuse an archive that lacks any pinned member."""
        missing = sorted(set(self._expected) - self._seen)
        if missing:
            raise IntegrityError(f"Archive lacks pinned members: {', '.join(missing)}")


def _extract_zip(data: bytes, staging: Path, platform: PlatformPin) -> None:
    """Check every zip entry against the pin, then stream each member into the staging directory."""
    checker = _EntryChecker(platform)
    try:
        with zipfile.ZipFile(io.BytesIO(data)) as archive:
            planned: list[tuple[zipfile.ZipInfo, Member]] = []
            for info in archive.infolist():
                mode = info.external_attr >> 16
                kind = stat.S_IFMT(mode)
                if info.flag_bits & 0x1:
                    raise IntegrityError(f"Archive member {info.filename} is encrypted.")
                if info.is_dir():
                    if kind not in (0, stat.S_IFDIR):
                        raise IntegrityError(f"Archive entry {info.filename} is not a plain directory.")
                    checker.directory(info.filename)
                    continue
                if kind not in (0, stat.S_IFREG):
                    raise IntegrityError(f"Archive entry {info.filename} is a link or special file.")
                planned.append((info, checker.file(info.filename, info.file_size)))
            checker.finish()
            for info, member in planned:
                with archive.open(info) as source:
                    _write_member(source, staging.joinpath(*member.path.split("/")), member)
    except (zipfile.BadZipFile, RuntimeError, EOFError) as error:
        raise IntegrityError(f"The zip archive cannot be read: {error}") from None


def _extract_tar(data: bytes, staging: Path, platform: PlatformPin) -> None:
    """Check every tar entry against the pin, then stream each member into the staging directory."""
    checker = _EntryChecker(platform)
    try:
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:xz") as archive:
            planned: list[tuple[tarfile.TarInfo, Member]] = []
            for info in archive.getmembers():
                if info.isdir():
                    checker.directory(info.name)
                elif info.isfile():
                    planned.append((info, checker.file(info.name, info.size)))
                else:
                    raise IntegrityError(f"Archive entry {info.name} is a link or special file.")
            checker.finish()
            for info, member in planned:
                source = archive.extractfile(info)
                if source is None:
                    raise IntegrityError(f"Archive member {info.name} has no data.")
                with source:
                    _write_member(source, staging.joinpath(*member.path.split("/")), member)
    except (tarfile.TarError, EOFError) as error:
        raise IntegrityError(f"The tar.xz archive cannot be read: {error}") from None


def _adopt(source: Path, staging: Path, platform: PlatformPin) -> tuple[str, ...]:
    """Copy exactly the pinned members from an existing directory, returning the non-member paths ignored."""
    if not source.is_dir():
        raise ToolError(f"--adopt needs an existing directory: {source}")
    expected = {member.path for member in platform.members}
    directories = _ancestor_directories(platform.members)
    ignored: list[str] = []
    for root, prefix, subdirectories, files in _walk_relative(source):
        kept = [name for name in sorted(subdirectories)
                if prefix + name in directories and not os.path.islink(os.path.join(root, name))]
        ignored.extend(prefix + name + "/" for name in sorted(subdirectories) if name not in kept)
        subdirectories[:] = kept
        ignored.extend(prefix + name for name in sorted(files) if prefix + name not in expected)
    for member in platform.members:
        path = source.joinpath(*member.path.split("/"))
        try:
            information = os.lstat(path)
        except FileNotFoundError:
            raise IntegrityError(f"The adopted directory lacks pinned member {member.path}.") from None
        if not stat.S_ISREG(information.st_mode):
            raise IntegrityError(f"Adopted member {member.path} is not a regular file.")
        if information.st_size != member.bytes:
            raise IntegrityError(f"Adopted member {member.path} is {information.st_size} bytes; "
                                 f"the pin requires {member.bytes}.")
        with open(path, "rb") as stream:
            _write_member(stream, staging.joinpath(*member.path.split("/")), member)
    return tuple(sorted(ignored))


def _enclosing_work_trees(start: Path) -> list[Path]:
    """Return every Git work tree (including superprojects) that contains a path."""
    roots = []
    for directory in (start, *start.parents):
        if (directory / ".git").exists():
            roots.append(directory)
    return roots


def _refuse_work_tree_destination(tool_cache: Path) -> None:
    """Refuse to place the payload inside a Git work tree that contains this script."""
    destination = Path(os.path.abspath(tool_cache))
    for root in _enclosing_work_trees(Path(__file__).resolve().parent):
        try:
            destination.relative_to(root)
        except ValueError:
            continue
        raise ToolError(f"Refusing to restore into the Git work tree {root}; the payload must never be committed. "
                        f"Omit --cache-root to use the per-user cache.")


def _install(staging: Path, target: Path, platform: PlatformPin) -> tuple[str, tuple[str, ...]]:
    """Move a verified staging directory into place, replacing an invalid payload when one exists."""
    if not os.path.lexists(target):
        try:
            os.rename(staging, target)
            return "restored", ()
        except OSError as error:
            if os.path.lexists(target) and not _verify_tree(target, platform):
                return "unchanged", ("another restore installed a verified payload concurrently",)
            raise ToolError(f"Cannot move the verified payload into {target}: {error}") from None
    retired = target.with_name(f".{target.name}.retired-{secrets.token_hex(6)}")
    try:
        os.rename(target, retired)
    except OSError as error:
        raise ToolError(f"The existing payload at {target} failed verification but cannot be moved aside ({error}). "
                        f"A running gltf_validator may hold it open; stop it and run restore again.") from None
    try:
        os.rename(staging, target)
    except OSError as error:
        try:
            os.rename(retired, target)
        except OSError:
            pass
        raise ToolError(f"Cannot move the verified payload into {target}: {error}") from None
    shutil.rmtree(retired, ignore_errors=True)
    if os.path.lexists(retired):
        return "replaced", (f"the previous invalid payload could not be deleted and remains at {retired}",)
    return "replaced", ()


def _write_receipt(paths: Layout, pin: Pin, platform: PlatformPin, source: str, location: str | None,
                   ignored: Sequence[str], archive_verified: bool) -> None:
    """Record how the payload was restored, beside (never inside) the payload directory."""
    receipt = {
        "schemaVersion": 1,
        "tool": pin.tool,
        "version": pin.version,
        "platform": platform.rid,
        "payloadDirectory": platform.rid,
        "restoredAt": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "source": source,
        "sourceLocation": location,
        "archive": platform.archive,
        "archiveSha256": platform.sha256 if archive_verified else None,
        "members": {member.path: member.sha256 for member in platform.members},
        "ignored": list(ignored),
    }
    _write_atomically(paths.receipt, (json.dumps(receipt, indent=2) + "\n").encode("utf-8"))


def restore(pin: Pin | None = None, rid: str | None = None, *, archive: str | os.PathLike | None = None,
            adopt: str | os.PathLike | None = None, offline: bool = False,
            cache_root: str | os.PathLike | None = None) -> RestoreResult:
    """Restore the pinned payload for one runtime identifier into the per-user tool cache.

    Sources in precedence order: an explicit archive (verified before extraction), an adopted directory (exactly
    the pinned members are copied; anything else is reported and ignored), the cached archive, then an HTTPS
    download unless offline. An existing payload that verifies is left unchanged; one that fails is replaced.
    """
    pin = load_pin() if pin is None else pin
    rid = _require_rid(rid)
    platform = _platform(pin, rid)
    if archive is not None and adopt is not None:
        raise ToolError("--archive and --adopt name competing sources; pass only one.")
    paths = layout(pin, rid, cache_root)
    _refuse_work_tree_destination(paths.tool_cache)
    if os.path.lexists(paths.payload) and not _verify_tree(paths.payload, platform):
        return RestoreResult(rid, "unchanged", "existing", None, paths.payload, paths.receipt)
    notes: list[str] = []
    if adopt is not None:
        if not Path(adopt).is_dir():
            raise ToolError(f"--adopt needs an existing directory: {adopt}")
        source, location, data = "adopt", os.path.abspath(adopt), None
    else:
        source, location, data = _acquire_archive(paths, platform, archive, offline, notes)
    action, ignored = _stage_and_install(paths, platform, data, None if adopt is None else Path(adopt), notes)
    if source in ("archive", "download"):
        cached = paths.archive.is_file() and _hash_file(paths.archive) == (platform.bytes, platform.sha256)
        if not cached:
            _write_atomically(paths.archive, data)
    if action != "unchanged":
        _write_receipt(paths, pin, platform, source, location, ignored, data is not None)
    return RestoreResult(rid, action, source, location, paths.payload, paths.receipt, ignored, tuple(notes))


def _acquire_archive(paths: Layout, platform: PlatformPin, archive: str | os.PathLike | None, offline: bool,
                     notes: list[str]) -> tuple[str, str, bytes]:
    """Return (source, location, verified bytes) from an explicit archive, the archive cache or a download."""
    if archive is not None:
        return "archive", os.path.abspath(archive), _read_verified_archive(Path(archive), platform)
    if paths.archive.is_file():
        try:
            return "cache", str(paths.archive), _read_verified_archive(paths.archive, platform)
        except IntegrityError as error:
            if offline:
                raise ToolError(f"The cached archive failed verification and --offline forbids a download: "
                                f"{error}") from None
            notes.append(f"discarded a cached archive that failed verification: {error}")
            paths.archive.unlink()
    if offline:
        raise ToolError(f"No verified archive is cached at {paths.archive} and --offline forbids a download; "
                        f"pass --archive FILE or --adopt DIR.")
    return "download", platform.url, _download(platform)


def _stage_and_install(paths: Layout, platform: PlatformPin, data: bytes | None, adopt: Path | None,
                       notes: list[str]) -> tuple[str, tuple[str, ...]]:
    """Extract or copy into a temporary sibling, verify it, then rename it into place.

    On failure the staging directory and every directory this call created are removed again.
    """
    created = [directory for directory in (paths.version_directory, *paths.version_directory.parents)
               if not os.path.lexists(directory)]
    paths.version_directory.mkdir(parents=True, exist_ok=True)
    staging = Path(tempfile.mkdtemp(prefix=f".{platform.rid}.staging-", dir=paths.version_directory))
    ignored: tuple[str, ...] = ()
    try:
        if data is None:
            ignored = _adopt(adopt, staging, platform)
        elif platform.archive_format == "zip":
            _extract_zip(data, staging, platform)
        else:
            _extract_tar(data, staging, platform)
        problems = _verify_tree(staging, platform)
        if problems:
            raise IntegrityError("The staged payload failed verification: " + "; ".join(problems))
        action, install_notes = _install(staging, paths.payload, platform)
        notes.extend(install_notes)
        return action, ignored
    except BaseException:
        shutil.rmtree(staging, ignore_errors=True)
        _remove_created(created)
        raise
    finally:
        if os.path.lexists(staging):
            shutil.rmtree(staging, ignore_errors=True)


def _remove_created(created: Sequence[Path]) -> None:
    """Remove directories a failed restore created, deepest first, stopping at the first one still in use."""
    for directory in created:
        try:
            directory.rmdir()
        except OSError:
            return


# Lookup, mirroring KhronosGltfValidator.LocateAsync.

def clear_probe_cache() -> None:
    """Forget cached version probes and hashes, which are otherwise kept for the life of the process."""
    _PROBE_CACHE.clear()
    _HASH_CACHE.clear()


def _file_key(path: str) -> tuple[str, int, int]:
    """Key a cache entry by full path, length and last-write time."""
    information = os.stat(path)
    return os.path.abspath(path), information.st_size, information.st_mtime_ns


# Version probe process ownership, mirroring MediaProcessRunner as GltfValidatorVersionProbe configures it.

class _DiagnosticBuffer:
    """Keep a bounded prefix and rolling suffix of stderr while it is drained, like the C# ProcessDiagnosticBuffer.

    The C# buffer counts decoded characters; this one counts bytes and decodes each half on its own, so a character
    split at either boundary reads as U+FFFD. Everything past the limit is still read, so the writer never blocks.
    """

    def __init__(self, capacity: int = MAXIMUM_RETAINED_STDERR_BYTES) -> None:
        self._half = capacity // 2
        self._head = bytearray()
        self._tail = bytearray()
        self._total = 0

    def append(self, data: bytes) -> None:
        """Retain the first half of the capacity and the most recent half; count every byte."""
        self._total += len(data)
        room = self._half - len(self._head)
        if room > 0:
            self._head += data[:room]
            data = data[room:]
        if data:
            self._tail += data
            excess = len(self._tail) - self._half
            if excess > 0:
                del self._tail[:excess]

    def text(self) -> str:
        """Return the retained text, with an omission marker between prefix and suffix when bytes were dropped.

        The marker follows the C# wording but counts bytes: "[stderr truncated; N bytes omitted]".
        """
        omitted = self._total - len(self._head) - len(self._tail)
        marker = f"\n[stderr truncated; {omitted} bytes omitted]\n" if omitted > 0 else ""
        return self._head.decode("utf-8", errors="replace") + marker + self._tail.decode("utf-8", errors="replace")


@functools.cache
def _kernel32() -> types.SimpleNamespace:
    """Bind the kernel32 job-object and thread-snapshot functions once, on a private handle to the DLL."""
    import ctypes
    from ctypes import wintypes

    class IoCounters(ctypes.Structure):
        _fields_ = [(name, ctypes.c_ulonglong) for name in (
            "ReadOperationCount", "WriteOperationCount", "OtherOperationCount",
            "ReadTransferCount", "WriteTransferCount", "OtherTransferCount")]

    class BasicLimits(ctypes.Structure):
        _fields_ = [("PerProcessUserTimeLimit", ctypes.c_longlong), ("PerJobUserTimeLimit", ctypes.c_longlong),
                    ("LimitFlags", wintypes.DWORD), ("MinimumWorkingSetSize", ctypes.c_size_t),
                    ("MaximumWorkingSetSize", ctypes.c_size_t), ("ActiveProcessLimit", wintypes.DWORD),
                    ("Affinity", ctypes.c_size_t), ("PriorityClass", wintypes.DWORD),
                    ("SchedulingClass", wintypes.DWORD)]

    class ExtendedLimits(ctypes.Structure):
        _fields_ = [("BasicLimitInformation", BasicLimits), ("IoInfo", IoCounters),
                    ("ProcessMemoryLimit", ctypes.c_size_t), ("JobMemoryLimit", ctypes.c_size_t),
                    ("PeakProcessMemoryUsed", ctypes.c_size_t), ("PeakJobMemoryUsed", ctypes.c_size_t)]

    class ThreadEntry32(ctypes.Structure):
        _fields_ = [("dwSize", wintypes.DWORD), ("cntUsage", wintypes.DWORD), ("th32ThreadID", wintypes.DWORD),
                    ("th32OwnerProcessID", wintypes.DWORD), ("tpBasePri", wintypes.LONG),
                    ("tpDeltaPri", wintypes.LONG), ("dwFlags", wintypes.DWORD)]

    # A private WinDLL keeps these argtypes off ctypes.windll.kernel32, which other code in the process shares.
    dll = ctypes.WinDLL("kernel32", use_last_error=True)
    signatures = {
        "CreateJobObjectW": (wintypes.HANDLE, [ctypes.c_void_p, wintypes.LPCWSTR]),
        "SetInformationJobObject": (wintypes.BOOL, [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]),
        "AssignProcessToJobObject": (wintypes.BOOL, [wintypes.HANDLE, wintypes.HANDLE]),
        "TerminateJobObject": (wintypes.BOOL, [wintypes.HANDLE, wintypes.UINT]),
        "OpenProcess": (wintypes.HANDLE, [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]),
        "CreateToolhelp32Snapshot": (wintypes.HANDLE, [wintypes.DWORD, wintypes.DWORD]),
        "Thread32First": (wintypes.BOOL, [wintypes.HANDLE, ctypes.POINTER(ThreadEntry32)]),
        "Thread32Next": (wintypes.BOOL, [wintypes.HANDLE, ctypes.POINTER(ThreadEntry32)]),
        "OpenThread": (wintypes.HANDLE, [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]),
        "ResumeThread": (wintypes.DWORD, [wintypes.HANDLE]),
        "CloseHandle": (wintypes.BOOL, [wintypes.HANDLE]),
    }
    for name, (restype, argtypes) in signatures.items():
        function = getattr(dll, name)
        function.restype, function.argtypes = restype, argtypes
    return types.SimpleNamespace(dll=dll, ctypes=ctypes, ExtendedLimits=ExtendedLimits, ThreadEntry32=ThreadEntry32,
                                 invalid_handle=ctypes.c_void_p(-1).value)


def _create_kill_on_close_job():
    """Return a job handle whose members all end when it is terminated or closed, or None when none can be made."""
    api = _kernel32()
    job = api.dll.CreateJobObjectW(None, None)
    if not job:
        return None
    limits = api.ExtendedLimits()
    limits.BasicLimitInformation.LimitFlags = _JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    if not api.dll.SetInformationJobObject(job, _JOB_OBJECT_EXTENDED_LIMIT_INFORMATION, api.ctypes.byref(limits),
                                           api.ctypes.sizeof(limits)):
        api.dll.CloseHandle(job)
        return None
    return job


def _assign_to_job(job, pid: int) -> bool:
    """Place a live process in a job; False when Windows refuses."""
    api = _kernel32()
    process = api.dll.OpenProcess(_PROCESS_SET_QUOTA | _PROCESS_TERMINATE, False, pid)
    if not process:
        return False
    try:
        return bool(api.dll.AssignProcessToJobObject(job, process))
    finally:
        api.dll.CloseHandle(process)


def _wait_for_exit_without_reaping(pid: int) -> None:
    """Block until a child process exits, leaving it unreaped so its PID and process group ID stay reserved."""
    if _POSIX_EXIT_WATCH == "waitid":
        os.waitid(os.P_PID, pid, os.WEXITED | os.WNOWAIT)
        return
    queue = select.kqueue()
    try:
        event = select.kevent(pid, filter=select.KQ_FILTER_PROC, flags=select.KQ_EV_ADD | select.KQ_EV_ONESHOT,
                              fflags=select.KQ_NOTE_EXIT)
        try:
            received = queue.control([event], 1, None)
        except ProcessLookupError:
            # Already exited: as this process's unreaped child it still holds its PID and group ID.
            return
        # With room for an event, a failed registration is reported as an EV_ERROR event rather than raised.
        for item in received:
            if item.flags & select.KQ_EV_ERROR and item.data not in (0, errno.ESRCH):
                raise OSError(item.data, os.strerror(item.data))
    finally:
        queue.close()


def _resume_process(pid: int) -> None:
    """Resume every thread of a process created suspended; raise OSError when none could be resumed."""
    api = _kernel32()
    snapshot = api.dll.CreateToolhelp32Snapshot(_TH32CS_SNAPTHREAD, 0)
    if snapshot in (None, api.invalid_handle):
        raise api.ctypes.WinError(api.ctypes.get_last_error())
    resumed = 0
    try:
        entry = api.ThreadEntry32()
        entry.dwSize = api.ctypes.sizeof(entry)
        more = api.dll.Thread32First(snapshot, api.ctypes.byref(entry))
        while more:
            if entry.th32OwnerProcessID == pid:
                thread = api.dll.OpenThread(_THREAD_SUSPEND_RESUME, False, entry.th32ThreadID)
                if thread:
                    try:
                        if api.dll.ResumeThread(thread) != _RESUME_THREAD_FAILED:
                            resumed += 1
                    finally:
                        api.dll.CloseHandle(thread)
            entry.dwSize = api.ctypes.sizeof(entry)
            more = api.dll.Thread32Next(snapshot, api.ctypes.byref(entry))
    finally:
        api.dll.CloseHandle(snapshot)
    if resumed == 0:
        raise OSError(f"the suspended process {pid} could not be resumed")


class _ProbeProcess:
    """One `--version` process and everything it starts, drained under bounds and retired as a whole.

    Windows: the process is created suspended, placed in a kill-on-close job object and only then resumed, so every
    descendant is a job member before it can start another; retiring terminates the job. POSIX: the process leads a
    new session, so its descendants share its process group; the leader's exit is observed without reaping it
    (waitid(WNOWAIT), or a kqueue exit filter on macOS before Python 3.13) and the leader is reaped only after the
    group is signalled, so the group ID cannot have been reused. Unlike Process.Kill(true) in MediaProcessRunner, both
    also reach descendants whose parent has already exited, which is how an inherited pipe handle outlives the probe.
    Without a job (Windows refused to create or assign one) or a non-reaping exit watch (no supported platform lacks
    one), only the probe process itself is killed. The reader threads are daemons joined for at most
    PROBE_CLEANUP_GRACE, so a pipe held by a process outside the job or group cannot hang the caller.
    """

    def __init__(self, arguments: Sequence[str]) -> None:
        self._job = None
        self._signal_group = _WAIT_WITHOUT_REAPING
        self._failure: str | None = None
        self._stdout = bytearray()
        self._stderr = _DiagnosticBuffer()
        self._changed = threading.Event()
        self._exited = threading.Event()
        self._stdout_done = threading.Event()
        self._stderr_done = threading.Event()
        if os.name == "nt":
            self._process = self._start_windows(arguments)
        else:
            self._process = subprocess.Popen(arguments, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                                             stderr=subprocess.PIPE, bufsize=0, start_new_session=True)
        self._threads: list[threading.Thread] = []
        try:
            for target, name in ((self._drain_stdout, "stdout"), (self._drain_stderr, "stderr"),
                                 (self._watch_exit, "exit")):
                thread = threading.Thread(target=target, name=f"gltf-validator-probe-{name}", daemon=True)
                thread.start()
                self._threads.append(thread)
        except BaseException:
            self._abandon_start(len(self._threads))
            raise

    def _abandon_start(self, started: int) -> None:
        """Retire a probe whose threads did not all start; a started reader closes its own pipe at EOF."""
        self._retire()
        with contextlib.suppress(subprocess.TimeoutExpired):
            self._process.wait(PROBE_CLEANUP_GRACE)
        if started < 1:
            self._process.stdout.close()
        if started < 2:
            self._process.stderr.close()
        self._close_job()

    def __enter__(self) -> "_ProbeProcess":
        return self

    def __exit__(self, *exception) -> None:
        self.close()

    def _start_windows(self, arguments: Sequence[str]) -> subprocess.Popen:
        """Start the process suspended, assign it to a kill-on-close job, then resume it."""
        job = _create_kill_on_close_job()
        flags = _CREATE_NO_WINDOW | (_CREATE_SUSPENDED if job else 0)
        try:
            process = subprocess.Popen(arguments, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                                       stderr=subprocess.PIPE, bufsize=0, creationflags=flags)
        except BaseException:
            if job:
                _kernel32().dll.CloseHandle(job)
            raise
        if not job:
            return process
        try:
            assigned = _assign_to_job(job, process.pid)
            _resume_process(process.pid)
        except BaseException:
            # Includes an interrupt while the process is still suspended, which nothing else would ever end.
            _kernel32().dll.CloseHandle(job)
            with contextlib.suppress(OSError):
                process.kill()
            with contextlib.suppress(subprocess.TimeoutExpired):
                process.wait(PROBE_CLEANUP_GRACE)
            process.stdout.close()
            process.stderr.close()
            raise
        if assigned:
            self._job = job
        else:
            _kernel32().dll.CloseHandle(job)
        return process

    def _fail(self, problem: str) -> None:
        """Record the first pipe failure; collect() reports it."""
        if self._failure is None:
            self._failure = problem

    def _drain_stdout(self) -> None:
        """Capture stdout up to MAXIMUM_PROBE_STDOUT_BYTES; one byte more fails the probe and closes the pipe."""
        stream = self._process.stdout
        try:
            while chunk := stream.read(PIPE_READ_BYTES):
                if len(self._stdout) + len(chunk) > MAXIMUM_PROBE_STDOUT_BYTES:
                    self._fail(f"printed more than {MAXIMUM_PROBE_STDOUT_BYTES} bytes to stdout")
                    return
                self._stdout += chunk
        except OSError as error:
            self._fail(f"could not read its output: {error}")
        finally:
            stream.close()
            self._stdout_done.set()
            self._changed.set()

    def _drain_stderr(self) -> None:
        """Drain stderr to its end, retaining only the bounded prefix and suffix."""
        stream = self._process.stderr
        try:
            while chunk := stream.read(PIPE_READ_BYTES):
                self._stderr.append(chunk)
        except OSError as error:
            self._fail(f"could not read its output: {error}")
        finally:
            stream.close()
            self._stderr_done.set()
            self._changed.set()

    def _watch_exit(self) -> None:
        """Signal when the probe process exits; on POSIX without reaping it, so its group ID stays reserved."""
        try:
            if self._signal_group:
                try:
                    _wait_for_exit_without_reaping(self._process.pid)
                except ChildProcessError:
                    raise
                except OSError:
                    # The non-reaping watch failed; reaping below means the group may no longer be signalled.
                    self._signal_group = False
                    self._process.wait()
            else:
                self._process.wait()
        except ChildProcessError:
            pass
        finally:
            self._exited.set()
            self._changed.set()

    def collect(self, deadline: float, timeout: float) -> tuple[str, str]:
        """Wait for exit and the end of both pipes before the deadline; return (stdout, stderr) or raise ProbeFailure."""
        while True:
            self._changed.clear()
            if self._failure is not None:
                raise ProbeFailure(self._failure)
            if self._exited.is_set() and self._stdout_done.is_set() and self._stderr_done.is_set():
                return self._stdout.decode("utf-8", errors="replace"), self._stderr.text()
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                raise ProbeFailure(f"did not exit within {timeout:g} s")
            self._changed.wait(remaining)

    def _retire(self) -> None:
        """End the probe process and every process it started that the job or group still holds."""
        if os.name == "nt":
            if self._job is None or not _kernel32().dll.TerminateJobObject(self._job, 1):
                with contextlib.suppress(OSError):
                    self._process.kill()
        elif self._signal_group:
            with contextlib.suppress(ProcessLookupError, PermissionError):
                os.killpg(self._process.pid, signal.SIGKILL)
        elif not self._exited.is_set():
            # The watcher reaps here, so a leader it has already reaped is never signalled by PID.
            with contextlib.suppress(OSError):
                self._process.kill()

    def _close_job(self) -> None:
        """Close the job handle; kill-on-close ends any member still alive."""
        if self._job is not None:
            _kernel32().dll.CloseHandle(self._job)
            self._job = None

    def close(self) -> None:
        """Retire the tree, then wait for the threads and the process for at most PROBE_CLEANUP_GRACE in total.

        Retiring after a clean exit is deliberate: nothing the probe started outlives it.
        """
        self._retire()
        end = time.monotonic() + PROBE_CLEANUP_GRACE
        for thread in self._threads:
            thread.join(max(0.0, end - time.monotonic()))
        with contextlib.suppress(subprocess.TimeoutExpired):
            self._process.wait(max(0.0, end - time.monotonic()))
        self._close_job()


def run_version_probe(path: str, timeout: float) -> tuple[str, str]:
    """Run `<path> --version` under one deadline and return (stdout, stderr); the exit code is deliberately ignored.

    Mirrors GltfValidatorVersionProbe over MediaProcessRunner: stdout beyond MAXIMUM_PROBE_STDOUT_BYTES fails the probe,
    stderr keeps a bounded prefix and suffix while it is drained, and at the deadline, or on any failure, the process
    and every process it started are retired before the pipes are waited on for at most PROBE_CLEANUP_GRACE.
    """
    deadline = time.monotonic() + timeout
    try:
        probe = _ProbeProcess([path, "--version"])
    except (OSError, ValueError) as error:
        raise ProbeFailure(f"could not start: {error}") from None
    with probe:
        return probe.collect(deadline, timeout)


def _cached_version_probe(path: str, timeout: float) -> tuple[str, str]:
    """Run the default probe once per path, length and last-write time."""
    key = _file_key(path)
    if key not in _PROBE_CACHE:
        _PROBE_CACHE[key] = run_version_probe(path, timeout)
    return _PROBE_CACHE[key]


def _cached_hash(path: str) -> str:
    """Hash a file once per path, length and last-write time."""
    key = _file_key(path)
    if key not in _HASH_CACHE:
        _HASH_CACHE[key] = _hash_file(path)[1]
    return _HASH_CACHE[key]


def parse_version_banner(stderr: str, stdout: str) -> str | None:
    """Return the version from the banner, searching stderr first and then stdout."""
    for text in (stderr, stdout):
        match = VERSION_BANNER.search(text)
        if match:
            return match.group(1)
    return None


def locate(*, environment_variables: Sequence[str] = (DEFAULT_ENVIRONMENT_VARIABLE,), explicit_path: str | None = None,
           legacy_candidates: Sequence[str] = (), search_path: bool = True, require_pinned_version: bool = True,
           version_probe_timeout: float = DEFAULT_VERSION_PROBE_TIMEOUT,
           read_environment: Callable[[str], str | None] | None = None, path_variable: str | None = None,
           cache_root: str | os.PathLike | None = None, pin: Pin | None = None, rid=_UNSET,
           run_probe: Callable[[str, float], tuple[str, str]] | None = None) -> Lookup:
    """Find a validator: explicit path or first nonblank environment override, the per-user payload, legacy
    candidates, then PATH. An invalid override or payload stops the search instead of falling through.

    read_environment, path_variable, cache_root, pin, rid and run_probe are test seams; rid=None means the host
    has no pinned payload.
    """
    search = _Search(load_pin() if pin is None else pin, host_system(), [], require_pinned_version,
                     version_probe_timeout, run_probe)
    lookup = search.override(explicit_path, environment_variables,
                             os.environ.get if read_environment is None else read_environment)
    if lookup is not None:
        return lookup
    rid = current_rid() if rid is _UNSET else rid
    supported = rid is not None and rid in search.pin.platforms
    lookup = search.user_payload(rid, cache_root) if supported else search.unsupported_payload()
    if lookup is None:
        lookup = search.legacy(legacy_candidates)
    if lookup is not None:
        return lookup
    if not supported:
        return search.result(STATUS_UNSUPPORTED_PLATFORM,
                             f"No pinned glTF Validator payload runs on {search.system} {process_architecture()}; set "
                             f"{DEFAULT_ENVIRONMENT_VARIABLE} to a fully qualified validator executable.")
    if search_path:
        lookup = search.search_path(os.environ.get("PATH", "") if path_variable is None else path_variable)
        if lookup is not None:
            return lookup
    return search.result(STATUS_NOT_FOUND,
                         f"The glTF Validator {search.pin.version} was not found. Restore it with: {RESTORE_COMMAND}")


@dataclasses.dataclass
class _Search:
    """The state of one lookup: the pin, the probes recorded so far and the probe policy."""

    pin: Pin
    system: str
    probed: list[str]
    require_pinned_version: bool
    timeout: float
    run_probe: Callable[[str, float], tuple[str, str]] | None

    def result(self, status: str, problem: str | None, location: Location | None = None) -> Lookup:
        """Return a lookup carrying every probe recorded so far."""
        return Lookup(status, location, tuple(self.probed), problem)

    def override(self, explicit_path: str | None, names: Sequence[str],
                 read_environment: Callable[[str], str | None]) -> Lookup | None:
        """Step 1: the explicit path, else the first nonblank environment variable; never falls through."""
        chosen: tuple[str, str, str] | None = None
        if explicit_path is not None and explicit_path.strip():
            chosen = (SOURCE_EXPLICIT, "explicit validator path", explicit_path)
        else:
            for name in names:
                value = read_environment(name)
                if value is not None and value.strip():
                    chosen = (SOURCE_ENVIRONMENT, f"environment variable {name}", value)
                    break
                self.probed.append(f"{SOURCE_ENVIRONMENT} {name}: unset")
        if chosen is None:
            return None
        source, label, value = chosen
        if not is_path_fully_qualified(value, self.system):
            self.probed.append(f"{source} {value}: not fully qualified")
            return self.result(STATUS_OVERRIDE_INVALID,
                               f"The {label} must be a fully qualified path to the validator executable: {value}")
        if not os.path.isfile(value):
            self.probed.append(f"{source} {value}: missing")
            return self.result(STATUS_OVERRIDE_INVALID, f"The {label} does not name an existing file: {value}")
        return self.probe(value, source)

    def user_payload(self, rid: str, cache_root: str | os.PathLike | None) -> Lookup | None:
        """Step 2: the per-user payload, identified by the pinned executable hash; never falls through."""
        try:
            paths = layout(self.pin, rid, cache_root)
        except ToolError as error:
            self.probed.append(f"{SOURCE_USER_PAYLOAD}: {error}")
            return None
        if not os.path.lexists(paths.payload):
            self.probed.append(f"{SOURCE_USER_PAYLOAD} {paths.payload}: absent")
            return None
        executable = str(paths.executable)
        try:
            digest = _hash_file(executable)[1] if os.path.isfile(executable) else None
        except OSError:
            digest = None
        if digest != self.pin.platforms[rid].executable.sha256:
            self.probed.append(f"{SOURCE_USER_PAYLOAD} {paths.payload}: invalid")
            return self.result(STATUS_PAYLOAD_INVALID,
                               f"The per-user payload {executable} is missing or does not match the pinned SHA-256; "
                               f"repair it with: {RESTORE_COMMAND}")
        self.probed.append(f"{SOURCE_USER_PAYLOAD} {paths.payload}: found")
        return self.result(STATUS_FOUND, None, Location(executable, SOURCE_USER_PAYLOAD, self.pin.version, digest, True))

    def unsupported_payload(self) -> None:
        """Record that no pinned payload exists for this host, then continue with legacy candidates."""
        self.probed.append(f"{SOURCE_USER_PAYLOAD}: no pinned payload for {self.system} {process_architecture()}")

    def legacy(self, candidates: Sequence[str]) -> Lookup | None:
        """Step 3: the first fully qualified legacy candidate that exists."""
        for candidate in candidates:
            if not candidate or not is_path_fully_qualified(candidate, self.system):
                self.probed.append(f"{SOURCE_LEGACY} {candidate}: not fully qualified")
            elif not os.path.isfile(candidate):
                self.probed.append(f"{SOURCE_LEGACY} {candidate}: missing")
            else:
                return self.probe(candidate, SOURCE_LEGACY)
        return None

    def search_path(self, value: str) -> Lookup | None:
        """Step 4: the first fully qualified PATH directory holding the platform's executable name."""
        name = "gltf_validator.exe" if self.system == "win32" else "gltf_validator"
        for directory in value.split(";" if self.system == "win32" else ":"):
            if directory and is_path_fully_qualified(directory, self.system):
                candidate = os.path.join(directory, name)
                if os.path.isfile(candidate):
                    return self.probe(candidate, SOURCE_SEARCH_PATH)
        self.probed.append(f"{SOURCE_SEARCH_PATH} {name}: not on PATH")
        return None

    def probe(self, path: str, source: str) -> Lookup:
        """Identify an explicit, environment, legacy or PATH candidate by its version banner."""
        try:
            stdout, stderr = (self.run_probe or _cached_version_probe)(path, self.timeout)
        except ProbeFailure as error:
            self.probed.append(f"{source} {path}: probe failed")
            return self.result(STATUS_PROBE_FAILED, f"The version probe of {path} {error}.")
        version = parse_version_banner(stderr, stdout)
        if version is None:
            self.probed.append(f"{source} {path}: no version banner")
            return self.result(STATUS_PROBE_FAILED,
                               f"{path} did not print a 'glTF 2.0 Validator, version ...' banner for --version.")
        try:
            digest = _cached_hash(path)
        except OSError as error:
            self.probed.append(f"{source} {path}: unreadable")
            return self.result(STATUS_PROBE_FAILED, f"{path} cannot be hashed: {error}")
        location = Location(path, source, version, digest, version == self.pin.version)
        if not location.matches_pin and self.require_pinned_version:
            self.probed.append(f"{source} {path}: version {version}")
            return self.result(STATUS_VERSION_MISMATCH,
                               f"{path} reports version {version}; the pin requires {self.pin.version}.", location)
        self.probed.append(f"{source} {path}: found")
        return self.result(STATUS_FOUND, None, location)


# Command line.

def _parser() -> argparse.ArgumentParser:
    """Build the restore, locate and verify command line."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    commands = parser.add_subparsers(dest="command", required=True)
    restore_command = commands.add_parser("restore", help="restore the pinned payload into the per-user cache")
    restore_command.add_argument("--platform", choices=SUPPORTED_PLATFORMS, help=_PLATFORM_HELP)
    source = restore_command.add_mutually_exclusive_group()
    source.add_argument("--archive", metavar="FILE", help="a local copy of the pinned release archive")
    source.add_argument("--adopt", metavar="DIR", help="an existing directory holding the pinned members")
    restore_command.add_argument("--offline", action="store_true", help="never download")
    restore_command.add_argument("--cache-root", metavar="DIR", help=_CACHE_ROOT_HELP)
    locate_command = commands.add_parser("locate", help="find a validator the way the Media library does")
    locate_command.add_argument("--env", metavar="NAME", nargs="+", action="extend",
                                help=f"override variables in order (default: {DEFAULT_ENVIRONMENT_VARIABLE})")
    locate_command.add_argument("--json", action="store_true", help="print the lookup as JSON")
    locate_command.add_argument("--cache-root", metavar="DIR", help=_CACHE_ROOT_HELP)
    verify_command = commands.add_parser("verify", help="re-hash the restored payload")
    verify_command.add_argument("--platform", choices=SUPPORTED_PLATFORMS, help=_PLATFORM_HELP)
    verify_command.add_argument("--cache-root", metavar="DIR", help=_CACHE_ROOT_HELP)
    return parser


def _run_restore(arguments: argparse.Namespace) -> int:
    """Restore and print what happened, including every ignored non-member path."""
    result = restore(rid=arguments.platform, archive=arguments.archive, adopt=arguments.adopt,
                     offline=arguments.offline, cache_root=arguments.cache_root)
    origin = f", {result.source_location}" if result.source_location else ""
    print(f"{result.action}: {TOOL_ID} {result.rid} (source: {result.source}{origin})")
    print(f"payload: {result.payload}")
    print(f"receipt: {result.receipt}")
    for path in result.ignored:
        print(f"ignored non-member: {path}")
    for note in result.notes:
        print(f"note: {note}")
    return 0


def _run_verify(arguments: argparse.Namespace) -> int:
    """Re-hash the payload and print every problem found."""
    result = verify(rid=arguments.platform, cache_root=arguments.cache_root)
    print(f"{'verified' if result.ok else 'FAILED'}: {result.payload}")
    print(f"receipt: {result.receipt} ({'present' if result.receipt.is_file() else 'missing'})")
    for problem in result.problems:
        print(f"problem: {problem}")
    return 0 if result.ok else 1


def _run_locate(arguments: argparse.Namespace) -> int:
    """Look the validator up and print the lookup as text or JSON."""
    lookup = locate(environment_variables=arguments.env or (DEFAULT_ENVIRONMENT_VARIABLE,),
                    cache_root=arguments.cache_root)
    if arguments.json:
        print(json.dumps(lookup.to_json_dict(), indent=2))
        return 0 if lookup.status == STATUS_FOUND else 1
    print(f"status: {lookup.status}")
    if lookup.location is not None:
        print(f"executable: {lookup.location.executable_path}")
        print(f"source: {lookup.location.source}")
        print(f"version: {lookup.location.version} (matches pin: {str(lookup.location.matches_pin).lower()})")
        print(f"sha256: {lookup.location.sha256}")
    for entry in lookup.probed:
        print(f"probed: {entry}")
    if lookup.problem:
        print(f"problem: {lookup.problem}")
    return 0 if lookup.status == STATUS_FOUND else 1


def main(argv: Sequence[str] | None = None) -> int:
    """Run one subcommand; return 0 on success and 1 on any failure or unsuccessful lookup."""
    arguments = _parser().parse_args(argv)
    commands = {"restore": _run_restore, "verify": _run_verify, "locate": _run_locate}
    try:
        return commands[arguments.command](arguments)
    except ToolError as error:
        print(f"error: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
