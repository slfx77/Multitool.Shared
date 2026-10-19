# Evaluated Windows project-reference compatibility

An exact target-framework name no longer overrides incompatible evaluated Windows API or projection metadata. Explicit incompatible targets remain unresolved. Implicit requests can select an existing compatible Windows or portable target; missing or malformed Windows metadata remains unresolved.

The affected Full Release test-project build passed **19 warnings / 0 errors**. All **27 cases across 17 methods** passed, with no failures or skips, including eight new regressions. Passive correspondence confirms four source documents across five occurrences, three PE/PDB pairs and the four actual executed payload hashes. The two changed sources emitted no diagnostics; an unchanged fixture-helper warning and other diagnostic debt remain.

The [validation receipt](validation/project-reference-evaluated-windows-20261019.json) retains the exact input and test identities. The private binder needed a script-root correction; builds and tests were retained unchanged. This fixes resolution behavior; it does not refresh repository-wide graph artifacts or complete the remaining dependency, quality and release work.
