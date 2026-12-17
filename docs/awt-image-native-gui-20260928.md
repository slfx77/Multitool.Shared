# AWE image and native scene GUI check — September 28, 2026

The owner authorized desktop interaction. The old AWE instance (PID 40592)
closed normally, releasing the normal Windows output directory. No forced
termination, alternate payload directory or payload copy was needed.

AWE source `45bd44439875ba65bf30d295ec58b245c98d66d9`, with exact Shared pin
`0a5dd2df76e24785d57a9be0c0247df243d5bca8`, passes the locked Windows Release
build with **zero warnings and zero errors**. The maintained coordinator used
its normal 4 GiB admission check, isolated compilation and one MSBuild node.
The source tree remained clean throughout this build.

The normal application executable started successfully as PID 3616. Its main
window, Explore navigation, source toolbar and native Scripts table were visible.
This establishes current startup, not complete workflow acceptance.

Receipts are under `TestOutput/archive-waveform-20260914/DdsSceneAweGui01/`:

- `result.json`, `stdout.txt`, `stderr.txt`: build source, exact pin and result.
- `payload-sha256.json`: the application, five Shared assemblies and the two
  BC7 decoder dependencies in the actual output used for startup.
- `interaction.json`: current desktop observations.

The prepared synthetic fixtures are under the adjacent `GuiDdsFramesFixtures/`:
an unlit GLB quad with an orange BC7 primary and distinct green PNG fallback;
an orange DDS with an authored blue lower mip; and two-frame red/blue GIF/APNG.
They total less than 15 KiB and contain no private game assets.

## Executed interaction

The native Windows folder picker opened, but the desktop helper rejected input
because it belonged to `PickerHost.exe`, rather than AWE's process. A refresh and
one retry gave the same result. The owner was asked to select the prepared folder.
The owner selected that folder and interaction continued in AWE itself.

- Textures displayed the typed BC7 DDS top mip. Selecting its authored lower
  mip changed the preview to blue, dimensions to 32 × 32 and details to mip 1.
- Files displayed the GIF's red first frame and blue second frame. The APNG
  also displayed both frames; choosing the second with End/Enter worked.
- Switching to Settings, applying pseudo-localization and returning to Files
  retained the selected APNG and blue second frame. Frame captions and image
  controls updated live. The original system-default language was restored.
- Meshes loaded the GLB directly into `Models.Native.Viewport`. Its two-triangle
  quad displayed the BC7 primary color, rather than the distinct green PNG
  fallback. Clicking the quad highlighted its boundary and reported a rasterized
  triangle hit with generation, scene, node, occurrence and primitive identities.

These are observed desktop results, not numerical GPU readback or private-game
material parity. Two application wiring defects were found: the Files Preview /
Contents selector had no visible caption, and `.apng` was omitted from thumbnail
scheduling even though its image/frame preview decoded correctly. AWE `0f00a94`
repairs both using the existing Shared localization controller and decoder.

AWE `97b1554` passes the portable Release build and **31/31** focused archive
thumbnail/frame checks, including actual two-frame APNG data and exact first-frame
thumbnail pixels for both lower- and upper-case suffixes. Its Shared pin remains
`0a5dd2d`. Receipts use `ArchiveGuiFixAweBuild03/Tests03` in the same parent directory.
The two earlier test receipts retain failures in the new fixture's standalone,
unbounded `Image.Identify` call. The final test verifies frame count and both frame
contents through Shared's existing bounded inspector/decoder; all original
thumbnail expectations remain. No Shared production decoder change was needed.

The final Windows rebuild at AWE `97b1554` passes with **zero warnings/errors**.
The normal executable started again. Files now displays **Preview** in its closed,
previously unopened selector; opening it displays both **Preview** and **Contents**.
The application is left running in Files / Preview with the original system-default
language. `ArchiveGuiFixAweGui01` records this build, actual payload hashes and
interaction separately from the earlier fixture session. The final APNG gallery
tile was not repeated after restart; its real thumbnail pixels are covered by the
focused consumer test. All build/test handles are terminal.

Private-corpus rendering, Linux/macOS, remaining lifecycle/localization checks,
callable review hashes and full migration/release acceptance remain separate.
