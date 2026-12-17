# Evaluated Windows project-reference checkpoint

Canonical source `83a40b29078cd148cec27546d7efc19c6e576285` captures evaluated API versions
and resolves one highest compatible same-runtime Windows source target. Explicit
overrides, portable fallback and unknown/ambiguous boundaries remain.

Normal Release/Full builds passed: 19 warnings initially and 2 retained test
warnings after fixture repair, zero errors. All 50 affected cases pass, including
13 new cases; nine required source documents across producer/test/deployment
bindings match. The first 37-pass/13-failure result is preserved, with its test-only
repair documented. Existing MsBuildReader diagnostics remain debt.

AWE already supplies its explicit 19041 overrides. This does not establish a
broken AWE reference, current consumer graphs, complete NuGet compatibility,
application adoption or milestone completion. No consumer pin or GUI changed.
See the [receipt](devtools-windows-target-binding-20261017.json).
