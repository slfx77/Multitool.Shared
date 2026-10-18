# Scoped source provenance

`NativeMediaSession.cs` and `PreparedMediaInput.cs` use the repository root
[0BSD license](../../../LICENSE) under the application owner's accepted
authorization. They adapt AWT's owned archive-player lifetime and prepared-input
orchestration. The bounded source and history review is recorded in
[owned-source licensing](../../../docs/owned-source-licensing.md#completed-scope-native-media-session-and-prepared-input).
The table preserves the original working-snapshot provenance; those hashes are
not claims that a matching clean donor commit exists. The former copied AWT MIT
text remains in Git history and adds no current attribution requirement to this
owned scope.

| Shared files | Donor working source | Source SHA-256 |
| --- | --- | --- |
| `NativeMediaSession.cs; PreparedMediaInput.cs` | AWT `src/AweMultitool/App/Tabs/PreparedArchiveWave.cs` | `4a9bb9e735760b63055b76745bcc8bfce5172d48c3188c7214590b4dea3a30cd` |
| `NativeMediaSession.cs; PreparedMediaInput.cs` | AWT `src/AweMultitool/App/Tabs/ArchiveTab.cs` | `5ca1c5639b4cb2aa48adecad726ca777bfe755f6edb1d9b921b71d3d5aa2d5a7` |

The portable preparation/file helpers and tests are newly authored shared code. No game decoder or private fixture is included in this extraction.

`NativeDecodedPresentation.cs`, the owner that keeps one decoded session alive across the bridges that present it at successive whole scales, is newly authored shared code under the repository root 0BSD license; it adapts no donor source.

## Owned native dialogue composite

`NativeDialoguePreview.cs` adapts AWE's owned dialogue heading/status/path layout,
paused native audio composition, failure-caption handling and cleanup orchestration.
This bounded adaptation uses the repository root 0BSD license under the owner's
accepted authorization. `NativeDialoguePreviewAutomationPeer.cs` is newly authored
Shared accessibility code under the same license.

The donor is exact AWE commit `137d7d05042d560d6ffdf5b76c0c302cf387acfd`.
The following SHA-256 values were calculated directly over the payload bytes
returned by `git cat-file blob <commit>:<path>`. They identify the committed LF
source bytes, without checkout line-ending conversion or later working edits.

| Shared adaptation | AWE donor path | Git blob payload SHA-256 |
| --- | --- | --- |
| `NativeDialoguePreview.cs` layout | `src/AweMultitool/App/Tabs/ScriptsTab.xaml` | `e84934b41a947c73a65cf8e9b473b4cd27736815799ef52cfc2ea8c37de6cc68` |
| `NativeDialoguePreview.cs` ownership composition | `src/AweMultitool/App/Tabs/ScriptsTab.xaml.cs` | `76dc370c03fa9bd0d7127191910cb0c8520a9972c8c36d6e474df4ae1fb7cd65` |
| `NativeDialoguePreview.cs` status, paused preparation and retirement adaptation | `src/AweMultitool/App/Tabs/ScriptsTab.Audio.cs` | `4e0230dbe2b824a716d4eda9d6990bdabb01be35c437ac3ccf68082742bb75cd` |

The donor root license records `Copyright (c) 2026 slfx77` under MIT. The scoped
source and history review supporting the authorized 0BSD disposition is recorded
in [owned-source-licensing.md](../../../docs/owned-source-licensing.md#completed-scope-native-dialogue-composite).
No new copied application license is added for this adaptation. Application
dialogue resolution, table verification, source snapshots and game decoding remain
outside the composite.

The archive donor hashes in the first table remain separate from the dialogue
donor's committed source hashes. Native SDK and other dependency terms remain
unchanged. WinUI's owned source uses 0BSD after the separately recorded remaining
application-adaptation review; imported dependencies retain their own terms.
