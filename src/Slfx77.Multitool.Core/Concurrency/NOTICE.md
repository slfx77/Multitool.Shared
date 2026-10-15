# Latest-result coordination provenance

`LatestOnlyJob.cs` and `Core.Tests/LatestOnlyJobTests.cs` move the owned AWE
implementation and its existing regressions from application checkpoint
`db436ab543456edddf4f32a14c99a2866946dac2`. Original paths:

- `src/AweMultitool/Core/Concurrency/LatestOnlyJob.cs`
- `tests/AweMultitool.Tests/Core/Concurrency/LatestOnlyJobTests.cs`

The donor contains task coordination and cancellation over .NET APIs, without
codec, renderer, game data or separately attributed code. Its recorded authorship
is `slfx77`; the application's root 0BSD terms and the owner's accepted licensing
direction apply. No application MIT license copy is needed. Third-party licenses
elsewhere retain their scope.

Shared changes the namespace and accessibility, adds optional bounded preparation,
and tracks complete asynchronous retirement. Default overlap, calling-context
preparation, newest-result publication and existing cancellation behavior remain.
`LatestOnlyJobLifetimeTests.cs` covers the new ownership and bounded-work behavior.

## Operation surface coordination

`OperationCoordinator.cs` and `Core.Tests/Concurrency/OperationCoordinatorTests.cs`
move the owned NMT implementation and its five existing behavioral regressions
from checkpoint `273acb45f5bbf11e0e396266b5427a69e089ed7e`. Original paths:

- `src/NeversoftMultitool/Core/OperationCoordinator.cs`
- `tests/NeversoftMultitool.Tests/Core/OperationCoordinatorTests.cs`

The implementation was first tracked at
`e3cd0a835d37b092490ff1414aa41961a97ae82d` with recorded author `slfx77`.
It coordinates generation, cancellation and short surface mutations through
.NET APIs. The donor's root 0BSD terms apply; no application license copy or
third-party dependency is introduced. Namespace, required public accessibility
and XML documentation change; the five existing test bodies remain unchanged.
Shared also repairs the predecessor-cancellation failure path: if `Begin` cannot
return its replacement lease, it completes that lease without disturbing a newer
operation admitted by a reentrant callback. Two additional regressions cover the
repair. This is a deliberate change from the donor, separate from its extraction.

The nested lease stays with its tightly coupled coordinator. It calls the
owner's private mutation/completion decisions, and the owner calls its internal
token-lifetime helpers. This is an intentional exception to separating
independent types. A disposed coordinator now reports the Shared type name in
`ObjectDisposedException.ObjectName`; runtime type and assembly identity change.
The coordinator owns cancellation intent and mutation identity, while its caller
still owns worker drainage and calls `Complete` to release each lease's token.
