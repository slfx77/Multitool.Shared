# Scene buffer probe fence repair

Only `tools/Slfx77.Multitool.ControlGallery/Rendering/SceneBufferProbe.cs` changes.
Renderer/device behavior and consumer pins remain unchanged.

Submitted frames now signal immediately. The probe captures that actual fence,
rejects extra submissions, and distinguishes full retirement during index writes
from never-read vertex-bank writes that correctly add no signal. Trace verbosity
is enabled only during armed updates and restored afterward. Existing byte,
packing, range, budget, cancellation, readback and cleanup checks remain.

The actual gallery Full Release build passes with 949 warnings/0 errors; all 30
frozen inputs remain fixed. Two findings map to unchanged source lines (S1450,
S3877), with zero introduced findings. They remain actionable diagnostic debt.
The [machine receipt](scene-buffer-fence-repair-20261010.json) records exact
committed source, dependency and built-payload hashes and the line mappings.

This is compilation evidence only. The repaired probe still requires a native
GPU run; unchanged queue signals do not establish latency, in-flight consumption
or application parity. The existing overlap probe covers consumed-bank reuse.
No new window, source/payload copy, WSL instance or publication was started.
The six-milestone program and TB1–TB6 remain incomplete.
