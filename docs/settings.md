# Portable settings

Global preferences contain theme and display language only. `SettingsLocation`
uses Local Application Data on Windows, Library/Application Support on macOS,
and an absolute XDG_CONFIG_HOME or ~/.config on other platforms. It does not
change process culture or serialized machine identifiers.

## Settings page

`SettingsView` (WinUI) is the common settings page. An application opts into
each common section and adds its own, in the order added, before
`InitializeAsync`; adding later throws. Each section is a card with a level 2
heading under the page's level 1 title, in a 620-pixel scrolling column.

- `AddAppearance()`: the theme selector (`Settings.Theme`, choices
  `Settings.Theme.<mode>`).
- `AddLanguage()`: the display language selector and its note
  (`Settings.Language`, choices `Settings.Language.<culture>`).
- `AddThumbnailCache(ApplicationThumbnailCache)`: the thumbnail cache section
  (below).
- `AddSection(SettingsSection)`: an application section. The application binds
  its header and optional description with its own localization, so its strings
  stay in its own catalog; `Initialize`, `Refresh` and `Retire` run on the UI
  thread with the page's lifetime token.

Theme and language share one `PreferencesController`: preferences load once,
apply at once and save in selection order, and a page that shows only one of the
two still applies the saved other. A page with neither loads no preferences.
`preferences.json` and `PreferencesStore` (version 1) do not change. The host
calls `RefreshAsync` when Settings becomes the visible destination and drains
the page with `DisposeAsync` before releasing its localization controller or
cache owner. `ThemeLanguageSettings` remains as a wrapper (Appearance, Language
and `AdditionalContent` as an untitled block after them) with the same
automation identifiers, for applications that have not adopted the new page.
Its look changes: theme and language now sit in titled cards.

### Thumbnail cache section

The section shows the saved thumbnails' size and count against the limit, a
status line (unavailable, a failed action, Off, Full, Nearly full, then the
last successful action), the limit slider, Clear, the folder in a read-only
field and Open folder. The slider runs from Off to 16 GB in 16 MB steps (binary
units, 1,025 positions; arrows 16 MB, Page Up and Page Down 256 MB, Home and End
Off and 16 GB) and applies a new limit when the pointer releases the thumb,
750 ms after the last key or value change, or when focus leaves it. The slider
and Clear stay disabled until the first measurement shows the recorded limit.
One storage action runs at a time; a limit committed meanwhile replaces any
earlier pending one, and a Clear pressed during a limit change runs after it.
Starting an action discards a measurement still running. Clear removes saved
thumbnails and the application's registered companion stores and keeps the limit;
pictures on screen, previews and the loaders' bounded memory caches stay. Since
December 7, 2026 a loader keeps successful thumbnails in memory as well as
negative and declined results, within its entry and byte limits (1,024 entries /
32 MiB per loader by default): a tile releases its native bitmap when it scrolls
off, and a recycled tile is shown again from memory without a decode or a disk
read. Clear and Off therefore do not change a tile whose thumbnail is still in
memory; they take effect for it once the limits evict it or its source is
replaced or closed. A tile no longer in memory reads a saved thumbnail when
available; with Off, or when Full prevented saving it, the producer generates it
again. Nothing held in memory is written to disk by the loader. Open folder
creates the folder if needed and opens it in File
Explorer (`Launcher.LaunchFolderPathAsync` on Windows 10 1903 and later, else
`explorer.exe` with the folder as its only argument). Automation identifiers: `Settings.ThumbnailCache`,
`.Usage`, `.Status`, `.Limit`, `.LimitValue`, `.Clear`, `.Location`,
`.OpenLocation`. Every caption is a common catalog key and refreshes on a
language change; numbers use the window's display culture. The engine rules are
in [thumbnail-cache-v1.md](thumbnail-cache-v1.md).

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
