# NMT natural comparer extraction: source review

This development record covers only the natural string comparer and portable
grouping marker. It is not release, build, test-execution or GUI acceptance
evidence. Review date: 2026-09-12.

## Source binding

Shared checkout base: `0aee56736c1b2d0c29dc0987b8bde43152d2c85e`.
NeversoftMultitool donor: `b342410992723f10ca98211ba2d4188ae729adfb`.

| Donor path | Git blob | Original working-file SHA-256 |
| --- | --- | --- |
| `src/NeversoftMultitool/Core/NaturalStringComparer.cs` | `db245b1ce5ef5a99ae76f5ee244f586329596059` | `2a4bd7e7acb6edd3a2eb126d94192dbd646d828d0af08e7858fcf43d8930c5b5` |
| `src/NeversoftMultitool/App/Tabs/Models/IListEntry.cs` | `d3677d92e29d6ab1e4759a4896876df239cd1c2f` | `ebcffa892f4c40708ac2eedb781b0051735b2416e444cbaf0ac42b19f80c71ed` |

The existing donor comparer tests were inspected at blob
`dccaa7df3757306dc2cde0bc489f3b11f7377901`. New portable tests use synthetic
labels and expected outcomes. The original extraction recorded the donor's MIT
licensing and distribution notices. The reviewed owned comparer and grouping
adaptations now use 0BSD, as recorded in the
[Presentation notice](../src/Slfx77.Multitool.Core/Presentation/NOTICE.md).
The original source hashes and historical extraction evidence remain unchanged.

## Resulting contract

`Slfx77.Multitool.Core.Presentation.NaturalStringComparer` is the single
algorithm implementation. Its `OrdinalIgnoreCase` singleton and nullable-string
`Compare` API preserve the donor behavior. The existing internal NMT type keeps
its namespace, class name, singleton and method signatures, forwarding the
comparison result without adjustment.

`Slfx77.Multitool.Core.Presentation.IGroupedListEntry` exposes
`bool IsChildEntry { get; }`. NMT's existing public `IListEntry` inherits it;
callers and implementations retain the same property API. A scoped source
search found no explicit `IListEntry.IsChildEntry` implementations that would
require a compatibility bridge. Grouping consumer behavior belongs to the
separate table extraction; no behavior is asserted by a marker-only test.

## Algorithm identity and complexity

The donor `Compare` and `IsAsciiDigit` declarations and bodies were extracted
from `git show` and compared against the new source after normalizing CRLF to
LF. Both comparisons were identical. Their normalized UTF-8 SHA-256 hashes are:

| Method | SHA-256 | Time | Auxiliary space |
| --- | --- | --- | --- |
| `Compare` | `a3c8d541a8b8b5d183d415b8c09f01ec2245000a33be654ef768a341c9f93ded` | `O(left.Length + right.Length)` | `O(1)` |
| `IsAsciiDigit` | `730f137b9febcc90991fcdc502a728b84bc134091c05124f34a7fa2011b62a72` | `O(1)` | `O(1)` |

The linear bound follows from advancing string indices, bounded rescans of each
numeric span, and at most one final ordinal comparison. Digits are compared as
spans; the implementation neither parses fixed-width integers nor allocates
numeric substrings. The NMT facade adds one method call and constant space.
Control flow remains the donor's; no complexity analyzer was executed and no
numeric analyzer score is claimed.

## Authored source hashes

These SHA-256 values identify the working-file bytes reviewed before integration.
Refresh this table if integration changes any of these files.

| Checkout-relative path | SHA-256 |
| --- | --- |
| Shared `src/Slfx77.Multitool.Core/Presentation/NaturalStringComparer.cs` | `5c136430ca0e3c0523aa48d2ac00ca585bbd03b1ce45613e97d6d227454631bd` |
| Shared `src/Slfx77.Multitool.Core/Presentation/IGroupedListEntry.cs` | `70d569793508449dc8290ab1489b2a07b8b9f2bd5d9d5a7a00e31d70065b80dd` |
| Shared `tests/Slfx77.Multitool.Core.Tests/NaturalStringComparerTests.cs` | `eaaf98a8defe9333c2e060bab8d6eab919f0f66f2c2dcdcfb9de73425c73bcb5` |
| NMT `src/NeversoftMultitool/Core/NaturalStringComparer.cs` | `852674792a10917e7a7927aeaa4218a3e04883bab9b754e848188fcfcb49a8c5` |
| NMT `src/NeversoftMultitool/App/Tabs/Models/IListEntry.cs` | `3cb11cd951ea35f75e4563c06043df24319115274c58980f2d890273d6dbfcac` |

## Verification scope

Static review independently checked every expected comparison sign and complete
stable-sort output in the new tests. Cases cover nulls, case-only equality,
multiple ASCII numeric segments, deferred leading-zero ties, 1,000-digit runs,
non-ASCII digits treated as text, and terminal-run/non-ASCII transitivity triples.
The five test methods provide seventeen xUnit cases when executed.

Tracked NMT changes passed `git diff --check`; the three new Shared C# files
were separately checked for trailing whitespace. Authored callables and public
contracts have XML documentation. No SDK, build, analyzer or test runner was
launched. Compilation, execution of both Shared and existing NMT comparer tests,
and table consumer acceptance remain integration checks.
