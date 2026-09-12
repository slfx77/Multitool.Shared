# Scoped source provenance

The implementations listed below retain their donor MIT terms. The repository root 0BSD license does not replace those terms. Include the applicable adjacent license files when distributing copies or substantial portions of this code.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `ImagePreviewControl.xaml` | AWT | `src/AweMultitool/App/Controls/ImagePreviewControl.xaml` | `970ca48258051af34f72d36ced1bd8d0601bf3f9d0bf9bbe18babf5fbfb455d4` |
| `ImagePreviewControl.xaml.cs` | AWT | `src/AweMultitool/App/Controls/ImagePreviewControl.xaml.cs` | `c04aacb1f1d537b6ee6c9a1e166f85ac077cc648c4deffab977b1a035b972207` |
| `BitmapHelper.cs` | AWT | `src/AweMultitool/App/Controls/BitmapHelper.cs` | `ddc84b6edf54e94641e62349dab11951018aeedb7f51b6434ee9b9865f6011f9` |
| `BitmapHelper.cs` | NMT | `src/NeversoftMultitool/App/Controls/BitmapHelper.cs` | `e7f7216d12c3d38865e3d63278eaf90371b151834c1b79db6fa64d38a59e0992` |
| `ThumbnailItem.cs` | AWT | `src/AweMultitool/App/Tabs/CanvasGalleryItem.cs` | `b65b0572aef553df99c9dc08d2fe96beb38ee7f74e47d005e8d0f55aca2d5f33` |
| `ThumbnailLoader.cs; ThumbnailSession.cs` | AWT | `src/AweMultitool/App/Tabs/ThumbnailLoader.cs` | `36dba342e281694dd1d0691a055e91e415f4e87094e63f9118eac969916d22fe` |

AWT terms are retained verbatim in `LICENSE.AWT.txt`.
NMT terms are retained verbatim in `LICENSE.NMT.md`. The donor notice mentions Blender distribution; this extraction does not include a Blender binary.

The shared adaptation separates application format decoding from image presentation, and preserves the applicable donor notices. No third-party decoder implementation is included in these files.

`ThumbnailTile.cs` contains the presentation state separated from `ThumbnailItem.cs`; it retains the same AWT donor terms and provenance recorded above.
