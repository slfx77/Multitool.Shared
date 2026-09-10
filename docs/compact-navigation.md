# Compact Explore navigation

Data, Maps, and Assets belong to the native left navigation under Explore. The
shared shell exposes persistent navigation items and content presenters; each
application mounts its implemented views under them. One source toolbar remains
above the workspace. Opening Settings or Recovery keeps those destinations active
while background source work finishes.

Category filters use dropdowns or expandable checkbox panels. OTV's category
controls select files for batch conversion, so their new checkbox flyout is
labeled Categories and describes that selection behavior. Its recursive file
checkboxes and Select All/Deselect All commands retain their existing meaning.
AWT's texture filters already use dropdowns, text, and a checkbox. Bethesda's
existing raw-results type filter already uses a checkbox dropdown; its Records
view has search and sorting.

Application-owned media views remain mounted while navigation changes. AWT and
NMT expose distinct native media and map views as navigation children. Rendering
and playback controls stay beside their previews. Bethesda retains Records,
Dialogue, Actors, Reports, both map renderers, and independent Recovery tools.

The shared shell no longer creates a horizontal Data/Maps/Assets button row.
Bethesda's embedded gallery also removes its redundant tab strip and source
header. The measured asset-tree top moves from 198 to 82 pixels in the same-sized
window, recovering 116 vertical pixels. Its export commands wrap at 850×650;
empty export feedback occupies no row. AWT's Data detail panel fits at 900×700.

## Verification boundaries

The immutable shared package version is `0.1.0-preview.20260909.10`. Package and
source hashes are retained in `TestOutput/pending-neutral/package-source-v10.json`.
No public package or application release is implied.

AWT's final responsive Windows build has zero warnings/errors. Its 42 native
checks cover all seven views, parent navigation, keyboard Enter, theme changes,
source and Settings retention, compact details, and an animated `3Darrow.ASE`
preview. The earlier archive check exported four byte-identical files and checked
selection, bitmap preview and WAVE playback before the final margin/column fix;
the exact binary boundary is recorded. See the AWT worktree's
`docs/compact-navigation.md` and `TestOutput/pending-navigation/awt/final-acceptance.json`.

Bethesda's compact layout builds with zero warnings/errors with application
analyzers disabled. Native navigation, keyboard, retained selection, independent
Recovery input, Settings and wrapped-command geometry checks pass. A further
check exposed hidden feedback when an initially collapsed TextBox relied on its
TextChanged event to become visible. The explicit text/visibility update fixes
that dependency; the corrected build has zero warnings/errors and all seven
native checks pass with no gaps. The final screenshot visibly shows the error
after selection clears, while the initially empty row remains collapsed. The
preceding navigation bundle passes 46 focused published CLI commands and the
actor inventory GUI suite; the subsequent source change only affects export
feedback presentation. Both binary boundaries and unsuccessful attempts are
retained in the receipts. The final published bundle also passes all eight native
navigation/export checks, including byte-identical extraction of exactly one
checked PNG through the native destination picker, excluding unchecked assets.

The final Bethesda source also passes 247 focused Linux tests and all 46 checks
through its self-contained published Linux binary. Locked restore and publish
leave all four dependency lock files unchanged. The Linux test build retains
70 existing analyzer warnings; its successful execution does not close that
backlog. Source archive, dispatched script and binary hashes are recorded in
`TestOutput/pending-navigation/bmt-final-acceptance.json`.

OTV's clean Windows build and published category-selection checks pass, including
both native picker cancellations and source replacement. Its final bundle passes
the localized Categories accessibility label, keyboard navigation and 800×520
wrapping check. Linux locked restore, build and publish preserve both app/test
locks; 163 tests pass with seven explicit Windows-fixture skips. The published
Linux binary catalogs 521 resources, converts all 421 supported items, and renders
MIDI with an explicit DLS bank. Its twelve accepted files are integrated with
preservation backups; the receipt is
`TestOutput/pending-navigation/otv/acceptance-final.json`.
NMT's ordinary-DDM and explicit ZIP adapter passes 103 focused Linux tests with
no skips. Its Windows build has zero errors and 164 existing warnings. The final
published bundle passes ten native navigation, source retention, keyboard and
850x650 checks across all seven destinations. Input rows and fifteen empty-pane
source buttons are removed while output/options and Maps cross-navigation stay
available. Real textured loose/ZIP previews were checked before the final
XAML-only corrections; exact binary boundaries remain recorded. Published Linux
exports pass semantic/Khronos checks, and the corrected standalone package
consumer passes fourteen checks. Its 23 accepted files are integrated with
preservation backups; the receipt is
`TestOutput/pending-navigation/nmt/acceptance-final-v10.json`.

Local screenshots, exact source/binary hashes, unsuccessful attempts, focused
harness corrections and completed receipts remain under
`TestOutput/pending-navigation/`. Complete GUI, minimum-OS, localization and
cross-platform coverage across the modernization program remains outstanding.
