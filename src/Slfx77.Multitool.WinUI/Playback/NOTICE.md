# Scoped source provenance

The native media owner adapts the accepted AWT archive player lifetime and retains the donor MIT terms. The repository root 0BSD license does not replace those terms. Include the adjacent `LICENSE.AWT.txt` when distributing copies or substantial portions of these adaptations.

| Shared files | Donor working source | Source SHA-256 |
| --- | --- | --- |
| `NativeMediaSession.cs; PreparedMediaInput.cs` | AWT `src/AweMultitool/App/Tabs/PreparedArchiveWave.cs` | `4a9bb9e735760b63055b76745bcc8bfce5172d48c3188c7214590b4dea3a30cd` |
| `NativeMediaSession.cs; PreparedMediaInput.cs` | AWT `src/AweMultitool/App/Tabs/ArchiveTab.cs` | `5ca1c5639b4cb2aa48adecad726ca777bfe755f6edb1d9b921b71d3d5aa2d5a7` |

The portable preparation/file helpers and tests are newly authored shared code. No game decoder or private fixture is included in this extraction.

`NativeDecodedPresentation.cs`, the owner that keeps one decoded session alive across the bridges that present it at successive whole scales, is newly authored shared code under the repository root 0BSD license; it adapts no donor source.
