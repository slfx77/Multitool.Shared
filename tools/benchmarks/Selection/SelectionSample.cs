namespace Slfx77.Multitool.Benchmarks.Selection;

/// <summary>Retains every measured sample rather than selecting only the fastest run.</summary>
/// <param name="Name">Invariant operation identifier.</param>
/// <param name="ExpectedChecksum">Expected output count or normalized-character count.</param>
/// <param name="Milliseconds">Elapsed duration of each sample, including behavior checks.</param>
/// <param name="AllocatedBytes">Bytes allocated on the calling thread during each sample.</param>
internal sealed record SelectionSample(string Name, long ExpectedChecksum, double[] Milliseconds, long[] AllocatedBytes);
