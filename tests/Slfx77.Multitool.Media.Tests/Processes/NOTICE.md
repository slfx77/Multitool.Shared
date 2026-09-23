# Process-test fixture provenance

`MediaProcessFixture.cs` adapts the atomic readiness markers, private release
signals, explicit child identifiers, Win32 pipe inheritance control and actual
handle closing patterns from NeversoftMultitool's `tests/NeversoftMultitool.Tests/Core/Formats/Video/SfdConverterRunnerTests.cs` at commit
`c86fbe08a0ff0ea9e5a5a09ea10e389577e2ac96`. The remaining process-test scenarios and assertions are new.

The donor's committed source SHA-256 is
`7680a992c41702edd0e5a91167f6695f6cfc817042acb4e5ceeec522c25b38e8`. Its MIT license is preserved verbatim in
`LICENSE.NMT.md`; this notice does not relicense the adapted fixture as 0BSD.
The fixture invokes only a platform shell and its own synthetic children.
No FFmpeg or private game corpus is included.
