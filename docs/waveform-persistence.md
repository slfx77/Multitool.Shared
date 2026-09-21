# Persistent waveform envelopes

`AudioWaveformDiskCache` stores completed, per-channel envelopes using the same
bounded file-store implementation as `ThumbnailDiskCache`. Its default budget is
64 MiB and 4,096 entries per application, separate from the existing 512 MiB
thumbnail budget. Sixteen independent shards divide both quotas; unused space in
one shard is not borrowed by another. Serialized metadata and peaks are checked
before allocation and protected by an identity-bound checksum. Corrupt entries
become misses. Cancellation and storage failures never publish a partial entry.

The thumbnail public API and existing disk format remain compatible. Both formats
share leases, atomic publication, recovery and bounded eviction. Their dedicated
directories and configuration markers prevent accidental format mixing.

`PreparedMediaInput.WithWaveformSource(factory, cacheRequest)` attaches optional
persistence to the existing native playback owner. Native playback starts without
waiting for cache admission, hashing or decoding. On the background scan, a cache
hit publishes one final envelope without opening a PCM decoder. A miss produces
the existing progressive envelopes, persisting the final result only after
enumeration and decoder disposal both succeed. The source-generation check still
guards publication, and retirement cancels and drains the entire operation before
releasing the prepared file or source lease. Language changes retain the session.

`AudioWaveformCacheRequest.FromPreparedFile` hashes the actual retained playback
file with bounded reads. Identity includes its content, the explicit decoder
recipe, envelope recipe revision, bin capacity and read-buffer size. Temporary
paths, names and session generations do not affect identity. For rendered loops
or synthesized audio, adapters must supply the final playback bytes. Adapters
with additional interpretation inputs can supply their complete identity resolver
to the request constructor; selected tracks, companions and sound-bank choices
must be represented or already baked into those bytes.

A cold file lookup makes a bounded hash pass before progressive PCM scanning.
This trades extra sequential reads on misses for reliable reuse across restarts
and temporary-file names; native playback does not wait for either pass. Cache
instances retain bounded per-shard metadata rather than media owners or PCM
history. Identity callbacks must cooperate with cancellation; retirement still
waits for a callback that returns late.

AWE's Audio, Archive and dialogue playback adapters use their retained original
or loop-rendered WAVE files. This is not adoption by Neversoft, Bethesda or Oregon
Trail, and does not implement their game-codec or MIDI workflows. Native pointer,
keyboard and wider platform acceptance remain separate from portable cache and
exact waveform-owner checks.
