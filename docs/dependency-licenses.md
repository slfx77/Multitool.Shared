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

Examples from the restored manifests:

| Package | Exact version | Recorded declaration |
| --- | --- | --- |
| SharpGLTF.Core / Toolkit | 1.0.6 | MIT; repository revision 5153478a209ca2e276d8092f7166ff9d7ae4974f |
| Microsoft.CodeAnalysis.CSharp | 5.0.0 | MIT; repository revision 6c4a46a31302167b425d5e0a31ea83c9a9aa1d09 |
| Microsoft.WindowsAppSDK | 2.4.0 | Package-provided license.txt; file hash recorded |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.4654 | Legacy Windows SDK license URL; additional review required |

The shared repository's 0BSD declaration applies to its original authored code.
It does not replace dependency licenses, imported notices, or any application's
existing license. No application was relicensed in this increment. Provenance
and ownership of existing forked/imported source remain separate review work;
an absence of a package dependency does not establish ownership of source code.
