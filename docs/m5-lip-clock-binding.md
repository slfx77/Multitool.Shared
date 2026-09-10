# M5 speech clock and exact face binding evidence

The verified next boundary is a source-scoped preview of the 30 facial
channels, using explicit `fSpeechDelay` provenance and the accepted TRI/EGM domain
operations. It includes the documented raw-`Ee` to engine-`Eee` compatibility
repair. Immersive actor playback is **not complete**. Head-rotation application,
retail hardware audio latency, and a complete game load-order resolver remain
outside this increment.

## Source identity and independent pair checks

Both pairs were freshly extracted with the accepted portable CLI from
`Fallout - Voices1.bsa`, SHA-256
`e6e24f4e4201fd1a31a5a00db492dfdf82274406660c2ecbfb1ade9b93e45460`.
The original bounded `tools/validation/lip/inspect_pair.py` independently decodes
the LIP byte runs, hashes inputs, runs ffprobe, and counts actual ffmpeg float PCM
frames. It does not infer an audio clock from durations.

| Voice/INFO and response | LIP SHA-256 | OGG SHA-256 | LIP rows/start | Decoded audio |
|---|---|---|---|---|
| MaleUniqueMrNewVegas / 0014DFB7 / 1 | `96812756df0ae03c6cbdbbbd094ed97c7792011865b6ca95ee817e79f4ab5586` | `2fa07ec6aab5d8c5995a32779f90b0dd1ba868a965531cccf3b5e36e15e8dfe6` | 124 / -5 | 62,855 mono frames at 24 kHz, 2.618958333 s |
| MaleUniqueCraigBoone / 00096530 / 1 | `ef5a3c87fbde19dd8f66f6ba5fac56f2e04ea502ec6843794bd16547a05acff8` | `16b5776f527b3e71ed5498f782464ae543fbe9642b5fa5107dd0f2d41772828b` | 192 / -4 | 135,159 mono frames at 24 kHz, 5.631625 s |

Both pairs have zero invalid phoneme rows. Mr. New Vegas's last phoneme activity
above 0.001 is row 83; Boone's is row 172. Later rows include eye/head motion and
neutral tails. The whole grid's duration therefore differs from speech duration.

The selected Sample PC_Final master has SHA-256
`50991d36804b7d1e70df1afd7471b72f0e29d1b456ee2516a9717c002564e7c1`.
Its NPC 00092BD2 is CraigBoone, male, race Caucasian 00000019, voice
MaleUniqueCraigBoone 000FD983. Its race names the human head/mouth/teeth/tongue NIFs.
The Steam master used in the separate actor-composition receipt has a different
hash; that receipt is not asserted to represent this exact master. Both installs'
`Fallout - Meshes.bsa` are byte-identical, SHA-256
`054e299829ff24fd4bd4edf69f6424346b400c87379cee39bec02e4d082bf85a`.

## Native clock contract

Primary evidence is direct PowerPC instruction inspection against the matching
July Xbox executable and PDB, not a decompiler's recovered parameter types.
Executable SHA-256:
`f3579c4fd04f7e6432d0154fcc5bebac6854a8c3445977ba7c2e0ccd046faf52`.
PDB SHA-256:
`c2893c7b5377d76d7d5c7fe6b05d9b1cbe1084b63b9d3b695db92473a55c1d6b`.
RVA reads use exact section virtual/raw offsets; standard PE alignment rounding
is unsuitable for this Xbox image's 0x600-aligned data section.

| Procedure VA | Verified behavior | Procedure bytes SHA-256 |
|---|---|---|
| 8230DFF8 ApplyToNode | reset, submit all rows at float32 1/30 s, append 0.2 s neutral target | `97d3a47bdcaeb7b0d5163edc6dd795e54d6a15b2afdee24234f0867353bbd989` |
| 8244E248 ResetSpeechCurrentMorphs | clear queues/timers; enqueue bounded initial neutral transition | `e2ffe80a13a428b9095a7340de49c45c83bb064246a96df013ee66dcdfcf5325` |
| 8263AFD0 Actor::SpeakSoundFunction | schedule BSSoundHandle::PlayAfter with truncated milliseconds | `96e796b6f72936e5f5c0d9278acbac5227ecef69060707a7b520442294641c17` |
| 8244FFC8 UpdateKeyframeList | consume elapsed target durations, blend remaining queue head | `6465f80ba299b993df046cb9083de5f54c9a12804918232d336ef417e0d38b08` |
| 82452100 one-target MergeMorphDataFrom | blend current toward head by elapsed/head duration | `bef7933550bf072c8f68d10f4aa7d1056de67fa98261f8d72b112b409453a451` |

