# Gamebryo rotation sampling

Scope, at Shared `5145b21a`: the 15 source files whose names contain `Gamebryo`, 2,798 lines: 10 in Core
(`Models/` 4, `Models/Export/` 6), 3 in Media `Models/` and 2 in Media.Blender. They sample the quaternion keys
of Gamebryo animations (the counter-warped SQUAD of TCB and Bezier rotation keys) with the engines' Float32
operation order, and certify the glTF and Blender export of the result.

The method, as the repository records it: the operations were read from the engines' machine code and confirmed by
emulating that code, written up as rules, and the C# was written from the rules. `SceneGamebryoSquad.cs` "Samples
reader-derived quaternion inner points using the verified RE-24 Float32 engine operations"; its PC policy is "the
verified Blow FastNormalize". `docs/scene-gamebryo-squad.md` (SHA-256
`2ff9513c2d5b92668fedad3e49c709fe180dd957285d61d4cc217cac7cfe13fd`) says "The PC formulas follow RE-24 in the
preserved BMT `docs/formats/nif-animation-engine-behavior-20260925.md`". That BethesdaMultitool document (tracked
there, SHA-256 `9fb4043e2dc16748cddc7ff281d8e8a01c7f8184184de56c5a69e47bb65c8894`) states its method: functions
located through Fallout 4's PDB names and Skyrim's map names, read in Fallout: New Vegas (PC runtime, GECK and the
Xbox 360 MemDebug build), Fallout 3, Skyrim and Fallout 4; "Small emulators run the engines' own machine code, and
Unicorn is used where independence matters"; each item investigated by one agent and checked by "a second,
independent agent"; "No Ghidra was launched." The Xbox 360 policy replaces each FastNormalize factor with an
exactly rounded reciprocal square root, from the same record's reading of the Xbox 360 code.

Test values copied: the tests hold "the first two numeric key/control observations and three
machine-code-emulated output observations" from `re24_oracle.json` (`sneak2hhattackspin.kf`, block 85, source
SHA-256 `57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c`). The BethesdaMultitool document
places its receipts under `TestOutput/cut1b-re-20260925/`, which was not present in the BethesdaMultitool
checkouts on this disk at review. Tests are not part of any program.

Not distributed: the games' executables, the emulation outputs and the receipts. Ownership of Gamebryo or of the
games is not claimed.

Not established: no reading that sets the C# beside the engines' code is recorded. This notice adds no license
term and changes none.
