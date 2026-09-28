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
