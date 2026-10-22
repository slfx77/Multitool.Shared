# Xenos two-dimensional element addressing

The newly authored `XenosTextureLayout.cs` and its synthetic tests use the root
0BSD license under the owner's existing authorization. This scope implements a
functional address rule and bounded copying; it contains no texture container,
format table, endian conversion, mip placement or game-specific surface bias.

The rule is documented by Bethesda's owned RE work in
`TestOutput/re-batch-20261022/x360-textures/xenos.py`, lines 3-7 and 27-37.
The actual script is directly under `x360-textures`, not its `scripts` directory.
Its SHA-256 at review was
`f045eeab9e5714173a9830376b93c10022aa41b6d4c9b6ebcde98b97920233df`.
The script explicitly states that it implements recovered rules rather than
transliterating executable code. This C# implementation independently expresses
that rule with checked, bounded arithmetic and caller-owned spans; the Python
script, numpy, zero-filling behavior and mip/container policies are not copied.

The inspected underlying evidence is Bethesda's
`tools/GhidraProject/texture_upload_decompiled_xenon.txt`, SHA-256
`7f3a68fe31f2d85275b725fb1f5ab7b383caa27383842466c224c937a76bb327`.
Its header identifies `Fallout_Release_MemDebug.xex`,
`PowerPC:BE:64:Xenon`, text base `0x82250000`. Lines 11423-11490 identify
`XGAddress2DTiledOffset`, PDB section 4 offset `0x00C89DA8`, VA `0x82ED9DA8`,
and expose the pitch rounding and address lanes. The routine is statically linked
XGraphics code in a game executable; ownership of the game or SDK implementation
is not claimed. No disassembly, decompiler body, SDK source or headers are
distributed in this extraction. The new source implements the observed functional
layout, rather than relicensing that evidence.

NeversoftMultitool has two equivalent address implementations whose comments do
not establish their original formula source. `XenosTiling.cs` first appears at
`a01ac5f9a696178e7b32e7cbbcd4d22eb361e992`; `XenImgFile.cs` first appears at
`5f28bf105cff8ce6e2b6d953fde97ee249696076`. The staged adapters remove those
formulas and call Shared. The retained owned NMT orchestration keeps its sub-32
bias, allocation wrapping/alias detection, endian swaps and container errors.
The original formula's undocumented origin is not promoted into an ownership
finding; neither formula is used as Shared's provenance basis. The observed
NMT donor hashes are recorded in the package manifest.

DDXConv and Xenia implementations were not imported or used as source for this
kernel. Their separate MIT/BSD obligations remain applicable to their own code.
This bounded functional-rule extraction introduces no dependency and does not
change any unrelated game, SDK, application or third-party license. Existing
historical NMT license texts remain historical; the owner-authorized 0BSD scope
does not depend on treating a pending application license edit as committed.

The literal test addresses were manually traced through the inspected upload
routine's lanes. Permutation checks alone do not establish texture correctness.
The package is source-only: these test sources have not been built or executed,
and no new corpus or hardware comparison is claimed.
