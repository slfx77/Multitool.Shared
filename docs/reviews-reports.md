# Graph and serialization complexity reviews

[The ledger](../reviews/reports-and-serialization.json) reviews all eleven
authored callables in `GraphReports.cs` and `ReportJson.cs`. Each entry records
its own input variables, time/space bounds, assumptions and external costs.

The graph review includes label lengths and hashing costs. Expected linear
projection work does not imply a worst-case linear bound for hash tables.
SVG creation writes a fixed grid; it does not compute a graph layout or execute
the runtime dependencies that appear in labels.

JSON methods distinguish maintained DTO traversal from arbitrary generic type
getters or converters. Text JSON reading and serialization retain complete
strings. File hashing uses bounded stream buffers; hashing a supplied string
first allocates its complete UTF-8 representation.

The review used the `.7` checkpoint inventory and independently revalidated both
current file hashes before binding its eleven declaration fingerprints. The
scoped `review-check` passed with exit 0. Evidence is under
`TestOutput/reports-review-validation/{inventory.json,source-validation.json,check.log}`.
This extends the checkpoint's 122 reviews to 133 unchanged callables; new scene,
dependency and semantic-analysis changes require a fresh complete inventory.
It does not certify the remaining shared or application methods.

Changes to these files or their stated framework/helper assumptions invalidate
the affected claims. If improved semantic linking changes a callable ID, retain
the previous evidence and rebind it only after confirming the source and costs.
