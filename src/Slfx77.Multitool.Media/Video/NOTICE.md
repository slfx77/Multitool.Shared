# Poster processing provenance

The portable hashing, protected input and poster cache orchestration below were
extracted from NeversoftMultitool commit `75840e23e63f11ba863551312ff6d1cf7905d698`.
These owned adaptations use the repository root [0BSD license](../../../LICENSE)
under the application owner's authorization and the bounded
[ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations).
The Media project's notice configuration distributes this provenance and the
linked root text. Genuine imported-source and dependency obligations are unchanged.

| Shared file | Donor path | Committed donor SHA-256 |
| --- | --- | --- |
| `CachedVideoPoster.cs` | `src/NeversoftMultitool/Core/Formats/Vid1/Vid1CachedPoster.cs` | `56ac8f38e760f39001f60bd86cf37cc052426a889b6bb199fa990bdd93fc52c3` |
| `VideoPosterCacheIdentity.cs` | `src/NeversoftMultitool/Core/Formats/Vid1/Vid1PosterCacheIdentity.cs` | `228b92b0e6186828185c22797c8c0fd4b3c870e292291c7491f6b8a5f99e8ffe` |
| `VideoPosterContentHash.cs` | `src/NeversoftMultitool/Core/Formats/Vid1/Vid1PosterContentHash.cs` | `a5bfeee3646f7597e423114ee09c71770ccc036e5b2833e5eb8b7dbe484d8c8d` |

The shared adaptation accepts immutable recipe fields and borrowing validation /
decoding callbacks. It contains no VID1 or STR decoder, game variant rules or
application entry models. `VideoPosterCachePolicy.cs` is newly authored shared
policy validation. Existing poster positioning and pixel-fitting files are
unchanged by this extraction and retain their existing provenance.

The former copied NMT license remains in Git history. Its Blender distribution
paragraph describes no binary or exporter helper included in this extraction.
