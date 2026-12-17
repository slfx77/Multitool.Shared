# Handoff reconciliation — 2026-09-12

This follow-up reconciles [handoff commit `4aa6685`](handoff-2026-09-12.md) with
the relocated working repositories and retained evidence. It preserves the original
handoff as a historical record. Its phases describe that session's work; they do
not establish completion of the broader [modernization program](program.md).
The thumbnail and waveform additions remain part of the unfinished application
migrations, along with native viewer parity and the existing domain work.

## Workspace and durability

The workspace is now `C:\dev\Multitool`. Historical receipts retain their original
execution paths; relocated input lookup does not make them new executions.

| Directory | Observed HEAD | Branch |
| --- | --- | --- |
| `Multitool.Shared` | `4aa6685` | `main`, clean before this reconciliation |
| `AweMultitool` | `24f5348` | `migration/foundation-pin` |
| `BethesdaMultitool` | `c94ac2f1` | `main` |
| `NeversoftMultitool` | `83b7ec3` | `migration/foundation-pin` |
| `OTWINRe` (OregonTrailViewer) | `c0a10ee` | `migration/foundation-pin` |
| `CorpusTool` | `1f85d83` | `main`, clean |

The application trees contain preserved implementation changes; their commits do
not represent every tested working-tree change. `AweMultitool` replaces the former
`JimmyPCTool` directory and `BethesdaMultitool` replaces `Xbox360MemoryCarver`.

The new AWT and OTV commits are now protected in fresh `--all` Git bundles at
`D:\MultitoolBackup\20260912\codex-handoff-145102`. Both bundles were independently
restored into bare repositories, passed `git fsck --full`, and reproduced the exact
migration branch commits and foundation gitlink `276b16431dbaff7f7b98642e0b91cdee91e6dc30`.
Original HEAD, branch, index bytes, porcelain status and refs were unchanged.
All five existing build wrappers were also copied with matching source/copy hashes,
including BMT's ignored 354-line wrapper and AWT/OTV's untracked wrappers.

The receipt is
`TestOutput/handoff-reconciliation-20260912/durability-v1.json`, also copied to the
backup directory as `receipt.json`, SHA-256
`40a84c110fe033bb8cfe8ac192a521a8a34fc526a48ed8ef8bbce4e287cec8cf`.
This refresh protects the new commits, existing refs and wrapper bytes. It does
not replace the earlier dirty-source snapshots or copy private corpora.

The new review artifacts and their referenced hashed `TestOutput` inputs also have
verified copies under that backup's `review-evidence` directory: 35 files,
6,948,655 bytes. `review-evidence/manifest.json` records each source/copy hash;
its SHA-256 is `43aa65b67cc36693ea1660baaff4da17e6e91777ae6b98dce156dec0662911e7`.

## Verified corrections

**Consumer pins.** AWT and OTV have committed pin checkpoints with unchanged
recorded build/test results. Publish was not measured at either pin, so the full
[gate-1 criterion](phase4-gate1.md) remains unverified. Their new commits make a
recursive checkout possible; they do not by themselves prove that a clean checkout
contains the tested dirty application implementation.

**NMT warnings.** Re-parsing all before/after diagnostic lines gives 521 → 538
distinct file/line/column/code identities: 164 application and 357 test warnings
unchanged, plus 17 imported SharpGLTF warnings. The earlier figure of 248 does not
reproduce. MSBuild's reported totals remain 685 → 702. All five files responsible
for the added diagnostics match the pinned upstream manifest byte for byte. This
supports a narrow documented imported-warning exception, without establishing a
complete gate pass. Both suites still contain the same one failing test; publish
was not run; and the after-build log places SharpGLTF in Debug while its consumers
use Release. Moving Media to the patched source dependency is an implementation
change whose deployed payload still needs validation.

NMT's index still holds the older `cd274212` gitlink while the submodule working
tree is at `276b1643`. Unrelated staged SampleGenerator deletions are also present.
No application commit was made during reconciliation. The detailed reproducible
comparison and raw-log hashes are in
`TestOutput/handoff-reconciliation-20260912/nmt/review-receipt.json`, SHA-256
`baa3e3622176355836dda9b1e33f7cdb72922ee1c01c7970105339594be46459`.

**Native inspection.** The camera and inspection bridge are already merged at
`cf2156f`; the deferred capture-release fix supersedes the earlier resize-crash
investigation. Four retained native runs report 29/29 outcomes each. The missing
independent geometry check has now been executed against those retained traces:
the unchanged frozen scalar oracle passes all 40/40 observations, with all ten
phases present in each trace. No fields, tolerances or schema were changed, and
all ten frozen references retain their recorded hashes after explicit relocation.

This closes the retained-trace geometry check only. The historical receipt names
`271ec6a`, while its runner uses geometry reporting added at `76388e7`; it does not
bind executable/PDB hashes or the intervening source diff. Source/payload
correspondence and refreshed camera readiness remain open. Material visibility,
highlighting, source navigation and application parity require their own gates.
See [native inspection evidence](native-scene-inspection-gallery.md) and
`TestOutput/handoff-reconciliation-20260912/native/scalar-review-v1.json`, SHA-256
`eea333a1d71e75fd87488aabaf7c88c7c1d0f8cd174dce2924d2f4dbd4e58f70`.

## Continuing the existing program

- Keep BMT's isolated compiler default. The recorded memory measurement does not
  justify changing it solely for speed. Shared retains its landed wrapper change;
  cross-repository build-slot coordination still needs implementation and validation.
- Finish consumer gate evidence, including the NMT dependency configuration and
  published payload, while preserving staged application work. A pin checkpoint is
  distinct from committing and validating the full migrated application.
- Refresh source-bound native readiness, then implement AWT's defined
  `--viewer-parity` reference gate, beginning with eligible ASE models. The existing
  renderer remains until native fidelity passes. Continue NMT, BMT and applicable
  OTV controls through their [assigned workflows](application-migration-workflows.md).
- Preserve the remaining material-preparation extraction, media/browser migrations,
  characters/dialogue, maps, recovery and quality requirements. BMT's 534-line
  material policy extraction is implementation work, not a census update.

This reconciliation ran Git restore verification and offline evidence analysis.
It did not run a new SDK build, publish, GUI session or application suite, change
application source, or push any repository.
