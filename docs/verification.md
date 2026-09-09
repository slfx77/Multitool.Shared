# Modernization verification

Evidence below was produced on September 9, 2026 from isolated source snapshots.
Private inputs remain outside the repositories. Generated logs and exported private
assets remain in ignored artifact directories. An application build is distinct from
an analyzer cleanup, a complete regression suite, and interactive media validation.

## Shared packages

All four packages exist as immutable local versions `0.1.0-preview.20260909.2`
and `0.1.0-preview.20260909.3`. The `.3` package pass includes the package README
and completed without warnings. WinUI packages contain
`lib/net10.0-windows10.0.19041`, retaining minimum Windows version 17763.

Core's original 19 tests passed on Windows and Linux. Five additional loose-folder
tests cover recursive identities, caller-owned streams, foreign references, empty
enumeration cancellation, and linked descendants. Windows requires a symbolic-link
privilege for the last test; unavailable privilege is an explicit skip. The updated
suite's platform results are recorded after execution.

The new glTF export suite passes 8 tests. Its round trip checks hierarchy, skin,
morph and transform animation, materials, and native extras. Other checks cover
stream ownership, cancellation while writing, and existing-output preservation.
This validates the shared GLB writer; it does not complete every application's
neutral mesh adapter or establish visual parity for every native renderer.

DevTools passes 5 tests on both Windows and Linux. All 16 generated baseline SVG
projections parse as XML, including source labels containing control characters.
Baseline graph and review-queue counts are recorded in
[the inventory report](../src/Slfx77.Multitool.DevTools/BASELINE.md). The queues are
unreviewed. They do not represent completed complexity analysis.

The integration tool passes 6 Python tests covering previews, conflict refusal,
backup preservation, repeated integration, additional increments, and restoration
of baseline files after an earlier implementation.

## Application checks

| Application / increment | Executed evidence | Remaining limits |
| --- | --- | --- |
| Bethesda Explore, settings, actor inspection | Portable build and 96 focused tests; full Windows build; synthetic actor CLI JSON; GUI first-open statistics/inventory, level-dependent candidate count, navigation, Recovery input independence, and visible workflow options | Full analyzer cleanup, seeded inventory generation, native equipment parity, every corpus and every GUI scenario remain outstanding |
| Awe Explore and settings | Windows and portable solution build; 329 default tests; 38 focused corpus/workspace tests; GUI startup, all seven panes, remembered view and source refresh | One existing AudioCatalog S108 warning; archive-backed GUI source, full localization, and complete playback/export interaction coverage remain outstanding |
| Neversoft Explore and settings | Portable and Windows compilation reached; focused tests and GUI checks identified and corrected resource embedding and synthetic archive-fixture defects | Final corrected migration/export checks still in progress; existing analyzer backlog remains |
| Oregon portable CLI | Windows build and 165 tests with corpus; 521-resource PE scan; 421 successful resource conversions; Windows executable CLI routing | Published Linux corpus conversion and explicit-font rendering are recorded after execution |
| Oregon Explore and settings | Both target builds with no warnings/errors; 170 Windows tests with no skips, including source/resource-language identity, retirement, captured conversion paths and preferences | GUI smoke and updated Linux snapshot checks still in progress |

Each application's `docs/modernization.md` contains its exact local commands and
artifact locations. Application compiler/analyzer settings are part of that
evidence; a zero-warning build with analyzers disabled is not a quality-pass result.

## Linux execution

Validation runs in Ubuntu under WSL using an isolated official .NET SDK 10.0.400
installation in `/home/slfx77/.cache/multitool-modernization-20260909/dotnet`.
Source-only archives contain Git-cataloged files from the isolated checkouts,
excluding corpora and existing build products. Private fixtures are referenced
through a read-only-use `Sample` symlink. Builds acquire the Windows workspace's
machine-wide compiler mutex before invoking WSL.

The initial source snapshot passed shared Core's 19 tests and DevTools' 5 tests.
Oregon's portable build completed without warnings/errors. Its 165-test suite ran
with the corpus present, but the earlier suite silently returned from Windows font
tests on Linux. The updated suite now marks those platform gaps explicitly and must
be run before treating its test count as full platform coverage.

Oregon was published with `-f net10.0 -r linux-x64 --self-contained true
-p:PublishSingleFile=true`. The published ELF executable runs `--help` and
`capabilities --json`. This is an executed binary smoke test, not only a portable
compilation. Updated application/package source, Linux conversion, and other
application published-binary checks remain in progress.

No macOS host has been validated during this pass. No public package publication
or application release has occurred.
