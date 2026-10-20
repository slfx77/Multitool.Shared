# Native media operational fallback classification

The native classifier now rejects original I/O, malformed-data and cancellation exceptions before a broad source-not-supported category or unsupported track status can turn them into codec fallback. It reuses the operational exception types already excluded by the contextual profile factory and the five existing operational HRESULT exclusions.

`TryCreate`, `FromTrackStatus` and contextual `FromProfileConstraint` share one private guard. Public APIs, genuine unsupported HRESULT/category/status positives, profile-context retention and direct supplied-error classification are unchanged. Nested and aggregate errors are not unwrapped. This implements the existing policy in [decoded-media-playback.md](decoded-media-playback.md).

Only these implementation/test sources changed:

- `src/Slfx77.Multitool.WinUI/Playback/NativeMediaUnsupportedException.cs`
- `tests/Slfx77.Multitool.Core.Tests/NativeMediaUnsupportedTests.cs`

The [M6 receipt](complexity/native-media-operational-fallback-20261020.json) binds their exact raw hashes and callable byte/line ranges. It records four changed runtime callables and ten new test/fixture callables, including two callbacks charged to their containing test. The three original test bodies remain byte-identical to the observed HEAD and are listed as unchanged reuse.

| Declared test coverage | Methods | Cases | Source state |
| --- | ---: | ---: | --- |
| Existing unsupported codes, operational HRESULTs and native categories | 3 | 10 | Unchanged reuse |
| Operational exception types across factories | 1 | 5 | New |
| Operational HRESULTs across both track statuses | 1 | 5 | New |
| Genuine unsupported track context | 1 | 2 | New |
| Nested/aggregate context is not promoted | 1 | 2 | New |
| Actual managed fallback boundary preserves original error/token and opens no provider | 1 | 9 | New |
| Total | 8 | 33 | UNBUILT/UNEXECUTED |

The nine boundary declarations call the existing linked `NativeWaveformDecoderFallback.OpenAsync` with a controlled opener, one track, one counting declining provider and an existing owner fixture. They create no media payload and open no input path. They are not a reproduced native incident, executed Windows callbacks or WinUI qualification.

The classifier guard has fixed O(1) type/HRESULT work and O(1) additional references; existing profile whitespace validation is O(L). Strings and original exception graphs remain referenced. Framework exception/task/assertion costs, synthetic path construction and existing fallback/lease retirement are recorded separately in M6. No performance benchmark or whole-backend resource bound is claimed.

Source checks found no whitespace issues; independent inspection reported no concrete issue at the listed hashes. The test source parses without Tree-sitter errors. The runtime parser retains known `unchecked` constant-pattern grammar diagnostics, so parsing is not compiler evidence. No SDK evaluation, build, discovery, test, native/GUI execution or built-payload correspondence was performed. Qualification remains **UNBUILT/UNEXECUTED**.
