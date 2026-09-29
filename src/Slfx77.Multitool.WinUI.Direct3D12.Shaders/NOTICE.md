# Shader infrastructure provenance

`ShaderCompiler`, `ShaderIncludeResolver` and `ShaderBytecodePack` extract the
owned compiler/include and binary-pack machinery from BethesdaMultitool's
`Core/Formats/Nif/Rendering/Gpu/D3D12` directory at `abc0c6ac`:

| Donor file | SHA-256 of the inspected checkout bytes |
| --- | --- |
| `GpuShaderCompiler12.cs` | `a471b71f6aea84ddc97d0c115ca503f9ad9c8bef8065d9c45f05ba79d9dcf59c` |
| `EmbeddedShaderInclude.cs` | `cc74b5703cc944ec368c2e4240e09c38ae7fc787f2d9724320846ef3675e5e5d` |
| `GpuShaderBytecodePack12.cs` | `83a9fc1ff792ccdbcafaac4123dfba8ead0575c9f1edbeaea12f18cff250612a` |

These three helpers are owned application code; their reviewed implementations
and history identify no imported algorithm implementation. The owner's approved
relicensing instruction applies the root 0BSD license to this extracted scope.
No recovered game shader, shader decompiler, game asset or application renderer
is included. This does not relicense unresolved Bethesda scopes.

Shared replaces resource discovery and application logging with caller-supplied
source resolution. It retains one COM include callback per compilation,
unconditional permission for unbounded descriptors in the donor's default flags,
native blob cleanup, and the exact BMTDXBC1 format and fingerprint domain.
Application shader selection, permutations, compile caches, atomic publication
and invalid-pack/source fallback decisions remain adapter responsibilities for
this increment. Default scene compilation uses its previous explicit flags.

Root text uses explicit UTF-8 bytes and a byte count, preserving Shared's previous
scene compiler behavior and avoiding the donor's locale-sensitive ANSI string
overload. Compiler contract revision 2 includes `SourceEncoding=UTF8`, so an
adapter using the new contract must regenerate its shipped pack. The format-1
codec remains byte-compatible with existing packs when given their original
expected fingerprint; changing compilation policy does not change that format.

Vortice.D3DCompiler 3.8.3 and its Vortice/SharpGen dependencies remain separately
licensed under their accompanying MIT notices. Those package implementations
are dependencies, not relicensed source. Compilation uses Windows D3DCompiler;
pack handling does not invoke Windows or a graphics device.
