# Native scene captured status and Neversoft adoption

October 9, 2026. Shared `6ba1b0ab1aab6322473ed8f2f922dce096d65045`; NMT
`dc395d1210ad8d146222fdbfb67175a940847cf0`, recording the same exact clean submodule.

The existing shared native presenter accepts captured workflow services through
one additive overload. Existing overloads retain constructor-service behavior.
Localization, pickers, native/source ownership, preparation, shaders, camera and
fallback are unchanged. Scene choices capture source and attempt status before
asynchronous preparation; the attempt survives pending cleanup and operation
advancement. Inspection captures exact adopted source/identity/native-request
authority before either error branch. Expired display scopes still report to the
diagnostic sink. NMT adopts it through its existing captured `request.Status`.

Full Release builds pass: Shared **649 warnings/0 errors** in
**111.244s**; actual NMT Windows consumer **982/0** in
**304.234s**. Canonical source/21 locks and consumer sources/
29 locks remain fixed. The consumer lock set includes the previously omitted
validation-probe lock; all 28 earlier locks remain fixed. Shared and consumer
source match their committed blobs after line-ending normalization, and the native
library copied beside NMT matches the freshly built child library.

Actual NMT DLL: **33,264,640 bytes**,
SHA-256 `e6c42adcf2406fdf160b22106659a10ef4d848af84826464f3d22c18e3d1b471`.
[Machine receipt](native-request-status-20261009.json) records commands, frozen
source, both native payloads, review and cleanup. A premature prebuild driver
invocation preceded completion of the local pin preparation; it ran no compiler.
After preparation completed, the verified candidate passed its proper build.

Four existing presenter findings remain:

- `(481,9): warning S108: Either remove or fill this block of code.`
- `(769,27): warning S8949: Pass the 'this._adoptedCancellation' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly.`
- `(810,17): warning S8949: Pass the 'this._adoptedCancellation' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly.`
- `(976,31): warning S8949: Pass the 'this._adoptedCancellation' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly.`

Focused independent review found no defect in the additive scopes or legacy
compatibility. Actual native scene-choice/inspection faults, source replacement,
cleanup and reentrant interaction were not executed. Other consumers retain their
legacy API until deliberately adopted; no new GUI/GPU, portable/CLI tests,
clean restore/publish or Linux/macOS validation was run. These results do not close
renderer fidelity, shell acceptance, diagnostic debt, M1-M6/TB1-TB6 or releases.

Completed logs were compressed and byte-verified; one successfully published CAS
draft was hash-verified and removed. **1,803,713 bytes** freed. No backup, payload
copy, WSL startup or publication. Inherited source, four staged deletions and peer
claims/pins/processes are preserved; README excluded. The earlier rejected cleanup
was not retried.
