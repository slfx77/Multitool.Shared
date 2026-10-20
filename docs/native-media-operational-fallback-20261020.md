# Native media operational fallback classification

The native classifier now rejects original I/O, malformed-data and cancellation exceptions before a broad source-not-supported category or unsupported track status can turn them into codec fallback. It reuses the operational exception types already excluded by the contextual profile factory and the five existing operational HRESULT exclusions.

`TryCreate`, `FromTrackStatus` and contextual `FromProfileConstraint` share one private guard. Public APIs, genuine unsupported HRESULT/category/status positives, profile-context retention and direct supplied-error classification are unchanged. Nested and aggregate errors are not unwrapped. This implements the existing policy in [decoded-media-playback.md](decoded-media-playback.md).

Only these implementation/test sources changed:

- `src/Slfx77.Multitool.WinUI/Playback/NativeMediaUnsupportedException.cs`
- `tests/Slfx77.Multitool.Core.Tests/NativeMediaUnsupportedTests.cs`

The [M6 receipt](complexity/native-media-operational-fallback-20261020.json) binds their exact raw hashes and callable byte/line ranges. It binds the four runtime classifier callables, test/fixture callables and analyzer correction. Original assertions and ten original cases are retained; two original bodies change only their fixture constructor type, and the third remains byte-identical.

| Declared test coverage | Methods | Cases | Source state |
| --- | ---: | ---: | --- |
| Existing unsupported codes, operational HRESULTs and native categories | 3 | 10 | Assertions retained; two fixture types corrected |
| Operational exception types across factories | 1 | 5 | New |
| Operational HRESULTs across both track statuses | 1 | 5 | New |
| Genuine unsupported track context | 1 | 2 | New |
| Nested/aggregate context is not promoted | 1 | 2 | New |
| Actual managed fallback boundary preserves original error/token and opens no provider | 1 | 9 | New |
| Total | 8 | 33 | R3: 33 passed; linked portable component only |

The nine boundary declarations call the existing linked `NativeWaveformDecoderFallback.OpenAsync` with a controlled opener, one track, one counting declining provider and an existing owner fixture. They create no media payload and open no input path. They are not a reproduced native incident, executed Windows callbacks or WinUI qualification.

The classifier guard has fixed O(1) type/HRESULT work and O(1) additional references; existing profile whitespace validation is O(L). Strings and original exception graphs remain referenced. Framework exception/task/assertion costs, synthetic path construction and existing fallback/lease retirement are recorded separately in M6. No performance benchmark or whole-backend resource bound is claimed.

The [preserved R1 build receipt](../TestOutput/native-media-operational-fallback-20261020/qualification-r1/test-project-build.log.json) records actual SDK compilation at `ee8cd55f`: exit 0, 328 warnings, zero errors, 54.36 seconds. The strict gate rejected six scoped lines: one RCS1194 and five CA2201 findings. The 33 tests and source binding did not run.

The source correction adds a class-scoped RCS1194 suppression because only classification factories may create retry-eligible failures. Classifier and constructor bodies are byte-identical. Five test fixtures now use a private controlled-HRESULT exception, retaining every message, HRESULT, identity assertion and case. [CA2201 also reserves COMException](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2201), so it would not resolve the findings. No analyzer severity or assertions are weakened.

The [preserved R2 build receipt](../TestOutput/native-media-operational-fallback-20261020/qualification-r2/test-project-build.log.json) records another SDK success: 324 warnings, zero errors, 55.23 seconds. The five reserved fixtures were fixed, but the strict gate rejected RCS1194 and S3871 on the new private HRESULT fixture. Tests and binding did not run.

The latest correction adds only fixture-scoped suppressions: its exact message/HRESULT constructor is the test contract, and a one-class fixture must not become a public exception API. All bodies, assertions, data and 33 cases/8 methods remain identical to R2. At its source checkpoint this metadata correction was unbuilt/unexecuted. Runtime and R1/R2 receipts/freezes remain unchanged. The later R3 qualification below establishes only its recorded portable component scope.

Actual R3 at canonical Shared `0a6ab053` / implementation `d624a831` passes the
Full test-project build (322 warnings, zero errors,55.01s), with zero findings in
the two component source files. All33 cases across8 exact methods pass, with zero
failures/skips. The actual test process exited normally, is absent and released
its lease. Passive binding matches three authored documents to the built/executed
test PE/PDB and retains the existing producer/deployment identities. No application
pin was moved and no actual native codec fallback is qualified by these linked tests.

The [actual R3 summary](../TestOutput/native-media-operational-fallback-20261020/qualification-r3/root-report-summary.json)
and [combined result](foundation-probe-fallback-qualification-20261020.md) preserve
source hashes, build/test/binding receipts and the original failed attempts.
