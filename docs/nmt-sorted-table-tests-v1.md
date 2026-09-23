# Portable sorted-table tests: source review

These tests target the extracted production `SortedTableView`, using synthetic
rows and a manually advanced presentation queue. They do not copy the sorting,
filtering, reflection or reconciliation algorithms. Review date: 2026-09-12.

Status: **UNRUN**. No SDK, build, analyzer or test runner was launched. Two
independent source reviews checked the expected orders, notification sequences,
queue counts, subscription counts and C# plausibility. Native dispatcher,
ListView selection and GUI acceptance remain separate integration checks.

## Coverage

| Test file | Cases | Intended behavior |
| --- | ---: | --- |
| `SortedTableViewIdentityTests.cs` | 5 | Retained selection uses Move instead of Reset; an unselected view uses Reset; queued selected-row property changes preserve identity; equal names and repeated references retain their actual occurrence counts; removing the last reference retires its subscription. |
| `SortedTableViewQueueTests.cs` | 3 | Source and item changes coalesce and observe current source state; disposal makes queued work inert and detaches subscriptions; refused scheduling can retry after a later source event. |
| `SortedTableViewGroupingTests.cs` | 3 | An inherited application marker participates in grouping; filters inspect parents and retain complete child groups; children keep original order; ordinary rows and leading orphans start groups; child-only lists remain flat. |
| `SortedTableValueTests.cs` | 6 | Byte sizes and display durations sort numerically with stable equal-value ties in both directions; three missing/case-mismatched paths produce stable null keys; nested properties handle nulls and natural names. |

The four files contain fourteen facts and one three-case theory: fifteen test
methods and seventeen cases. All helpers occupy separate files. The queue runs
only callbacks pending when explicitly drained; tests use at most a handful of
synthetic rows. Authored callables and contracts have XML documentation.

## Preserved donor limitations

The following are source-confirmed algorithm findings, not executed failure
receipts. This test-only change leaves production semantics unchanged and does
not introduce tests that require the defects to remain.

1. `SortedTableView.RefreshItemSubscriptions` uses `Except` with default equality
   even though its two sets use reference equality. Distinct notifying rows that
   compare equal can be skipped; replacing one with another value-equal instance
   can leave the removed row subscribed and the replacement unobserved.
2. `DisplayValueComparer` selects a formatted parser only when both values are
   recognized. Mixed domains can form an ordering cycle: `900 B < 1 KB` through
   byte parsing, `1 KB < 2 x` naturally, and `2 x < 900 B` naturally. A duration
   counterpart is `59:00 < 1:00:00 < 2:xx < 59:00`. The new formatted-value tests
   cover homogeneous valid displays, including equal parsed values.
3. `TablePropertyValue.Get` normalizes empty and whitespace property-path
   segments, while `SortedTableView.Item_PropertyChanged` compares notifications
   against the unnormalized first segment. A path such as ` Child . . Name `
   resolves initially, but a normal `PropertyChanged("Child")` does not queue a
   refresh. Only source rows are subscribed; nested objects' own notifications
   are not observed automatically.

Scheduler refusal also has a defined boundary: it clears the queued flag but
does not itself arrange another attempt. The retry test supplies a later source
change and asserts that the view remains stale before that signal.

## Reviewed source hashes

Paths below are relative to `tests/Slfx77.Multitool.Core.Tests/`. SHA-256 values
identify reviewed working-file bytes, before integration. Production source
binding and complexity review belong to the coordinating extraction record;
this note binds the test/helper sources only.

| File | SHA-256 |
| --- | --- |
| `SortedTableViewIdentityTests.cs` | `0ae66012efa755dfe153a35660b969a53f312a236e03eeb79273846634820a3e` |
| `SortedTableViewQueueTests.cs` | `53fa5fd8cd9e2d8a06af9786cf8bfabde248ca916c2b87e60a30f87679238436` |
| `SortedTableViewGroupingTests.cs` | `c05c47b21ba61747c2eb19ed7b56a5cf7f03d4454a71976f7e638d51c514216f` |
| `SortedTableValueTests.cs` | `12927d791f08e6c0c13982516865a1ed7f372231f7a4ac59b815b2174b34a7b2` |
| `SortedTableTestQueue.cs` | `872718b6d2b93453a0de469ab02b74df1c3a70e420ddb80ec772004e03b445c6` |
| `SortedTableTestRow.cs` | `9855decac7f6dbb3d371f12ae92ac23d4abfa630031dd01f266ae2c80f0e17c9` |
| `ISortedTableTestEntry.cs` | `a9973a5ba6ea958e14eda18fe42a66e3db8df22f5b3a6f7e93bafaf1a0f4a7a7` |
| `SortedTableTestGroupRow.cs` | `5bb6279f6a06fcd36b4e42f04871c9cf402e6b72b2ad9cd61f060bb941d678ee` |

All eight C# files were checked directly for trailing whitespace. No production
file, project file, shared resource, notice, README, commit or submodule pointer
was changed by this test subtask.
