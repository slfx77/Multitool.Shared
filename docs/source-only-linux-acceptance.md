# Source-only Linux acceptance

`tools/validation/prepare-linux-acceptance.py --source-only` captures an app's
working source together with its pinned `shared/Multitool.Shared` Git submodule.
It does not read a sibling shared checkout to satisfy an app reference and does
not copy `.nupkg` files or create the historical package-consumer build target.

The root Shared repository and each shared submodule must be clean, including
nonignored untracked files. The submodule checkout must equal the app index's
unconflicted gitlink, with the canonical GitHub URL in `.gitmodules`. This admits
a staged pin during pre-integration validation: the manifest explicitly records
`gitlinkOrigin: index` and the app's base commit; it does not claim the app's
working changes have been committed. App files retain their actual byte hashes.
Shared files are read from the selected Git commit's blobs, preserving executable
modes and canonical Git line endings. Root/helper and module commits and trees,
Git blob identities, per-file SHA-256 hashes, exclusions, and the archive hash are
recorded in `source-manifest.json`.

Use `--repository "bmt=C:/path/to/isolated/BmtNativeViewport" --apps bmt` to
capture an isolated application candidate. Overrides require distinct selected
application names and existing absolute directories; unmentioned applications
keep their default workspace paths. The selected path is recorded in the
manifest, and the same source, gitlink and corpus-exclusion checks apply.
`shared` can select a separate clean shared candidate for standalone tests;
the tooling revision still identifies the repository containing this script.
Overrides cannot be combined with the package-only `--consumer-only` mode.

The existing flattened BMT `src/DDXConv` dependency is a separate boundary. Its
explicit baseline file catalog and current byte hashes are retained, with its
index gitlink identity under `legacyGitlinks`. `sourceClean: null` deliberately
does not assert that these working files match the imported Git commit. An
uncataloged secondary gitlink fails preparation instead of silently omitting its
source. Symlink/reparse source paths and nested links in shared Git trees are
refused. Corpus, output, build and Git metadata exclusions are recorded.

After committing the validation tooling and coordinating clean shared pins, a
source-only label can be prepared with explicit external inputs:

```powershell
python tools/validation/prepare-linux-acceptance.py --source-only `
  --label source-acceptance-example --apps shared bmt awt nmt otv `
  --corpus "awt=C:/path/to/AWT/Sample" `
  --corpus "nmt=C:/path/to/NMT/Sample" `
  --corpus "otv=C:/path/to/OTV/Sample" `
  --fixture "otv-dls=C:/path/to/gm.dls"
tools/validation/run-linux-acceptance.ps1 -Label source-acceptance-example -Phase prepare
tools/validation/run-linux-acceptance.ps1 -Label source-acceptance-example -Phase shared
```

Use the existing `bmt`, `otv`, `awt`, `nmt`, `awt-archive`, `awt-dialogue`,
`workflow`, or `neutral-scenes` phases for the required acceptance slice. The
wrapper retains the exact Bash script hash and serializes compiler work with the
Windows build wrapper. `prepare` verifies the archive before extraction and
creates a NuGet.org-only configuration. Source restores also pass explicit
`RestoreSources` and an empty `RestoreAdditionalProjectSources`; every build and
publish uses `--no-restore` after its locked restore. Complete app framework/RID
graphs are restored before selecting portable compilation. OTV retains its
separate full-matrix app restore and single-target test restore.
Its application project opts into the Windows target through
`EnableWindowsTargeting=true`; the source-only restore does not override
`TargetFrameworks` globally, which would incorrectly apply the application's
framework list to the single-target shared dependencies. Without that opt-in,
OTV still selects only its portable target on Linux.

Source-only corpus gates refuse missing explicit inputs before restoring. Corpus
directories are external links, never archived bytes; named fixture files also
carry hashes checked at use. No implicit original-repository Sample directory or
Windows DLS location is used in this mode. The BMT synthetic CLI gate and shared
tests need no corpus declaration; that fact does not add a private-corpus test
claim. An optional `MULTITOOL_ACCEPTANCE_CACHE_ROOT` selects the Linux cache/SDK
root; otherwise the maintained cache under the current user's home is used. The
pinned SDK must already be installed in that root's `dotnet` directory.

`verify-source-snapshot.py` checks every captured file before and after the phase,
including committed lock bytes, and verifies the actual restored project graphs.
Shared libraries must resolve as source projects within that app's archived
submodule, and other project references must remain within the captured app.
The restored feed set must be exactly NuGet.org. Known committed package-consumer
examples remain hash-accounted historical source files; they are explicitly
listed in the verifier receipt and never restored by a source-only phase.

Omitting `--source-only` preserves the earlier package-era snapshot behavior.
`consumer` and `neutral-consumer` remain available for those historical labels;
they fail explicitly for source-only labels. Earlier immutable archives/scripts
and package versions are unchanged.

The focused Python tests use disposable real Git histories and synthetic assets
graphs. They cover canonical blob capture, checkout-independent project paths,
dirty/mismatched pins, forbidden links, changed bytes, stale packages, public feed
enforcement, DDX-style baseline accounting and the actual preparation CLI. The
Linux-only Bash harness uses a synthetic SDK stub to check preparation and
package-phase refusal; it does not count as an application build or publish.
Successful real Linux application gates remain separate evidence.
