// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Step = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTraceStep;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds correlated errors through the fixed native SRT expression without changing its scalar certificates.</summary>
/// <remarks>
/// Each input error and each binary64 or Float32 rounding is represented by one bounded additive perturbation.
/// Ordinary forward enclosures include every combination of incoming perturbations. An affine numeric-source
/// boundary may instead retain its independently certified scalar envelope: for each actual source time, the common
/// straight-line perturbation path is q_ref + lambda*(q_actual-q_ref), wholly inside that envelope. Downstream
/// forward enclosures and reverse interval differentiation cover every point of these same paths. The integral
/// mean-value theorem bounds output error by derivative magnitudes times perturbation bounds; unrelated off-path
/// assignments of the correlated source perturbations need not fit the narrowed affine-source envelope.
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

    /// <summary>Retains shared coefficient dependencies at an exactly affine numeric-source error boundary.</summary>
    /// <param name="source">The unchanged scalar certificate enclosing the actual source lane and its ideal reference.</param>
    /// <param name="reference">A separately proved finite enclosure of that same ideal function, not of rounded runtime values.</param>
    /// <param name="first">A zero-reference shared coefficient perturbation, or exact zero.</param>
    /// <param name="second">The second zero-reference shared coefficient perturbation, or exact zero.</param>
    /// <param name="firstWeight">An enclosure of the exact-real first control difference.</param>
    /// <param name="secondWeight">An enclosure of the exact-real second control difference.</param>
    /// <param name="independentError">The native reduction/store noise with all coefficient error excluded.</param>
    /// <returns>The unchanged source and an optional affine dependency step, or its independent-source fallback.</returns>
    /// <remarks>
    /// The caller must prove q_actual-q_ref = w1*delta1 + w2*delta2 + eta, with the same coefficient identities
    /// reused across lanes. Scaling every actual perturbation by lambda gives exactly q_ref+lambda*(q_actual-q_ref).
    /// Intersecting two ideal enclosures is valid because both contain the same exact function; the full original
    /// source error remains unchanged. For lambda in [0,1], this reference plus the original source error therefore encloses the whole dependent path,
    /// even when unrelated assignments from the coefficient/noise box would exceed it. Only this affine input
    /// boundary uses that convexity argument; arbitrary intermediate error tightening is not permitted.
    /// Reference/derivatives remain unchanged, no artificial arithmetic noise is added, and eta is charged once.
    /// </remarks>
    internal Term AffineSource(Node source, Bound reference, Term first, Term second, Bound firstWeight, Bound secondWeight,
        double independentError)
    {
        if (!_available) return new Term(source, -1);
        if (!source.IsFinite || !double.IsFinite(independentError) || independentError < 0 ||
            !double.IsFinite(reference.Low) || !double.IsFinite(reference.High) || reference.Low > reference.High ||
            !double.IsFinite(firstWeight.Low) || !double.IsFinite(firstWeight.High) || firstWeight.Low > firstWeight.High ||
            !double.IsFinite(secondWeight.Low) || !double.IsFinite(secondWeight.High) || secondWeight.Low > secondWeight.High ||
            (first.Index < 0 && first.Taylor.Error > 0) || (second.Index < 0 && second.Taylor.Error > 0))
            return Source(source);
        var low = Math.Max(source.Value.Low, reference.Low);
        var high = Math.Min(source.Value.High, reference.High);
        if (low > high) return Source(source);
        var enclosedReference = Bound.FromBounds(low, high);
        return Append(source, new Step(enclosedReference, source.Error, first.Index, second.Index,
            firstWeight, secondWeight, independentError));
    }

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

    /// <summary>Records one native binary64 division by an exact retained source-knot difference.</summary>
    /// <param name="value">The numerator term with its original expression identity.</param>
    /// <param name="divisor">The actual finite nonzero binary64 denominator, not a pre-rounded reciprocal.</param>
    /// <param name="result">The independently certified scalar quotient retained for fallback.</param>
    /// <returns>The unchanged scalar quotient with its shared upstream dependencies, or the scalar fallback.</returns>
    /// <remarks>The derivative interval encloses exact reciprocal multiplication mathematically; execution still
    /// charges one division, and no reciprocal rounding or additional multiply is substituted for that operation.</remarks>
    internal Term Divide(Term value, double divisor, Node result)
    {
        if (!_available) return new Term(result, -1);
        if (!double.IsFinite(divisor) || Math.Abs(divisor) <= 0)
        {
            _available = false;
            return new Term(result, -1);
        }
        var input = Read(value);
        var positive = Bound.Exact(Math.Abs(divisor));
        var sign = Bound.Exact(divisor < 0 ? -1 : 1);
        var partial = (Bound.Exact(1) / positive) * sign;
        if (!double.IsFinite(partial.Low) || !double.IsFinite(partial.High))
        {
            _available = false;
            return new Term(result, -1);
        }
        var quotient = new Node((input.Value / positive) * sign, Bound.Exact(0), Bound.Exact(0),
            (Bound.Exact(input.Error) / positive).High);
        return Rounded(quotient, result, value.Index, -1, partial, Bound.Exact(0), Binary64Unit, double.Epsilon);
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
            // against the independently propagated ideal reference instead of charging fictitious independent store
            // noise. That reference encloses the same exact expression as result.Value, possibly more tightly after
            // affine source correlation. Keep it in the proof leaf; the returned original Taylor data is unchanged.
            // The new leaf cuts only upstream runtime sensitivities, never the ideal function or its derivatives.
            // Signed zero is numerically identical here: this graph certifies component error, not zero sign bits.
            var error = (Bound.Exact(low) - input.Value).Magnitude();
            if (double.IsFinite(error))
                return Append(result, new Step(input.Value, error, -1, -1, Bound.Exact(0), Bound.Exact(0), error));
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
