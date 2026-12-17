# Immutable browser tile updates

Changing an AWE model's explicit outfit replaces its thumbnail recipe. The current
AWE GUI showed that the browser reset its entire collection, scrolled to the top,
and left the still-selected model offscreen.

Shared now publishes indexed replacement notifications when the item count stays
the same and retained references do not move. It commits the complete evaluated
result before notifying observers. Structural changes retain the existing reset;
identical reference sequences remain silent. Evaluation failures, reentrancy,
borrowed item ownership and committed state after subscriber failures retain their
existing contracts. Time and temporary space remain O(N).

The final Full Release build passed with 333 warnings and zero errors. All 34
focused cases passed with zero skips or failures; four actual PE/PDB document
bindings match the tested payload. Runtime bytes are unchanged from the first
34-case pass. The first build's two new CA1861 test findings were corrected with
readonly expected arrays; its 768-warning result is retained. The unchanged
controller S3877 finding and repository-wide diagnostic debt remain open.

This qualifies Shared's implementation. AWE still consumes its earlier pin;
adoption, a rebuilt consumer and a successful repeat of the interaction check
are required before closing the scroll defect. The actual failed GUI result and
three inspected screenshots are preserved, including the new
[owner feedback card](http://127.0.0.1:8768/#sample-awe-bfbb-selected-outfit-gui-20261019).
No animation, export or engine-rendering fidelity follows from these checks.

The [receipt](validation/browser-filter-slot-publication-20261019.json) records
source hashes, execution identities and scoped callable review. Detailed local
evidence is under `TestOutput/browser-filter-slot-replacement-20261019`.
