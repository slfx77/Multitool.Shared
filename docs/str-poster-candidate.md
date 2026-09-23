# Shared cached video posters

This M3/TB2/TB3/TB6 increment extends Shared `7ead1fac` and the NMT
`75840e23` gallery candidate. Implementation, consumer adoption, and executed
acceptance remain separate. No milestone is completed by this checkpoint.

Shared Media now owns protected input, 64 KiB content hashing, canonical pixel
identity, optional persistent storage and bounded poster output. Applications
provide an immutable recipe, input validation and a decoder callback. Validation
runs against the protected bytes before a cache hit can be returned. Decoding
receives the same borrowed stream, rewound to zero. These callbacks must observe
cancellation and must not dispose the stream or wait for UI work.

Windows retains one read-protected handle through hashing and decoding. Other
platforms use a private unlinked snapshot capped at 512 MiB of temporary disk
per request. That limit remains separate from the 512 MiB per-application
persistent cache budget. Captured bytes have an exact hash; capture does not
promise an atomic view of concurrent external writes. Source leases remain
with the existing browser lifecycle. Archives are not admitted by this helper.

NMT's VID1 adapter now delegates to this implementation; its former content-hash
and identity implementations are removed. The existing key layout is retained
and a fixed complete legacy-key vector is added. The new STR adapter uses the
same implementation with its own decoder recipe. STR parsing and MDEC game
interpretation stay in NMT. Donor MIT terms and source hashes are retained in
`src/Slfx77.Multitool.Media/Video/NOTICE.md` and `LICENSE.NMT.md`, using the
existing build/publish notice rules.

Fourteen new portable Shared cases and the new/retained NMT cases are **UNRUN**.
Source-hashed reviews document the callback costs and ownership boundaries;
they do not establish build, native interaction, platform or corpus acceptance.
Current consumer checks must cover cache hits, unavailable storage, cancellation,
replacement/shutdown during decoding, actual tile rendering, and retained
selection, keyboard and localization behavior. Earlier retirement-probe and
cache access-denied validation gaps remain open.
