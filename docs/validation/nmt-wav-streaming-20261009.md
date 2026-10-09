# NMT shared WAV streaming — scoped validation

Shared `48933fc4cb1ffb2140b4d771d90f66fdd0395294`; NMT `f68a8ea81a7db65f17694ca752db372e8eddf555` records and uses that exact Shared pin.

Ordinary unprepared WAV now uses the existing source cursor and Shared staged pass-through. Prepared bytes and other formats retain their prior routes. The cursor closes before publication; its source owner remains borrowed.

| Selected Full gate | Warnings / errors | Seconds |
|---|---:|---:|
| portable | 1364 / 0 | 240.112 |
| shared | 455 / 0 | 43.294 |
| windows | 983 / 0 | 246.435 |

All selected builds have zero scoped findings. Earlier diagnostics/repairs remain linked in the [machine receipt](nmt-wav-streaming-20261009.json); inherited warnings remain. RCS1194 is suppressed only on the modern exception type, with documented justification.

30 Shared exporter cases and42 NMT cases passed (15 new +27 unchanged):72 distinct passes. Builds preceded the commits; frozen bytes match the committed source after newline normalization.

Portable CLI: exit0, empty stderr, unchanged source, exact 176,444-byte output SHA256 `50cba29770c2df7e6705de1c68224a1dcc5f1705bf0b2edf18a262e22753a812`.

GUI status: four scoped native checks passed; actual retained capture inspected by root. Native direct-candidate preview does not establish conversion fallback execution; explicit export is a separate observation.
Actual capture: [WAV GUI](C:/dev/Multitool/NeversoftMultitool/TestOutput/wav-streaming-20261009/wav-gui-converted.png); root visual review linked in machine receipt. No listening or prior VAG-decoder fidelity claim.

Source-only bounds: O(N+C+R) plus external I/O and callbacks; one64KiB Shared buffer, constant adapter state, and O(N) staged disk. OpenRead compatibility sources may still allocate whole payloads.

Streaming prepares the stage parent before complete validation. Simultaneously malformed input and an invalid destination may therefore report the destination failure first. No output is published on failed validation.

This is scoped implementation/integration evidence from the inherited dirty consumer. The full migration plan, broader media fidelity, global callable review and clean release qualification remain open.

Storage/retirement: root evidence linked in machine receipt.
