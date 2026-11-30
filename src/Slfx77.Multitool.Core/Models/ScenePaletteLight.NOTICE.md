# Palette light programs

Scope, at Shared `5145b21a`: the 50 source files whose names contain `PaletteLight`, 8,971 lines: 41 in Core
`Models/`, `Worlds/WorldScenePaletteLightStreams.cs`, and 8 in WinUI.Direct3D12 `Scenes/`, among them
`Scenes/Shaders/ScenePaletteLight.hlsl` (1,001 lines, embedded in that library). They let a material carry a
declared light-table program, the way classic software renderers chose a row of a light table from distance,
lights and view depth, fogged the result and decoded it, and they evaluate that program identically on the CPU
and in the shader. They were added in `24c22331` (October 28, 2026); the depth scale used by two J2ME games came
in `8a74bc10` (November 23, 2026).

The method, as the files state it: an authored, data-driven model, not code recovered from a game.
`ScenePaletteLightEvaluator.cs` is "The exact reference evaluation of palette light programs, the arithmetic the
route's shader reproduces", and the shader's header says its arithmetic "is ScenePaletteLightEvaluator's, term for
term". The evaluator also says its float model "is not GAME.EXE's 24-bit round-toward-zero x87, so float-derived
rows are exact only once a measurement says the two agree (docs/palette-light-tables.md)". No file in this scope
cites a disassembly, a decompilation or an address in a game program. `docs/palette-light-tables.md` (SHA-256
`3fb2fecc7046f6a8c0da64a99c05bae44b5e39b372a377e1fe05c20ef7128955`) describes the model and its limits.

The game-specific programs, tables and rules are built by the applications: in BethesdaMultitool, 31 source
files construct palette light programs and 19 of them cite the games' programs (for example Arena's `ACD.EXE` and
Battlespire's `GAME.EXE`). Their provenance belongs to those files, not to this notice.

Not distributed: no game program, table or palette is part of this scope. Ownership of any game's renderer is not
claimed.

Not established: which classic renderers informed the model's term kinds is not recorded in Shared. This notice
adds no license term and changes none.
