# Scoped source provenance

The implementations listed below retain their donor MIT terms. The repository root 0BSD license does not replace those terms. Include the applicable adjacent license files when distributing copies or substantial portions of this code.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `PixelBuffers.cs` | AWT | `src/AweMultitool/App/Controls/BitmapHelper.cs` | `ddc84b6edf54e94641e62349dab11951018aeedb7f51b6434ee9b9865f6011f9` |
| `PixelBuffers.cs` | NMT | `src/NeversoftMultitool/App/Controls/BitmapHelper.cs` | `e7f7216d12c3d38865e3d63278eaf90371b151834c1b79db6fa64d38a59e0992` |

AWT terms are retained verbatim in `LICENSE.AWT.txt`.
NMT terms are retained verbatim in `LICENSE.NMT.md`. The donor notice mentions Blender distribution; this extraction does not include a Blender binary.

The shared adaptation separates application format decoding from image presentation, and preserves the applicable donor notices. No third-party decoder implementation is included in these files.