For signed source start `s`, effective game setting `d`, and single-precision
`dt = 1/30`, the observed scheduling is:

```text
q = max(-s, 0) * dt
r = min(q, 0.2)                         initial neutral transition duration
A = trunc_float32((q + d) * 1000) / 1000 audio delay from queue submission
queueTime = decodedAudioPosition + A
row j target endpoint = r + (j + 1) * dt - A  (audio-relative)
```

These are scheduling endpoints; a UI update can cross them late. The between-row
blend is progressive: the current value is updated toward the target at every
call using the accumulated fraction. Three quarter-duration updates produce
0.90625 from zero toward one; a single update at three quarters produces 0.75.
Consequently deterministic seeks require an explicitly chosen replay cadence or
recorded update history. Ordinary adjacent-sample interpolation does not reproduce
this rule. Float rounding/FMA and actual audio hardware latency are not claimed
bit-exact by a managed preview.

The queue call uses vtable slot 0x1C (`MergeMorphDataFrom`), **not** slot 0x3C
(`UpdateToTarget`, a different speed-limited operation). AddPhonemeKeyframe rejects
an entire row if any phoneme lies outside [0,1]. A conservative preview must report
that case unsupported rather than silently shorten one of the two queues.
Modifiers are copied without that admission gate; maximum-float sentinels require
separate handling and remain outside the staged preview profile.

The selected master contains GMST `fSpeechDelay`, FormID 00056E31, file offset
0x2DF8. DATA bytes `7B 14 2E 3E` decode to float32 0.17000000178813934. The exact
record SHA-256 is `af05fbdb7be7561f98aa07cf5fd26fa5b7e37a549cb0c26cc71bb5420bc9c991`.
The executable's static setting starts at zero and its initializer registers the
setting; using that static zero misses the master override.

With this explicit setting, Mr. New Vegas has A=336 ms and r≈166.667 ms; row 83's
target endpoint is ≈2.630667 s. Boone has A=303 ms and r≈133.333 ms; row 172's
endpoint is ≈5.597000 s. These independent source-pair comparisons calibrate the
native derivation. They do not prove the formula by endpoint correlation alone.

## Exact per-part mapping

The checked 49-file TRI manifest retains both morph families. Across the selected
human parts, tracks 0–4 and 6–29 have unambiguous ASCII case-insensitive matches.
Track 5 (`Eee`) becomes available through the explicit Fallout 3/New Vegas
compatibility policy. Only tracks 30–32 (HeadPitch, HeadRoll, HeadYaw) remain
unmapped across these parts.

| Part | Facial channels present |
|---|---|
| HeadHuman | 16 speech channels with the Ee compatibility repair; six brow deltas; eight statistical blink/squint/look records |
| MouthHuman | Aah, BigAah, W |
| TeethLowerHuman | Aah, BigAah, Eee through Ee compatibility, Eh, I, K, N, Oh, Th, W |
| TeethUpperHuman | none |
| TongueHuman | Aah, BigAah, Eh, N, Oh, Th, W |
| EyeLeftHuman, EyeRightHuman | statistical LookDown, LookLeft, LookRight, LookUp |

HeadHuman LookLeft/LookRight are valid empty statistical records; the eyes carry
the visible movement. Missing on one part does not mean missing across the actor.
HeadHuman TRI SHA-256 is
`6262171ec744cf58ee7cf4e1fbe18482a8d589b948e6c968ff6caaa8712c227c`.
Its 1,211 base plus 238 statistical vertices must retain the exact actor-shaped
V+K reference domain before skinning. Name matches alone do not prove NIF topology,
geometry block identity, source order, or EGM basis compatibility.

