# Atomic pose and normal samples

`Media.Models.SceneSampleEvaluator` keeps its pose and normal evaluators private
and creates a `SceneSampleWorkspace` for an exact document and scene index. The
workspace owns two complete pose/normal pairs. Each component still uses its
existing internal double banks; this costs four pose banks and four normal banks
in total. The wrapper does not replace the established interpolation or normal
admission policies.

`EvaluateRest` and `EvaluateClip` modify only the inactive pair. After position
sampling succeeds, normal evaluation must also succeed, and a final cancellation
check must pass, before the pair becomes active. Position failure, normal failure,
cancellation or publication-ordinal overflow leaves the active `Pose`, `Normals`
and `Revision` unchanged. A singular or ill-conditioned normal result is an
existing per-draw diagnostic and can be published successfully; it does not
invalidate a valid zero-scale animation pose. A later absolute sample can recover.

The returned component workspaces expose borrowed read-only data. Their writable
evaluator identities are private, so a newly constructed evaluator cannot change
the active components independently. Read and sample sequentially; a writer guard
rejects overlapping evaluation but does not make concurrent readers safe. Retained
component references and output memory expire at the next successful complete
sample. Copy values when retaining historical results.

`Revision` counts complete joint publications, independently from either pair's
local pose or normal version. The first two successful samples can each have pose
version one, because they use different pairs, while their revisions are one and
two. Renderers must invalidate sample caches using the global revision and retain
the exact workspace/source identity. Normal `PoseVersion` continues to identify
the particular component pose from which those normals were calculated.

The default combined payload budget is 512 MiB. Workspace creation reserves half
the supplied budget for each identical pair. Existing component preflights bound
the first pose and then normals within that half; their exact counts bound the
second pair. The reported `BufferByteCount` is twice their sum. No over-budget
complete pair is admitted, although a first component can have been allocated
before a later component rejects the total. Allocation failure leaves no public
workspace and managed partial allocations become collectible. Pose counts retain
their numeric-array-only qualification; normal counts include masks, diagnostics
and reference-array slots. Neither count includes managed headers, source data,
evaluator preparation storage, or a process/GPU memory budget.

Ordinary sampling adds constant work and no new arrays or objects around the
existing complete pose and normal evaluations. The underlying channel iteration
can allocate; this is not a zero-total-allocation promise. Its cost is the sum of those
evaluations for one pair, plus constant admission/publication operations. Preparing
two pairs repeats each component's allocation/preflight; it does not duplicate the
document or the evaluator's source validation. Borrowed-source read and component
validation costs remain those documented by the underlying evaluators.

The regression scope includes actual finite-source deformation overflow followed
by recovery, equal local versions across pair switches, exact ownership, scene
selection, combined budgets, empty scenes, singular normal diagnostics and
precancellation. A separate bounded observation test reads the existing inactive
pose identity through test-only reflection, cancels after its actual publication,
and requires the normal output to remain unpublished. It reports an explicit
unexercised gap if scheduling misses that phase; no production test hook or timing
assumption can turn an earlier cancellation into a claimed normal-stage result.
There is no native renderer, GPU publication, application source replacement,
browser lease or playback-loop implementation in this component.
