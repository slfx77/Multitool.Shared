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

The donor's MIT license is copied byte-for-byte from that Windows working tree
into `LICENSE.AWT.txt`,
including its note about separately licensed files elsewhere in the donor
repository. Its SHA-256 is
`baeef3a1e5f642aa892224fb23459b8232087f5e745eb1bf14915874534521da`.
The unchanged LF-normalized license text matches the donor's immutable Git
blob, whose SHA-256 is
`10535c3eecd913a948b829bfa25ffc3088b18e009eaaf18f0853cd6dcffc12c7`.
The donor's `THIRD-PARTY-NOTICES.md` lists no separate override for these two
source files. No game decoder, cabinet parser, third-party media implementation
or corpus asset is included by this extraction. The shared repository's 0BSD
license does not replace the adapted code's MIT terms.

The copy loop, original decoded-length failure messages, 64 KiB buffers,
SHA-256, temporary-file naming, output checks and no-overwrite commit retain
the donor's behavior. The shared implementation adds generic source identity,
overflow-safe length comparison and optional progress; game-specific entry
validation and collision naming remain in the application. It accepts an
already planned relative path and does not import the donor's sanitizer.

The executable interface, exact typed registry registration and request/result
contracts are newly authored shared orchestration. These notices accompany Core
build, publish and package output under `notices/Slfx77.Multitool.Core/Operations`.
The existing package license expression remains `0BSD AND MIT`.