The August MemDebug constructor compares names using an ASCII case-insensitive,
NUL-terminated exact comparison at 82EAD520. Its phoneme name cluster spells Eee;
the checked PC executable also contains Eee, while the shipped TRI spells Ee.
Asterra's primary
[Lip Motion Fix history](https://www.nexusmods.com/newvegas/articles/56842),
published 14 November 2025, reports that renaming the FO3/FNV source expression
from Ee to Eee restores its visible speech motion. This observed correction
agrees with the inspected engine table/comparator and the exact private TRI
labels. The earlier unresolved spelling gap is therefore resolved as a game
asset naming defect. No mod binaries, source, or assets were copied.

The staged `Fallout3NewVegasEeCompatibility` policy maps engine channel Eee to a
single raw Ee candidate when no canonical Eee exists, without changing source
bytes, labels, hashes, family, or index. A unique canonical Eee takes precedence
when both spellings exist; all conflicting Ee candidates remain reported. Multiple
canonical candidates are ambiguous and never fall back to Ee. Multiple Ee
candidates are ambiguous when no canonical Eee exists. Duplicate identities across
morph families are treated the same way. Exact-source matching remains an explicit
policy for inspection. This is a documented bug-compatible naming repair choice,
not proof that the original engine silently aliases the two names. Other spellings
and the three head transforms remain unsupported by this morph adapter.

## Smallest integration boundary and remaining gates

The staged evaluator in ignored `TestOutput/pending-playback` takes an explicit
clock, source generation and preview cadence. It copies the bounded source grid,
replays from neutral for every seek, and maps labels under the explicit source/compatibility policy to the existing
`TriGeometryBinding.Evaluate`, which always begins from its owned original rest
pose. It is not integrated into BMT or declared to reproduce a retail actor.

The staged incremental cursor retains only complete cadence steps and evaluates
fractional transport samples on a fixed temporary buffer. Backward seeks replay
from neutral. Its unchanged full-replay oracle, six-cadence exact-bit comparisons,
private pairs, ownership and cancellation admission checks pass in the combined
35-test suite, with zero failed/skipped tests and a zero-warning build. The
1,800-sample benchmark reduces per-iteration allocation from 288,000 bytes to
zero and median queue evaluation from 141.58 to 0.18 milliseconds over four runs
with tiered compilation disabled. Source admission, native audio latency,
geometry morphing and rendering are outside that measurement. Exact receipts are
in `TestOutput/pending-playback/cursor-acceptance.json`; no GUI playback acceptance
is implied.

A separate staged source-aware speech-delay resolver passes 37 checks with no
failures/skips, including the independent 648-GMST inventory of the selected FNV
master. It verifies exact encoded records and whole-source hashes, retains all
overridden candidates, and resolves EDID within an explicitly ordered unmerged
source inventory. Missing, ambiguous, malformed or unavailable evidence yields
no setting. The caller must prove inventory completeness and retain the source
lease; the component does not discover omitted GMSTs or infer engine load order.
Its zero-warning final build and source/binary/test identities are recorded in
`TestOutput/pending-playback/SpeechDelay/acceptance.json`. Application source
acquisition and playback integration remain outstanding.

The later app adapter must resolve the chosen INFO/response/voice and companion
LIP under the same source lease; resolve and display the effective GMST source
and precedence scope; retain exact NIF/TRI/EGM identities and destination mapping;
apply the resulting pre-skin pose before rebuilding normals/skinning; and clear
the source generation on replacement/cancellation. Check that generation again
atomically when publishing a computed pose. Pause must stop audio-position
advancement; seek must reset/replay the queue; stop must restore original rest.
Unsupported/missing channels and unresolved setting precedence must remain visible.

Private receipts are under `TestOutput/lip-research/m5-*`: paired input/PCM facts,
native procedure hashes/disassembly, exact GMST bytes, source/master identities,
per-part mappings and CLI NPC/race/INFO output. They contain no newly published
game assets. A selected-actor rendering check, native/retail timing validation,
and source-swap/pause/seek GUI acceptance remain required for M5 completion.
