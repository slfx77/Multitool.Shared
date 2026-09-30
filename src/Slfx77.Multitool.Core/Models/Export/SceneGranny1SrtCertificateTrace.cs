// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Step = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTraceStep;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds correlated errors through the fixed native SRT expression without changing its scalar certificates.</summary>
/// <remarks>
/// Each input error and each binary64 or Float32 rounding is represented by one bounded additive perturbation.
/// Forward enclosures include every combination of those perturbations. Reverse interval differentiation then
/// bounds each output's derivative with respect to each perturbation over that entire box. The multivariate
/// mean-value theorem bounds the output error by the sum of these derivative magnitudes times perturbation bounds.
/// Repeated use of an intermediate shares one derivative accumulator, so algebraic cancellation is retained.
/// No measured residual participates in this proof. The trace is optional, fixed-capacity and specific to the
/// qualified SRT graph; failure retains the independently valid scalar certificate.
/// </remarks>
internal ref struct SceneGranny1SrtCertificateTrace
{
    /// <summary>Bounds the complete fixed SRT graph, independently of source key count and interval refinement.</summary>
    internal const int Capacity = 1024;
    /// <summary>Conservatively includes all trace steps, reverse derivatives and fixed expression scratch.</summary>
    internal const int MaximumScratchBytes = 128 * 1024;
    private const double Binary64Unit = 1d / 9007199254740992;
    private readonly Span<Step> _steps;
    private int _count;
    private bool _available;

    /// <summary>Uses caller-owned bounded scratch; no expression or error buffers escape the point/interval proof.</summary>
    /// <param name="steps">Storage for at most the fixed native expression's operation count.</param>
    internal SceneGranny1SrtCertificateTrace(Span<Step> steps)
    {
        _steps = steps;
        _count = 0;
        _available = true;
    }

    /// <summary>Admits one already certified source channel as an independent bounded input perturbation.</summary>
    /// <param name="source">The original numeric source's exact reference, derivatives and runtime error.</param>
    /// <returns>The unchanged source plus its trace identity, or an untraced fallback.</returns>
    internal Term Source(Node source) => Append(source,
        new Step(source.Value, source.Error, -1, -1, Bound.Exact(0), Bound.Exact(0), source.Error));

    /// <summary>Records a rounded addition or subtraction while preserving the supplied original Taylor result.</summary>
    /// <param name="first">The first original expression term.</param>
    /// <param name="second">The second original expression term.</param>
    /// <param name="result">The unchanged Taylor result, including any earlier scalar refinement.</param>
    /// <param name="subtract">Whether the second operand is subtracted.</param>
    /// <returns>The same result paired with an optional expression identity.</returns>
    internal Term Sum(Term first, Term second, Node result, bool subtract)
    {
        if (!_available) return new Term(result, -1);
        var a = Read(first); var b = Read(second);
        var value = subtract ? a.Subtract(b) : a.Add(b);
        return Rounded(value, result, first.Index, second.Index, Bound.Exact(1), Bound.Exact(subtract ? -1 : 1),
            Binary64Unit, double.Epsilon);
    }

    /// <summary>Records one rounded multiplication and its two runtime-inclusive partial derivatives.</summary>
    /// <param name="first">The first original expression term.</param>
    /// <param name="second">The second original expression term, possibly the same term.</param>
    /// <param name="result">The unchanged scalar result.</param>
    /// <returns>The same result paired with an optional expression identity.</returns>
    internal Term Product(Term first, Term second, Node result)
    {
        if (!_available) return new Term(result, -1);
        var a = Read(first); var b = Read(second);
        return Rounded(a.Multiply(b), result, first.Index, second.Index,
            Node.Enclose(b.LowInclusive, b.HighInclusive), Node.Enclose(a.LowInclusive, a.HighInclusive),
            Binary64Unit, double.Epsilon);
    }

    /// <summary>Records an explicit Float32 store, retaining an exact runtime image when its whole input rounds identically.</summary>
    /// <param name="value">The original expression before its store.</param>
    /// <param name="result">The unchanged scalar stored result.</param>
    /// <returns>The stored result paired with an optional expression identity.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only equal rounded interval endpoints prove a single numeric Float32 image; a tolerance could erase a real quantization step.")]
    internal Term Store(Term value, Node result)
    {
        if (!_available) return new Term(result, -1);
        var input = Read(value);
        var low = (float)input.LowInclusive;
        var high = (float)input.HighInclusive;
        if (float.IsFinite(low) && float.IsFinite(high) && low == high)
        {
            // Round-to-nearest is monotone. Every independently perturbed runtime input therefore stores this
            // same finite value, even when the preceding binary64 operations were inexact. Bound that image
            // against the unchanged exact-real reference instead of charging fictitious independent store noise.
            // The new leaf cuts only upstream runtime sensitivities, never the reference or its derivatives.
            // Signed zero is numerically identical here: this graph certifies component error, not zero sign bits.
            var error = (Bound.Exact(low) - result.Value).Magnitude();
            if (double.IsFinite(error))
                return Append(result, new Step(result.Value, error, -1, -1, Bound.Exact(0), Bound.Exact(0), error));
        }
        var noise = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(input.LowInclusive, input.HighInclusive);
        if (!double.IsFinite(noise))
        {
            // The independent trace box can be wider than the scalar certificate. A possible
            // Float32 overflow invalidates this optional refinement, not the scalar fallback.
            _available = false;
            return new Term(result, -1);
        }
        return Rounded(input, result, value.Index, -1, Bound.Exact(1), Bound.Exact(0), 0, noise);
    }

    /// <summary>Intersects the complete output's scalar bound with an independent reverse-Jacobian error certificate.</summary>
    /// <param name="value">An original output term whose reference and derivatives remain unchanged.</param>
    /// <param name="adjoints">Caller-owned scratch for all recorded operation derivatives.</param>
    /// <returns>The original scalar data with the smaller valid finite error bound, or unchanged fallback.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only an exact zero derivative interval has no contribution; an epsilon or zero-containing test could discard a real error path.")]
    internal readonly Node Refine(Term value, Span<Bound> adjoints)
    {
        if (!_available || value.Index < 0) return value.Taylor;
        var error = Bound.Exact(0);
        var output = _steps[value.Index];
        if (output.First < 0 && output.Second < 0)
        {
            // A source or unique stored image is independent of all earlier trace steps. Execute
            // the identical outward arithmetic without clearing or scanning unrelated scratch.
            error += Bound.Exact(1) * Bound.Exact(output.Noise);
        }
        else
        {
            var work = adjoints[.._count];
            work.Clear();
            work[value.Index] = Bound.Exact(1);
            for (var index = value.Index; index >= 0; index--)
            {
                var derivative = work[index];
                // Cleared, unreachable adjoints contribute exactly zero. Do not manufacture subnormal intervals
                // through outward-rounded zero products or visit that unrelated branch's predecessors.
                if (derivative.Low == 0 && derivative.High == 0) continue;
                var step = _steps[index];
                error += Bound.Exact(derivative.Magnitude()) * Bound.Exact(step.Noise);
                if (step.First >= 0) work[step.First] += derivative * step.FirstPartial;
                if (step.Second >= 0) work[step.Second] += derivative * step.SecondPartial;
            }
        }
        if (!double.IsFinite(error.High) || error.High < 0) return value.Taylor;
        var original = value.Taylor;
        return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, error.High));
    }

    /// <summary>Builds the independent perturbation box without borrowing a previously tightened scalar error.</summary>
    /// <param name="term">The original term, or an exact untraced constant.</param>
    /// <returns>A derivative-free node enclosing every independently perturbed upstream operation.</returns>
    private readonly Node Read(Term term)
    {
        if (term.Index < 0) return new Node(term.Taylor.Value, Bound.Exact(0), Bound.Exact(0), term.Taylor.Error);
        var step = _steps[term.Index];
        return new Node(step.Reference, Bound.Exact(0), Bound.Exact(0), step.Error);
    }

    /// <summary>Charges one native precision boundary over the entire independent upstream perturbation box.</summary>
    /// <param name="value">The unrounded independent-box value.</param>
    /// <param name="result">The original Taylor output retained for fallback and derivative invariance.</param>
    /// <param name="first">The first input index, or minus one for an exact constant.</param>
    /// <param name="second">The second input index, or minus one when absent or constant.</param>
    /// <param name="firstPartial">The first partial derivative over the independent runtime box.</param>
    /// <param name="secondPartial">The second partial derivative over that same box.</param>
    /// <param name="unit">The qualified relative rounding allowance.</param>
    /// <param name="absolute">The qualified underflow allowance.</param>
    /// <returns>A recorded result or unchanged untraced fallback when the optional box is nonfinite.</returns>
    private Term Rounded(Node value, Node result, int first, int second, Bound firstPartial, Bound secondPartial,
        double unit, double absolute)
    {
        var noise = (Bound.Exact(unit) * (Bound.Exact(value.Value.Magnitude()) + Bound.Exact(value.Error)) +
            Bound.Exact(absolute)).High;
        var rounded = value.Round(unit, absolute);
        if (!rounded.IsFinite)
        {
            _available = false;
            return new Term(result, -1);
        }
        return Append(result, new Step(rounded.Value, rounded.Error, first, second, firstPartial, secondPartial, noise));
    }

    /// <summary>Retains a bounded operation before its index can become visible to later expression terms.</summary>
    /// <param name="result">The original unchanged scalar certificate.</param>
    /// <param name="step">One complete independent-box trace step.</param>
    /// <returns>The unchanged scalar with a stable expression index, or a disabled optional trace.</returns>
    private Term Append(Node result, Step step)
    {
        if (!_available || _count >= _steps.Length)
        {
            _available = false;
            return new Term(result, -1);
        }
        _steps[_count] = step;
        return new Term(result, _count++);
    }
}
