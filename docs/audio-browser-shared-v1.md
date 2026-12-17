# Shared native grouped audio gallery candidate

This increment extends the existing `ThumbnailGallery` used for textures. It
adds native group headers and audio presentation seams needed by the AWT Audio
adapter; it does not complete TB2 or introduce another browser or player.
The source base is `91d451237e68252e26e8e1a3ccd8171abecc30d5`.

## Integration contract

`ThumbnailGroup` borrows the exact `IEnumerable<ThumbnailTile>` supplied to its
constructor. Passing `ReadOnlyObservableCollection<AudioEntryRow>` through
covariance retains the original collection and `INotifyCollectionChanged`
identity. No group, leaf, source asset or decoder is cloned or owned by the
gallery. Sources must be repeatable native-compatible collections, mutated on
the owning UI thread; mutations require collection notifications. Labels are
display values, not group or occurrence identities.

`SetGroupedSource` installs one `CollectionViewSource` with `IsSourceGrouped`
and `ItemsPath="Items"` on the existing GridView. `ClearGroupedSource` detaches
only this grouping and clears its active native source. Directly assigning a
new flat `ItemsView.ItemsSource` also detaches grouping. Existing flat texture
sources, templates, source loaders and default thumbnail mode are retained.
Both layouts use their existing virtualizing `ItemsStackPanel` or
`ItemsWrapGrid`; no nested list controls or live media renderers are created.

Applications control `IsExpanded`, `CanExpand`, current leaf projections,
loading and filtering. A native header button raises
`GroupExpansionRequested` with the current group object, independently from
leaf selection. Setting expansion does not change `Items`. Empty groups retain
headers, including collapsed containers and parent-name-only search matches.
Group metadata and chevrons notify the existing header template immediately.
The gallery rejects stale header activation after group/source removal.
Nonexpandable headers remain keyboard-focusable and expose their metadata;
only their chevron and expansion callback are suppressed.

Grouped sources disable automatic current-item synchronization before being
attached. On detachment, the native grouped source is removed before restoring
the prior synchronization policy. This prevents an implicit first-entry
selection from being introduced by the grouping API. Actual keyboard and
selection behavior still requires the native checks below.

`ThumbnailTile.ListCaption` defaults to the existing compact `Caption`; adapters
may supply a fuller localized list summary. Default tooltip metadata includes
the list summary. `NoArtworkGlyph` defaults to the existing image marker.
`CanRequestThumbnail=false` suppresses the gallery's artwork-request event while
retaining the intentional placeholder. An actual failed decoder request still
uses the existing failure glyph. Audio adapters can use the music-note glyph
without creating a decoder request, cache entry, or fake failure. These values
are presentation capabilities of a stable tile; changing thumbnail eligibility
after realization is not a scheduling mechanism.

## Ownership and costs

The gallery observes the original outer and leaf collections directly rather
than relying on .NET notifications from the native collection view. It retains
reference-membership sets for currently projected groups and leaves so a
child reset retires removed bitmaps without clearing unrelated groups. Realized
native containers map to their exact tile with a per-tile count. A repeated leaf
can appear in more than one group or flat position: recycling one container
releases its bitmap only after the last presentation retires. Rebinding a
container retires its prior mapping; source and full resets clear all mappings.
Flat removals inspect remaining source references before retiring repeated leaves.
Source membership is O(G + N) references, plus O(C + R) realized container/count
bookkeeping, separate from native virtualization and
decoded image budgets. A changed leaf collection rebuilds only its membership;
outer changes reuse unchanged memberships. Native view, event subscribers and
source enumeration costs remain external. Hash operations have expected
constant cost, not a guaranteed adversarial bound. The source-hashed callable
review records those assumptions and realized-item/group cross-product work.

Mode changes keep the native source and group/leaf objects and use the existing
separate mode scroll offsets. Group projection notifications preserve native
anchoring and offsets so expansion and recovery do not force a jump to the top.
Grouped callers explicitly use `ResetScrollPositions` when source or changed
query results should start at the beginning; the fixture observes actual
collection changes to avoid resetting unchanged queries. Existing flat filter
reset behavior is retained. Preview, checked export selection, retained
media sessions, source leases and pending recovery jobs remain application
responsibilities. The gallery never starts media or recovers a container.
Subscriber or native binding exceptions are propagated; no transaction or
rollback of native event delivery is promised. Disposing the gallery detaches
its grouping, collection observers and native bitmaps before the application
disposes its projections.

