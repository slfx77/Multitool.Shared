# Windows GUI build and startup checks

All four current application candidates built in Release and passed an actual
desktop startup check on September 14, 2026 (UTC). Each rendered its main window,
opened the shared Settings panel through native UI Automation, exposed visible
theme and language controls, stayed responsive, and closed normally with exit
code 0. Screenshots were inspected. No game source was loaded in these checks.

| Application | Commit / Shared pin | Build | Warnings | Startup screenshot | Settings screenshot |
| --- | --- | --- | --- | --- | --- |
| Bethesda | `9f08c55d` / `2d498be3` | Passed, 7:14.60 | 26 | [Main window](../TestOutput/gui-startup-20260914/BMT-2/launch/startup.png) | [Settings](../TestOutput/gui-startup-20260914/BMT-2/launch/settings.png) |
| Neversoft | `c19f0923` / `b0895162` | Passed, 7:06.82 | 302 | [Main window](../TestOutput/gui-startup-20260914/NMT-3/launch/startup.png) | [Settings](../TestOutput/gui-startup-20260914/NMT-3/launch/settings.png) |
| AWE | `2582e27` / `0aee5673` | Passed, 2:39.01 | 22 | [Main window](../TestOutput/gui-startup-20260914/AWT-3/launch/startup.png) | [Settings](../TestOutput/gui-startup-20260914/AWT-3/launch/settings.png) |
| Oregon Trail | `27b1e64e` / `2d498be3` | Passed, 1:07.23 | 17 | [Main window](../TestOutput/gui-startup-20260914/OTV-1/launch/startup.png) | [Settings](../TestOutput/gui-startup-20260914/OTV-1/launch/settings.png) |

These are normal project builds with locked restore and analyzers enabled, not
publishes or fresh recursive-checkout builds. Warning counts describe these exact
invocations; unchanged dependencies can remain incremental. They are not claims
of complete diagnostic resolution. BMT and NMT retain their icons; AWT and OTV
retain the accepted text branding pending application icon designs.

## Executables

These are the exact build outputs launched for this pass. They stay in their
existing implementation checkouts; original application trees remain preserved.
AWT subsequently passed [native model checks](awt-source-load-20260914.md) at
`a58997c` / Shared `38179c8`, then built the shared archive browser checkpoint
`6e56786` with the same Shared pin. The latest payload is `8e0aadc8` / Shared
`6c05e3c`, which passes actual native Archive waveform checks and 613 ordinary
portable cases. Its executable path below now contains that newer payload; see
[the archive results](awt-archive-browser-20260914.md) and
[the waveform results](archive-waveforms-20260914.md).
The startup table and receipt retain the original `2582e27` result.

- [BethesdaMultitool.exe](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/src/BethesdaMultitool/bin/Release/net10.0-windows10.0.19041.0/win-x64/BethesdaMultitool.exe)
- [NeversoftMultitool.exe](C:/dev/Multitool-validation/20260913-poster-options/NeversoftMultitool/src/NeversoftMultitool/bin/Release/net10.0-windows10.0.19041.0/win-x64/NeversoftMultitool.exe)
- [AweMultitool.exe](C:/dev/Multitool-validation/20260912-integration/AweMultitool/src/AweMultitool/bin/Release/net10.0-windows10.0.26100.0/win-x64/AweMultitool.exe)
- [OregonTrailViewer.exe](C:/dev/Multitool-validation/20260912-build-v1/OTWINRe/src/OregonTrailViewer/bin/Release/net10.0-windows10.0.19041.0/win-x64/OregonTrailViewer.exe)

## Repairs found by the GUI builds

- Shared `b0895162` fully qualifies the localization class used by `TableState`;
  NMT adopts it at `c19f0923`. The previous lookup resolved a namespace and failed
  Windows compilation.
- AWT `a9f363c` records the new native renderer dependency graph in its application
  lock. `2582e27` initializes the required summary on the native parity model row;
  that missing member also caused secondary XAML type-resolution failures.
  The [scoped source review](validation/awt-required-summary-review-20260914.json)
  records the correction separately from the earlier uncompiled reviews.
- BMT `9f08c55d` adds the Windows target to its dependency lock. Existing CLI lock
  entries are unchanged.

The earlier failed requests remain recorded. The first NMT harness invocation
also propagated a Windows target into portable dependencies and incorrectly
captured a null coordinator result. It is explicitly a failed attempt. Subsequent
runs use `--framework` for build selection, preserve the full restore graph, and
capture the child coordinator's real exit code.

## Evidence and limits

The [tracked validation record](validation/gui-startup-20260914.json) contains
full commit/pin identities, build and startup results, executable and receipt
hashes, and links to the local evidence. DLL/PDB checks compare compiled source
checksums against current files; virtual generated documents remain identified
separately. Assets and runtime dependencies have payload hashes. No output
payloads, new checkouts, or backup generations were copied.

The owner explicitly authorized bypassing memory admission for this pass.
`MinFreeGB=0` was used through the existing coordinator, preserving checkout
exclusion, isolated compilation, one MSBuild node, and sequential builds. This
does not change the default admission policy.

These startup checks do not establish media playback, model/map rendering,
native ASE parity, source replacement, export correctness, fixture coverage,
platform publishes, or overall migration completion. Those requirements remain
in the existing six-milestone program.
