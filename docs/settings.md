# Portable settings

Global preferences contain theme and display language only. `SettingsLocation`
uses Local Application Data on Windows, Library/Application Support on macOS,
and an absolute XDG_CONFIG_HOME or ~/.config on other platforms. It does not
change process culture or serialized machine identifiers.

`WorkflowSettingsStore` keeps workflow options in a separate, versioned JSON
file. Every write reads the current snapshot while holding a file lock, then
publishes through a sibling temporary file. Independent writers retain one
another's keys. A failed parse or oversized write leaves the old file intact.
Files are limited to 1 MiB; a contended writer waits up to five seconds.

The optional legacy-reader callback runs only when no portable file exists.
Even an empty import creates a file, so deleting a migrated value cannot restore
it on the next launch. The callback reads legacy storage; this layer never
deletes or modifies that storage. A failed import remains retryable. Restoring
legacy import deliberately requires removing or relocating the portable file.

NMT uses `NeversoftMultitool/workflow.json` for `BlenderPath`, `PlayerVolume`,
`MidiSoundFontPath`, and `FluidSynthLibraryPath`. The Windows adapter imports
recognized strings from HKCU/Software/NeversoftMultitool with read-only access.
Other platforms use the same portable options without registry access. Explicit
CLI paths retain their existing precedence; the saved Blender path remains
ahead of automatic discovery, and a stale explicit or saved path remains an
error. Workflow controls stay under Explore's Export and audio tools.

The application source audit found no other managed Windows-registry settings
access in the four applications. Existing app-specific file settings and future
registry adapters still require their own migration evidence.

Shared validation covers one-time import, deletion across later launches,
failed import retry, invalid/duplicate schemas, independent concurrent updates,
and failed-write preservation. Application tests separately verify the NMT
facade, explicit-path precedence, volume normalization, and an actual test-owned
Windows registry import. The registry test is an explicit non-Windows skip;
portable options run on every platform.
