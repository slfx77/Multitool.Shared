# Granny runtime arithmetic

Scope, at Shared `5145b21a`: the 134 source files whose names contain `Granny`, 29,039 lines: 82 in Core
(`Models/` 25, `Models/Export/` 57), 35 in Media (`Models/` 34, `Models/Import/` 1) and 17 in Media.Blender. They
sample Granny curves, compose transforms and skin vertices with the operation order of the Granny runtimes that
shipped with two games, and bound, compare and lower those results for glTF and Blender export. Core's
`SceneGrannyQuadraticCoefficients.cs` and `SceneGrannyQuadraticMatrixSampler.cs` are adapted from CarbonEngineJS
under MIT and are covered by `Models/NOTICE.md`, not here. Two Media.Blender files also link Blender source; that
is a separate open question, not this notice's subject.

The method, as the repository records it: the operation sequences were read from the shipped runtimes and
measured by calling them, then written as C#.

- Fifteen files name the runtime revision they follow. `SceneGranny2TransformMath.cs` "Preserves the qualified
  Granny 2.4.0.10 composite and SSE-dispatch world matrix operations"; `SceneGranny2QuaternionSampler.cs` "follows
  the LCP PC Granny 2.4.0.10 noncycling curve API"; `SceneGranny1CurveSampler.cs` "follows the Jimmy Negatron PC
  runtime's constructor/selector and degree-zero through degree-two arithmetic". Forty-two more call that
  arithmetic "qualified" and state no further origin; the rest bound, compare or lower its results.
- `docs/validation/blender-armature-static-20261001.json`, line 2363: "Capstone disassembly and guarded execution
  of the exact LCP executable/Granny2.4.0.10 DLL previously drove source curve, quaternion, hierarchy and deformer
  fixes ... No Ghidra execution claimed."
- `docs/granny-numeric-curves.md` (SHA-256 `88822b99cb71915096295494d1749dfd886f4981c8c7218b5f7a1e746d428caa`),
  section "Native evidence that constrains the next implementation": runtime captures and "static inspection" of
  the Granny 1.2b runtime (win32, 10-4-2000, DLL SHA-256
  `d1b4b5912c7e32d354157a0d510a6af0728e7e3e7665bd637e5387d884c9f4dc`), naming routine addresses such as
  `1001fd10` and `10021b90` and the captured x87 control word `0x9001f`. It places the private evidence in AWE's
  `TestOutput/Granny1Abi20260929/`, which was not present on this disk at review.
- Test values copied from the runtime's output:
  `tests/Slfx77.Multitool.Core.Tests/Models/SceneGranny2NumericSamples.json` (SHA-256
  `a45e719772725c52acddd8f0a73576b741aa882f222487a60801a5bc7f4faaee`) gives its provenance as
  "Original Granny 2.4.0.10 raw curve API on synthetic fixtures. DLL SHA256
  bf8352a753a7b769faa3fdd4b10ed1b95bf5de2b5432ff5c097a7d87bfb6fb33". Tests are not part of any program.

Not distributed: the Granny DLLs, the games' executables, captures and disassembly. The curves document says "No
private runtime, model or derived game payload is distributed here." Ownership of the Granny runtimes or of the
games is not claimed.

Not established: a search of these files on November 23, 2026 found no runtime code or decompiler output, but no
reading that sets the C# beside the disassembly is recorded. This notice adds no license term and changes
none.
