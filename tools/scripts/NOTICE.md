# Build coordination provenance

The shared build coordinator reuses the abandoned-owner-safe mutex-pool approach
and memory policy from BethesdaMultitool's build wrapper, and the invocation
contracts of the NeversoftMultitool/AweMultitool/OregonTrailViewer wrappers.

The owner's authorization applies the root [0BSD license](../../LICENSE) to
`Multitool.Build.psm1`, `build.ps1` and `application-build.ps1`. Their bounded
source-history review is recorded in the
[owned-source ledger](../../docs/owned-source-licensing.md#completed-scope-maintained-build-coordination---october-19-2026).
The coordinator extraction at `2d498be3` copied first-party MIT notices naming
Copyright (c) 2026 slfx77 and Copyright (c) 2021-2026. Those superseded copies
remain in Git history; the donor provenance above is retained.

This scope contains build admission and invocation code, not Blender or an
exporter implementation. Removing the copied Neversoft notice's generic Blender
distribution footer does not remove Blender's GPL or any genuine dependency or
distribution obligation. The separate
[Media.Blender notice](../../src/Slfx77.Multitool.Media.Blender/NOTICE.md) and
application exporter/dependency notices remain unchanged. This disposition does
not relicense whole donor applications or unreviewed tools.
