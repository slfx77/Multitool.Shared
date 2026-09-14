# AWE shared panels and retained animation captions

The shared native panel composition is implemented at Shared
`c66326b54a0dbda81417d4245fa8f2f02a200c01`. AWE adopts it in Audio at
`e70428ae1be623bf3b70f13998b452ad0549fdd2`; the final verified consumer is
`76ea00b6af31f40b4618d2bcf81d4853cec2a534`, which also constrains the Models
path toolbar. This is one component increment within the existing six milestones.
Other consumers retain their pins, and AWE's remaining migrations stay open.

[The compact acceptance record](validation/awt-collapsible-panels-20260914.json)
identifies exact builds, payloads, fixtures, reviews, successful checks and earlier
failed attempts. Private fixtures were read in place. No payload copies, new
checkouts, backup generations, pushes or releases were made.

## Implementation and consumer adoption

`CollapsiblePanel` owns the native card, header/content slots, disclosure commands,
collapsed strip and accessibility group. It extends the existing
`PanelCollapseController` and retains its focused content, width units and optional
splitter. `PanelWidthClamp` now has explicit attachment retirement; its sizing
arithmetic is unchanged. Both attachments are disposed by their existing owner.

AWE Audio uses this actual composition around its retained browser and inspector.
The central native player remains mounted. Collapsing a side panel does not stop
playback; leaving Audio stops and resets it. Panel state belongs to the retained
window and is not written to preferences. Browser mode preferences remain a
separate, persistent setting.

AWE's Granny animation choices retain native identities independently of their
translated labels. The Models path toolbar now gives its full path a bounded
column, preserving ellipsis, actions and existing viewer ownership.

## Verified boundary

| Check | Result |
| --- | --- |
| Shared native panel probe | 11 cases, 62 assertions: slots, native groups/commands, Pixel/Star/Auto widths, optional/hidden splitter, focus restoration/fallback, no center-focus theft, localization and disposal |
| Final AWE Release build | Pass; 23 application warning emissions, no errors. Dependencies were reused; this is not warning remediation. The preceding full panel build emitted the unchanged 48-warning multiset: 23 application, eight Shared-owned and 17 documented upstream warnings |
| Actual GUI payload | Six assembly/PDB pairs matched source; 641 runtime files, 248,915,856 bytes. Mutable WebView user data excluded and retained in place |
| Portable AWE regression | 605 passed, 191 explicit corpus skips, zero failures at `e70428a`; subsequent `76ea00b` is XAML-only |
| Audio visual and UIA checks | Retained source, query, selected row, export controls and native player; collapse/expand widths and focus; progressing playback; stopped/reset navigation; visible English/pseudo cards and collapsed commands |
| Physical input and restart | Real 40-pixel pointer drag resized the browser by 36 pixels after an observed initial dead zone; subsequent steps each resized by ten pixels. Six Space-key transitions retained actual resized widths, focus and playback. A second normal launch restored expanded/default widths at the same DPI and geometry |
| Preference isolation | Both preference files remained byte-identical during panel actions, first shutdown and second launch. No restoration occurred between launches; original pre-test bytes were restored only at final cleanup |
| Granny 1 captions | Actual private model; two exact option identities; selected own animation and model row retained; English/pseudo labels correct while closed, before reopening, and after reopening. Normal process exit and unchanged payload |

The physical drag check accounts for the observed initial movement using a bounded
allowance recorded alongside the system drag metric. This is evidence for the
measured environment, not a guarantee that WinUI manipulation thresholds equal
that metric on every system. The actual Sizers package is 8.2.251219, whose
[pinned implementation](https://raw.githubusercontent.com/CommunityToolkit/Windows/a6b4dc451c0e54dd29f58743894a956100e7f713/components/Sizers/src/SizerBase.Events.cs)
forwards cumulative manipulation translation. Microsoft documents a small initial
[gesture-distance deduction](https://learn.microsoft.com/en-us/uwp/api/windows.ui.input.gesturerecognizer.manipulationexact);
the precise connection to this four-pixel observation remains an inference.

Earlier black-client captures remain failed visual evidence. An unchanged gallery
window rendered after guarded pointer input following 55.5 minutes of inactivity;
subsequent AWE captures rendered normally. This establishes an idle/input
correlation without identifying the exact monitor/compositor cause or changing
power/graphics policy.

The legacy model viewer also interrupted outer-window descendant enumeration.
A bounded native raw-tree traversal that skips browser descendants recovered the
actual native inspector peers without changing the application or relaxing caption,
selection or identity assertions. The final run used 19 complete raw searches
(maximum 103 nodes and 206 ms) alongside 41 ordinary lookups. This is an automation
retrieval correction, not a claimed accessibility repair.

## Remaining work

Other AWE panel adoptions and full workflow registration remain open. The next
consumer layout is Gen4, followed by the remaining mapped panes. Levels story
options and Granny 2 captions still need their own runtime checks. Existing English
animation notes/property values and clipped legacy camera commands under long
pseudo text remain actionable localization/layout gaps.

Audio's current rows do not expose checked-export tiles; these checks preserve
actual row selection and existing export options without claiming checked-export
adoption. Bounded custom codecs, broader media/source-replacement stress, native
renderer/animation fidelity, other applications, Linux/macOS and publish gates
remain under their existing milestones. Scoped source-hashed reviews do not
complete the program-wide callable/analyzer/licensing inventory.
