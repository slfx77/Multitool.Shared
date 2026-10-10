# Neversoft bounded Bink metadata — October 10, 2026

**Current NMT Bink metadata checkpoint (October 10):** `2fef7ca2`
captures seven runtime/test/GUI paths. Strict DEE/SMO metadata uses existing source
ownership, bounded header/index reads and one final-byte check instead of whole
payload buffering. Span admission and decoding are unchanged; packet interiors
are skipped deliberately. Forward inputs retain O(payload) snapshot disk/time.
Full Windows 338/0 and the final combined test-only build 620/0 qualify these bytes;
53 metadata cases pass (38 new/15 original), alongside 23 helper cases. Five explicit
CorpusFacts remain unrun/reported skipped. Portable runtime bytes match the earlier
Full producer, while its warning total does not qualify final helper sources.
Exact clean Shared `56ebdd27` is unchanged. No GUI, corpus/codec fidelity, broader
platform, performance, clean recursive or release acceptance is claimed; the full
six-milestone program and TB1-TB6 remain active. Scoped findings and source/payload
hashes are recorded separately for both commits.

[Machine receipt](nmt-bink-metadata-20261010.json).
