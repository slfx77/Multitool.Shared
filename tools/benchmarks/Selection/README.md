# Selection benchmark

This executable measures normalization, checked-path lookup and deduplicated
selection over a fixed synthetic catalog. It requires no private files. Every
sample validates its expected result; timing thresholds are not correctness tests.

```powershell
./tools/scripts/build.ps1 -Project tools/benchmarks/Selection/Selection.csproj
$env:DOTNET_TieredCompilation = '0'
dotnet tools/benchmarks/Selection/bin/Release/net10.0/Selection.dll 50000 7
```

Arguments are positive asset count and measured iterations. The default catalog
has 50,000 canonical, eight-segment paths and 10,000 duplicate references. Cases
cover all selected textures, an excluded folder with one explicitly included
file, and deterministic aggregation of overlapping references. The seedless
catalog construction is identical for each execution.

Each case runs three warmups, then records every measured duration and calling
thread allocation delta. Collection and finalizer waiting happen before the
timer; validation inside each operation is included. Setup, assembly hashing
and final JSON serialization are outside measurements. The output records the
Core DLL SHA-256, runtime, operating system, checksums and every sample.

Use the same harness and runtime settings for both revisions, serialize the two
runs with the repository's machine-wide build mutex, and retain all results.
The September 9 baseline comes from commit `3fb3f72`; only the harness is copied
from the measured revision. Different DLL hashes from checkout/build paths or
version metadata must be distinguished from method-source fingerprints.

These measurements cover managed allocations on one thread. They do not measure
total process memory, other threads, filesystem/archive I/O, thumbnail decoding
or UI response. Span lookup removes ancestor-string allocation while repeated
prefix hashing retains quadratic worst-case character work for very deep paths.
