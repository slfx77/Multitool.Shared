# Package license evidence

The current inventory records 104 exact package versions from 20 application
and shared lock files. It reads restored NuGet metadata and records its SHA-256,
declared license expression or file, repository revision, and every project /
target-framework use. Twenty-four declarations require further review because
they use a license file, a legacy URL, or unavailable metadata. These are
declarations from packages, not completed ownership or distribution reviews.

Reproduce the report from the shared repository:

```powershell
python tools/validation/dependency-license-inventory.py --root . --root .worktrees/Xbox360MemoryCarver --root .worktrees/NeversoftMultitool --root .worktrees/JimmyPCTool --root .worktrees/OTWINRe --output TestOutput/dependency-licenses.json
```

The report keeps test, analyzer, build-tool, and runtime uses visible. Lock-file
dependency kinds alone do not establish what an application publish directory
distributes. The final distribution audit must also inspect those artifacts.

`Slfx77.Multitool.Media.Blender` references only Core and Media.Processing. Its
importer and notice are copied to build/publish output. Blender is an externally
located tool, minimum version 5.0, and is not bundled. The source provenance and
owner-authorized 0BSD scope are recorded in
[the Blender notice](../src/Slfx77.Multitool.Media.Blender/NOTICE.md). Its test project
uses the existing centrally pinned xUnit and Roslyn packages; these test dependencies
do not add a Media/SharpGLTF runtime path to the writer. Application distribution
checks remain required when a consumer adopts it.

Examples from the restored manifests:

| Package | Exact version | Recorded declaration |
| --- | --- | --- |
| SharpGLTF.Core / Toolkit | 1.0.6 | MIT; repository revision 5153478a209ca2e276d8092f7166ff9d7ae4974f |
| Microsoft.CodeAnalysis.CSharp | 5.0.0 | MIT; repository revision 6c4a46a31302167b425d5e0a31ea83c9a9aa1d09 |
| Microsoft.WindowsAppSDK | 2.4.0 | Package-provided license.txt; file hash recorded |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.4654 | Legacy Windows SDK license URL; additional review required |

The shared repository's 0BSD declaration applies to its original authored code
and owned adaptations explicitly recorded in [the ownership ledger](owned-source-licensing.md).
The reviewed `Media/Images/PixelBuffers.cs` adaptation is now under 0BSD;
its copied AWT/NMT MIT notices have been removed while source provenance remains.
The separately reviewed owned `Core/Inspection` adaptations on Shared main also
use 0BSD; that reviewed Core checkpoint declared that expression and retained their
provenance notice while removing only its copied Bethesda MIT license. Candidate
branches and consumer pins require explicit adoption of scoped licensing changes.
The merged media work also retains the separate ownership reviews for the seven
portable table/sorting adaptations and two original-export helpers. All three
scoped provenance notices remain distributed. The ownership ledger records the
exact scopes and preserved implementation hashes, including main's later 0BSD
gallery and style reviews. Historical MIT package evidence remains tied to its
original checkpoints; current package expressions must also account for imported
code such as the separately licensed [quadratic matrix sampler](../src/Slfx77.Multitool.Core/Models/NOTICE.md).
Dependency licenses and genuine imported-code notices retain their own terms.
Other extracted scopes and application roots still require their recorded
ownership/distribution reviews before changing their existing terms. An absence
of package dependencies alone does not establish source ownership.

## External development tools

These tools are separate from the NuGet inventory and application distributions.

| Tool | Exact version / source revision | Recorded declaration and distribution status |
| --- | --- | --- |
| Khronos glTF Validator | `2.0.0-dev.3.10` / `bcd52cc4ba5f333b2999a58f67cc05ddf28b4fb1` | Apache-2.0 validator with separately licensed embedded runtime components. The pin records incomplete BoringSSL/zlib notices; payload redistribution remains on hold pending notice review. Optional local validation uses a verified per-user cache, outside checkouts and publish outputs. |

The [tool pin and provenance](../tools/vendor/gltf-validator/README.md) record
platform archive/member hashes and the outstanding notice review. Shared tracks
the pin, restoration/lookup tooling and report integration, not the executable.
The [integration notice](../src/Slfx77.Multitool.Media/Validation/NOTICE.md)
records 0BSD for original integration code; it does not relicense the validator.