## Bounded native fixture and acceptance still required

The ControlGallery's **Grouped audio browser** destination uses the production
gallery, toolbar and filter controller. Four stable groups contain 520 initial
distinct synthetic leaves in 521 source positions, with at most eight more
created on first deferred expansion. The last leaf in the first group is also
the first leaf in the second group, retaining the exact same object. At most
528 distinct leaves occupy 529 positions. Only that repeated leaf advertises
synthetic artwork. The existing `ThumbnailLoader<int>` decodes a source-colored
RGBA square capped at 384 by 384 pixels (576 KiB); its existing session,
generation, cancellation and cache behavior govern publication.
Two containers and neighboring leaf filenames deliberately have duplicate
labels. A permanently empty, nonexpandable container and a deferred container
exercise focusable empty headers. No audio file is decoded or played in this fixture.
All other audio leaves intentionally have no artwork and must raise no decode
requests.

`Gallery.AudioGroups.State` reports actual source-reference retention, native
item count, projected count, typed collection identity, original leaf identity,
realization, loaded native containers and actual bitmap presence of the repeated
leaf, old-source visual retention, header activations, native selection changes and unexpected no-artwork
requests. These observations are not a generated
parity verdict. Fixture captions and metadata use the same live language owner.

The source was inspected and XML/diff/source-parser checks are recorded in
`docs/complexity/audio-browser-shared-v1.json`. No C# compilation, native
fixture execution, performance measurement or AWT playback acceptance has run
for this increment. The existing memory admission threshold is not bypassed.
Required checks after a guarded build are:

1. Open the fixture in List mode: four headers, 512 leaves and no initial leaf
   selection or artwork requests. Keyboard-activate expandable headers separately
   from leaf selection; focus the nonexpandable empty header and inspect its
   tooltip/help metadata without an expansion callback.
2. Search `voice-000`: both duplicate-named indexed groups retain their distinct
   objects and expose four existing leaves without expanding/recreating them.
   Search `empty-container`: one usable header and zero leaves. Clear search and
   verify the previous expansion intent still applies.
3. Expand the deferred group twice across collapse/reopen: exactly eight stable
   leaves are created once. Header activation never creates a leaf preview.
4. Select a leaf, change List/Thumbnails modes and independently scroll each.
   Confirm native source, selection and occurrence identity remain stable and
   `unexpectedNoArtRequests` stays zero. Only the one artwork-capable leaf may
   contribute to `requests`. Inspect tooltips for complete list metadata.
   Expand the second group and scroll to the shared `voice-255.wav` boundary.
   In Thumbnail mode, observe two native containers using the repeated leaf,
   then recycle one while retaining the other: its shared realized state and
   actual generated bitmap must remain present until the last container retires.
   After the last retirement both must clear. Test repeated references in a
   flat source as well, including removing only one occurrence.
5. Change language, including unopened menus and realized headers. Confirm
   metadata updates without selection/source replacement or loss of expansion.
6. Replace the source and inspect after layout: old rows have no realized flags
   or bitmaps, old header activation cannot reach current adapters, and new rows
   carry the new generation. Exercise collection removals while scrolled.
7. Run the existing flat texture fixture and an AWT texture source to check
   thumbnail loading, recycling, list captions and mode offsets. Explicitly
   switch one gallery from grouped to flat and back, then dispose it while
   projections remain observable; no retired callback may run.
8. Validate the AWT Audio integration separately with real playback, lazy
   recovery, source replacement, selection/export scopes, duration metadata,
   language and pane departure. This fixture does not validate those adapters.

## API and provenance references

The grouping uses the documented
[CollectionViewSource contract](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.data.collectionviewsource?view=windows-app-sdk-1.8),
[empty-group behavior](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.groupstyle.hidesifempty?view=windows-app-sdk-1.8),
and [current-item selection policy](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.primitives.selector.issynchronizedwithcurrentitem?view=windows-app-sdk-1.8).
The public group type supports typed header bindings and the documented
[group collection property pattern](https://learn.microsoft.com/en-us/windows/apps/develop/data-binding/data-binding-in-depth).

The gallery and existing tile implementation retain their AWT-derived MIT
notices and licenses. Newly authored group presentation and synthetic fixtures
use the repository's existing terms. This change copies no new game parser,
artwork or third-party viewer and does not relicense the donor implementation.
