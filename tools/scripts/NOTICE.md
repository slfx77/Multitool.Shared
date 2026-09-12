# Build coordination provenance

The shared build coordinator reuses the abandoned-owner-safe mutex-pool approach
and memory policy from BethesdaMultitool's build wrapper, and the invocation
contracts of the NeversoftMultitool/AweMultitool/OregonTrailViewer wrappers.

Both donor repositories use the MIT license. Bethesda names Copyright (c) 2026
slfx77; Neversoft records Copyright (c) 2021-2026. Preserve their exact notices in
`LICENSE.ApplicationBuild.md` and `LICENSE.NeversoftBuild.md` with these scripts.
This extraction does not change the existing applications' license terms.
