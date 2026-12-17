# Media process provenance

The process ownership, completion grace, cancellation and diagnostic retention
implementation was extracted from NeversoftMultitool commit
`c86fbe08a0ff0ea9e5a5a09ea10e389577e2ac96`. These owned adaptations use the
repository root [0BSD license](../../../LICENSE) under the application owner's
authorization and the bounded [ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations).

| Shared files | Donor path | Donor LF-normalized SHA-256 |
| --- | --- | --- |
| `MediaProcessRunner.cs`, `ProcessDiagnosticBuffer.cs` | `src/NeversoftMultitool/Core/Formats/Audio/AudioProcessRunner.cs` | `3d47054c7273d96707c4b2c83c309419dbd22a552ac800af04b9d22a19b8c023` |
| `MediaProcessResult.cs` | `src/NeversoftMultitool/Core/Formats/Audio/AudioProcessResult.cs` | `fa932a135d8f8e04c87c1b433da8242b5d17af9c294d48716c20ce98986c6a0a` |

`MediaProcessOptions.cs` and `ProcessStandardOutput.cs` add immutable policy and
bounded binary output capture. The runner uses platform process and pipe APIs;
it contains no FFmpeg executable, codec implementation, game reader or output
publisher. External decoder identification and distribution remain separate.

The execution-limit, memory-observation and Windows-job helpers added in this
directory are newly authored Shared code under the repository's 0BSD license.
They use operating-system interfaces; no external process library or executable
is distributed. The reviewed donor-derived files use the same 0BSD terms.

The Media.Processing project notice configuration distributes this provenance and
the linked root text. The former copied NMT license remains in Git history; its
Blender paragraph describes no binary or exporter helper in this extraction.
External programs, imported implementations and dependency distribution retain
their own terms.
