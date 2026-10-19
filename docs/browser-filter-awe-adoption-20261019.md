# AWE browser scroll repair adoption

AWE commit `7dbcec49` adopts exact Shared compatibility commit `39bc8542`.
It contains the four already qualified browser source/test blobs from canonical
`d0d30834` on AWE's retained base. No shared source was authored in the submodule.
The application source from `863d9ec3` is unchanged.

The actual Full Release Windows build passes with **788 warnings and zero errors**
in **3m56.65s**, using isolated compilation, one node, committed locks and no restore.
Twelve actual PE/PDB document bindings match the built app, Media and Core,
including both changed browser documents. All 44 guarded inputs and 24 locks retain
their bytes. Existing diagnostic debt remains; this is not a zero-warning result.

The earlier Shared 34-case pass and AWE 61-case pass retain their recorded source
and payload scope. They were not rerun as reassurance for this pin-only adoption.

The original actual GUI defect remains open until the fresh application passes its
prepared scroll, selection, checkbox and gallery checks. The new batch checks a
nonzero list scroll before and after outfit replacement without compensating scroll.
It also checks active gallery selection and separate mode positions. No new GUI,
engine, animation, export or platform acceptance is claimed.

[Validation receipt](validation/browser-filter-awe-adoption-20261019.json).
The existing [owner feedback card](http://127.0.0.1:8768/#sample-awe-bfbb-selected-outfit-gui-20261019)
preserves the original partial interaction and actual screenshots.
