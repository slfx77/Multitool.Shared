# Original asset export source provenance

`OriginalAssetExportOperation.cs` and the descendant-directory/no-overwrite
checks in `OriginalAssetExportPath.cs` adapt AWE Multitool's
`src/AweMultitool/Core/Browsing/CabinetExportService.cs` from clean donor commit
`c08963cf985219653bd3ef3f82bbd8160db5b4d3`. Its immutable Git blob has SHA-256
`690bf24e979c937301443785ca939d61eebd0d08e1089f1b61537d4b0743e6c3`;
the reviewed Windows CRLF working-tree file has SHA-256
`0f4d1336f1be2641e77679501fd5ce72029bcf300304d2d8163a7b3540ef905b`.
The final root-containment check also adapts the `Resolve` method from
`src/AweMultitool/Core/Formats/Archives/ArchiveExtractionPath.cs` at that commit;
its immutable Git blob has SHA-256
`f4f7b80288e77e8fec4fb28b34234503d84104c441d0879ae2e55267b597840f`,
and its Windows CRLF working-tree file has SHA-256
`83651e6d863bd743b21f3850f2ca3ba090dfb031fd058cefe8a654cb2c759d10`.

The initial extraction copied the donor's MIT license from that Windows working
tree into `LICENSE.AWT.txt`, including its note about separately licensed files
elsewhere in the donor repository. That historical copy has SHA-256
`baeef3a1e5f642aa892224fb23459b8232087f5e745eb1bf14915874534521da`.
Its LF-normalized text matches the donor's immutable Git blob, whose SHA-256 is
`10535c3eecd913a948b829bfa25ffc3088b18e009eaaf18f0853cd6dcffc12c7`.
These hashes retain the original licensing provenance; they do not describe the
current terms of these owned adaptations or a required current license copy.

The application owner's accepted 0BSD scope and a review of both donor histories
and implementations support applying the shared repository's root 0BSD license
to these two files. `CabinetExportService.cs` was introduced in
`2cf7118eb64c173697bf0d9f890ef83b2b1a50e0`; `ArchiveExtractionPath.cs` originated
under JimmyPCTool in `5f25952a4535ce7d761c2b0247eac5c0c7c10ecb` and retained its
history through the application rename. The inspected code and donor
`THIRD-PARTY-NOTICES.md` identify no separately attributed implementation in this
scope. No game decoder, cabinet parser, third-party media implementation or
corpus asset is included by this extraction. The scoped `LICENSE.AWT.txt` copy
has been removed; imported code elsewhere retains its own terms. The
[ownership ledger](../../../docs/owned-source-licensing.md) records this
disposition separately from other Shared components.

The copy loop, original decoded-length failure messages, 64 KiB buffers,
SHA-256, temporary-file naming, output checks and no-overwrite commit retain
the donor's behavior. The shared implementation adds generic source identity,
overflow-safe length comparison and optional progress; game-specific entry
validation and collision naming remain in the application. It accepts an
already planned relative path and does not import the donor's sanitizer.

The executable interface, exact typed registry registration and request/result
contracts are newly authored shared orchestration. This provenance notice is
configured for Core build, publish and package output under
`notices/Slfx77.Multitool.Core/Operations`.
The package's overall license expression also depends on separately reviewed
Core scopes; this notice covers only the export adaptations described above.
