# Control gallery

This Windows development app directly references the shared projects and demonstrates the actual `ApplicationShell`, `ThemeLanguageSettings`, `ImagePreviewControl` and `NativeMediaPreview`. It requires no game corpus. Standard playback uses a generated 90-second silent PCM WAVE through Windows MediaPlayer and stock WinUI transport controls. The generated 96×96 RGBA fixture exercises transparency and pixel filtering. A separate, initially collapsed external-backend demonstration uses a synthetic clock.

Build through the repository's serialized build wrapper:

```powershell
./tools/scripts/build.ps1 -Action restore -Project tools/Slfx77.Multitool.ControlGallery/Slfx77.Multitool.ControlGallery.csproj
./tools/scripts/build.ps1 -Action build -Project tools/Slfx77.Multitool.ControlGallery/Slfx77.Multitool.ControlGallery.csproj -BuildArgs @('--no-restore')
```

Play the WAV, open its volume flyout, visit Settings and return to Media controls. Playback must stop and reset to zero, the flyout must close, and returning must retain volume without automatic playback. The selected source and control instances remain available for manual Play. The in-pane language action separately proves that language refresh alone preserves playback. Application and image captions refresh immediately; SDK-owned transport captions use Windows resources, and the harness records their observed runtime language behavior. Replace the WAV to exercise native source retirement. Check image fit/100%, filtering, resizing, keyboard navigation, light/dark themes, and dynamically shown titlebar actions. The optional external demonstration separately exercises capability visibility and external-source cancellation. The lifecycle probe covers owner/ancestor visibility, synchronous hide/show, unloading, remounting and disposal.

Gallery preferences use their own `Slfx77.Multitool.ControlGallery` application directory. This scaffold validates reusable control behavior; it does not replace native audio/video checks in each consuming application.

Run the maintained native harness after building:

```powershell
./tools/Slfx77.Multitool.ControlGallery/validate-native.ps1 -Executable ./tools/Slfx77.Multitool.ControlGallery/bin/Release/net10.0-windows10.0.19041.0/win-x64/Slfx77.Multitool.ControlGallery.exe -Output ./TestOutput/control-gallery
```

The harness needs Windows UI Automation and Python with Pillow for captures. It launches and closes its own process, uses only that process's automation controls, captures only verified owned window bounds, and restores the previous gallery preferences. Its receipt records stock-control assertions, the native caption language probe and binary/helper hashes. The image check changes language while fit remains selected and verifies the previously unopened dropdown captions.

The opt-in `--deferred-localization-probe <report.json>` route checks ten deferred-localization scenarios on real WinUI dependency properties. It covers ancestor adoption on Loaded, never-opened detached menu items, captured arguments, declaration replacement, raw-value retirement, direct controller overrides, reentrant property callbacks, independent language owners, and disposal. Supply a new report path in an existing directory and impose an external process timeout. The probe closes its own window, writes individual case results and final closure/disposal state, and returns a nonzero exit code on failure. It does not read or change gallery preferences. A successful gallery probe validates shared binding behavior; consumers still require their own localization and lifecycle checks.

The opt-in `--collapsible-panel-probe <report.json>` route exercises the production `CollapsiblePanel` with retained native editor/list and custom-header slots. Its eleven scenarios use actual button automation providers, native activation/loading and dispatcher-driven layout observations. They cover Pixel/Star/Auto width and minimum restoration, an optional splitter and its original visibility, focus restoration/fallback/non-stealing transitions, live localization, retained content, and panel/clamp disposal. Supply a new report path in an existing directory; impose an external process timeout and require both process success and the final report's `passed`, `released`, and `closed` values. No assets or preferences are used. This probe does not establish physical pointer/keyboard input, media continuity or application parity; those remain consumer checks. Source/binary correspondence requires the launcher's separate commit, PDB and payload receipt.
