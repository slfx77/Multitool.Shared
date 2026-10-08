# Preview and source retirement integration

October 8, 2026. This is a bounded component checkpoint within the existing
M1-M6/TB1-TB6 program, not application or release completion.

## Neversoft

Runtime `175a01f446c686b969878a98ba1fc00fe57c5a01`, receipt `7c60dd16`,
adopts exact Shared `7115012f84feec303b4a55446cbd089016517ed1`.
Static and animated Models/Levels previews now share bounded latest-only
preparation. Clearing cancels and drains old work without closing admission;
window shutdown drains preparation before releasing the compatibility renderer.

Full Windows build: **318 warnings, zero errors**. Five pre-existing scan
cancellation findings remain in changed files; introduced findings were repaired.
The initial 56 focused Shared tests passed, and the final cleanup candidate also
passes all 56 tests without skips. The later canonical build does not replace the
recorded NMT payload.

Actual GUI observations on the final NMT payload: Spider-Man's `spidey.psx`
loads with 516 displayed triangles, 18 bones and 300 animation entries. Playback,
pause at 0.65 seconds, switching to `anim_3`, panel collapse and return navigation
work. Maps loads `l1a3_g.psx`; its top-view camera preset responds. Normal window
closure drains and the owned process exits. These are interaction observations,
not independent model/animation fidelity certification. UIA occasionally returned
the previous pane's tree; navigation evidence relies on the reviewed screenshots.

- [Paused model](../../TestOutput/preview-retirement-20261008/nmt-spidey-paused.png)
- [Level top view](../../TestOutput/preview-retirement-20261008/nmt-level-top.png)
- [Exact source and payload evidence](../../TestOutput/preview-retirement-20261008/nmt-candidate.json)

## Shared and AWE cleanup retry

Shared `69c3d9f7fa4917ce633c6ae56f3c89e8993a7029` retains failed catalog
leases, drains every admitted load and exposes cleanup-only window retries.
Original operation errors remain observable without replaying the operation.
Failed cleanup continues to prevent native closure until ownership is released.

Final Core Full build: **755 warnings, zero errors**; affected tests **56/56**.
Gallery Full build: **486 warnings, zero errors**, including an unchanged
ValueTask finding in the old reentrancy fixture. Three new real-window cases
pass **23 assertions**: failed cleanup retry, successful-but-deferred initial
cleanup, and an operation error after ownership has already retired. All probe
processes close. One initial launch-path mistake and a recovered automation
geometry failure are recorded as harness limitations, not application failures.

AWE `01ad8c6605ddc12e8448a354b741d9374426abd8` adopts exact Shared
`69c3d9f7`. It preserves late workspace retirement and cancels/drains its seven
folder catalog owners first. The locked portable build passes (**553 warnings,
zero errors**) and all **eight** affected workspace tests pass. The final Full
Windows build passes (**40 warnings, zero errors**), with no diagnostics in the
changed application files. All 40 are existing ImageSharp 3.1.12 package
advisories repeated across the build graph. The initial Windows build's two
new binding findings were repaired before this final build and GUI run.

On that final payload, actual AWE navigation exercised Scripts, Textures, Models,
Audio, Levels, Scenes and Walk grids against the existing DDS/frame fixture folder.
Textures discovered seven images and displayed DDS and PNG previews. Models
displayed the native two-triangle fixture; the other catalogs were empty as
expected for this folder. Returning to Textures retained its preview. Refresh
reset the old preview, rescanned seven images and allowed a new PNG selection.
Normal title-bar closure exited with code **0** and empty standard-error output.
This validates ordinary catalog navigation and shutdown, not injected cleanup
failure in AWE, slow-scan cancellation or game-model rendering fidelity.

- [Refreshed AWE texture preview](../../TestOutput/preview-retirement-20261008/awe-refreshed-preview.png)
- [AWE normal exit](../../TestOutput/preview-retirement-20261008/awe-gui-exit.json)

[Cleanup source, payload and probe evidence](../../TestOutput/preview-retirement-20261008/source-cleanup-candidate.json)
retains exact hashes and the historical candidate boundaries.

## Remaining gates

NMT native viewer adoption, complete scanner/export ownership, synchronous
conversion cancellation latency, hidden animation deactivation and forced
in-flight replacement/shutdown remain open. Shared native probes do not certify
every AWE pane or unrelated raw-lease owner. Broader material/animation/export
fidelity, GUI coverage, platform builds, quality and release readiness remain open.
Restore also reports existing ImageSharp package advisories; dependency remediation
remains part of the quality track. No desktop-wide settings, private corpus files,
peer pins, public remotes or release artifacts were changed. Evidence is bounded;
no backup, repository copy or WSL startup was used.
