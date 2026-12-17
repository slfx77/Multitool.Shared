# Quadratic matrix interpolation provenance

`SceneGrannyQuadraticCoefficients.cs`, used by `SceneGrannyQuadraticMatrixSampler.cs`
and `SceneGrannyCurve.cs`, adapts the degree-two, noncycling coefficient
calculation from AWE's `Gr2AnimationCurve.cs`, baseline `bf928545a4fd3b2e590db41c3d1a8562832501e2`.
That implementation attributes CarbonEngineJS `format-gr2`, `src/core/curves.js`,
commit `c88e9c63016b30cb021e7f204ba7af6f6f58b2d7`. The original knots, terminal-duration
rule and double-precision coefficient calculation are retained; Shared adds affine
matrix and numeric sampling, immutable input validation and explicit interchange metadata.
`Export/SceneMatrixComponentConversion.cs` states in its header that its Granny quadratic
coefficient convention derives from `SceneGrannyQuadraticMatrixSampler.cs` and, through it, from
the same CarbonEngineJS file and commit; it is marked `SPDX-License-Identifier: 0BSD AND MIT` and
carries the same notice.
The following MIT notice applies to the adapted coefficients, the matrix sampler and the adapted
convention in `Export/SceneMatrixComponentConversion.cs`. Other authored Models
code retains the repository's 0BSD terms. No game or fixture payload is distributed.

MIT License
Copyright (c) 2026 cppctamber / CarbonEngineJS contributors
Permission is hereby granted, free of charge, to any person obtaining a copy of this software
and associated documentation files (the "Software"), to deal in the Software without
restriction, including without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:
The above copyright notice and this permission notice shall be included in all copies or
substantial portions of the Software.
THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
