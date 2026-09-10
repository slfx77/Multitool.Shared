# Windows publication: actor inventory and FaceGen readers

The local self-contained Windows bundle was published from the accepted actor,
TRI, EGM and portable-path source on September 9, 2026. It retains
`net10.0-windows10.0.19041.0`, minimum Windows 17763, `win-x64`, and the existing
untrimmed GUI deployment. No public release was made.

The 120,421,607-byte executable SHA-256 is
`d899bae919ee3354e8f3da8a93604cf22590cdecd21e8ef69cf9c9e6646f579c`.
Before publishing, the accepted assembly/PDB identity and all 3,048 available
source checksums matched; 143 virtual generated documents were recorded
separately. Assembly SHA-256:
`af249c5024da850f0f3e76513da46df5120dd57bb55ae96d5ed3538762812868`.
The underlying combined Windows build had zero warnings/errors with analyzers
disabled. The separate Linux analyzer run retains 70 attributed preexisting test
diagnostics; these Windows checks do not clear that backlog.

Publishing under the machine-wide build mutex used `--no-build --no-restore`,
the Windows framework, and explicit `-r win-x64`. The DDXConv reference now
removes application deployment overrides, so the same explicit RID that previously
failed also succeeds. Publication had zero warnings/errors and reused the
validated 124-permutation, 1,512,361-byte shader pack.

All 46 checks pass through the published executable's `--no-gui` route: 17
existing browser/dialogue/LIP/sidecar commands, 12 seeded-inventory commands,
and 17 TRI commands. Helpers now expose an optional `--no-gui` flag; their
portable invocation is unchanged. Exact stdout, stderr, exit codes, exported
fixture checks and executable hashes are retained.

Two complete GUI runs pass, including a final isolated run. They verify explicit
seed/level application, repeated generation, unapplied seed edits, level-driven
regeneration, fractional input rejection, authored-mode restoration, explicit
empty inventories, and clearing state on actor/source replacement. Owned
processes 61368 and 77608 exited; both GUI logs have no ERR/FTL entries.

An initial GUI run stopped at the level-change check after repeated generation.
It ran alongside an incorrectly invoked CLI helper without `--no-gui`; that
helper did not produce a successful CLI receipt. The cause of the first GUI
failure is not established. Its log and UI Automation snapshot are retained,
and it is not counted as a passing run. No application code was changed between
the initial attempt and the two complete passing runs.

Evidence is under `TestOutput/windows-publish-bmt-actors-v1`, especially
`receipt.json`, `published-files.json`, `pdb.json`, the three CLI summaries and
`actor-gui-{retry,isolated}.log`. This is focused acceptance for the new actor and
reader increment. The full keyboard/resizing/theme/localization matrix, minimum
OS and clean-machine checks, EGM CLI/render adoption, and immersive playback
remain outstanding. Private Boone geometry evidence remains separate from the
synthetic published-command fixtures.
