# Normal smoothing source provenance

`GltfNormalSmoother.cs` adapts AWE Multitool's
`src/AweMultitool/Core/Formats/Mesh/Conversion/GltfNormalSmoother.cs` from the clean
donor checkout at `c3a8aa57b5154185a81a51cc3f146f3ed296d9f2`. The preserved Windows
working-file SHA-256 is
`2a16f2c9e33231b30230f6ec2bb3fe08fac8773f1215b38b75a085b332f4a370`.
Its last source-path commit is `2cf7118eb64c173697bf0d9f890ef83b2b1a50e0`.

The helper originated under JimmyPCTool with `slfx77` in
`5f25952a4535ce7d761c2b0247eac5c0c7c10ecb`, was renamed with the application in
`224f5484caf72372dd60c83a2b360de437f0296a`, and received comment formatting in
`2cf7118eb64c173697bf0d9f890ef83b2b1a50e0`. The inspected source, introduction
snapshot and path history contain position quantization, dictionary grouping,
normal averaging and SharpGLTF API calls. The donor's third-party notices
identify no separately imported implementation or attribution in this helper.
The donor root license is MIT, copyright (c) 2026 slfx77.

The application owner's accepted 0BSD instruction applies to this reviewed owned
scope. The Shared adaptation uses the repository root [0BSD license](../../../LICENSE);
the [ownership ledger](../../../docs/owned-source-licensing.md) records this scope.
This notice retains development provenance without imposing an additional
license on the owned helper. No donor decoder, native renderer, game data or
third-party implementation was copied. SharpGLTF retains its own MIT terms and
separate notices.

The extraction preserves per-primitive position grouping with 1024-unit
quantization, every duplicate vertex's weight, the 0.001 summed-normal threshold,
normalization and accessor-bound refresh. Shared adds a public namespace,
argument validation, XML documentation and optional cancellation within the
loops. A `finally` refreshes bounds if cancellation interrupts normal writes.
Application-specific smoothing policy remains with the caller.

The Media project includes this provenance notice in build, publish and package
items through its existing generic notice rule; this extraction does not change
the project's dependency licensing or packaging policy.
