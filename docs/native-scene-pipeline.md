# Native scene pipeline candidate

This optional Direct3D12 component prepares one root signature, embedded shader
bytecode and twelve fixed pipeline variants. It is a candidate for the direct
`ModelDocument` renderer. It has no application or browser dependencies, and it
does not claim complete scene fidelity or equivalence to an existing viewer.
Normal compilation, shader compilation and actual GPU validation are separate
gates; source creation alone satisfies none of them.

## Ownership and API

The renderer retains `ScenePipelineResources(device)` before calling
`Initialize()`. Construction registers release actions for all twelve future
PSOs and the root signature. Each creation result goes directly into that owner
before another fallible operation. Incomplete initialization remains disposable.
`GetPipeline(alphaMode, doubleSided, flipWinding)` and `RootSignature` return
borrowed native handles only after the entire family initializes.

The renderer must prove GPU retirement before `Dispose()` and keep the borrowed
device alive until all releases finish. Independent PSOs retire at stage zero;
the root signature stays retained at stage one while any PSO release fails.
Failed releases remain reachable for retry. The component never waits on a
different queue or treats disposal failure as proof that GPU work ended.

Shader compilation reads one exact embedded resource, with no asset-directory
writes, application logger or include callback. UTF-8 byte length is passed to
the pinned public compiler API. The vertex and pixel entries target shader
model 5.1 with strict syntax, IEEE strictness, optimization level 3 and warnings
as errors. Native error text is included in thrown exceptions. Bytecode is
copied before both compiler blobs are independently disposed.

Root serialization similarly owns both result and diagnostic blobs. The code
uses the public serializer followed by the raw checked creation overload,
because the pinned Vortice 3.8.2 description convenience overload has a native
failure path returning a default success result and a null root signature.
The exact upstream implementation is
[ID3D12Device.cs at the pinned commit](https://github.com/amerkoleci/Vortice.Windows/blob/6f9ca59c0c37f5178f15e7fa4e2cd197e4733d08/src/Vortice.Direct3D12/ID3D12Device.cs).

## Draw ABI

Root parameter 0 contains exactly 32 DWORDs at `b0`. Root parameter 1 is a
one-entry pixel SRV table at `t0`; root parameter 2 is a one-entry pixel sampler
table at `s0`. Both tables must always be bound. An untextured material uses the
renderer-owned white fallback texture.

| Byte offset | Root constant field | Meaning |
| --- | --- | --- |
| 0 | `row_major float4x4 ViewProjection` | Sixteen values; world-to-clip row-vector order |
| 64 | `float4 BaseColor` | Linear material RGBA factor |
| 80 | `float4 LightDirectionAndIntensity` | Unit world direction toward the light, explicit intensity in W |
| 96 | `float4 AmbientColor` | Explicit linear ambient RGB; W reserved |
| 112 | `float4 Flags` | Alpha mode 0/1/2, mask cutoff, unlit 0/1, normal-undefined 0/1 |

The renderer supplies finite values and matches the alpha-mode flag to the PSO.
The 128-byte `SceneShaderConstants` struct copies these fields directly. The
shader applies `mul(float4(worldPosition, 1), ViewProjection)` without a second
world transform or transposition.

The input stride remains 48 bytes: `POSITION0` is Float32x3 at offset 0,
`NORMAL0` Float32x3 at 12, `COLOR0` Float32x4 at 24, and `TEXCOORD0` Float32x2
at 40. The pipeline does not quantize, merge or reinterpret the source colors.

## Explicit rendering profile

All variants use one sample, a `B8G8R8A8_UNorm_SRgb` render-target view and a
`D32_Float` depth view. The frame owner creates those compatible views. Sampling
the bound sRGB texture SRV produces linear RGB before multiplying texture,
vertex color and material factor; alpha remains linear. The render-target view
encodes output RGB as sRGB. No additional shader gamma conversion is applied.

Opaque ignores combined alpha and outputs alpha one. Mask clips combined alpha
below the supplied cutoff and outputs alpha one for surviving fragments. Both
write depth. Blend keeps combined alpha, tests depth without writing it, and
uses `SourceAlpha/InverseSourceAlpha` for RGB and `One/InverseSourceAlpha` for
alpha, with additive blend operations. The renderer is responsible for draw
ordering; this PSO family does not solve intersecting transparent geometry.

Unlit RGB is exactly the product of the three linear inputs. Lit RGB multiplies
that product by `ambient.rgb + intensity * max(dot(normal, lightDirection), 0)`.
The shader adds no ambient intensity, light normalization or hidden exposure.
It branches before normal processing for unlit or explicitly undefined normals.
For a lit interpolant it rejects nonfinite and zero normals, scales a valid
normal before normalization to avoid squared-length overflow, then evaluates
the direct term. An invalid normal omits only the direct term; it does not
convert the material to unlit or invent an identity/face normal.

Single-sided variants cull back faces. Double-sided fragments use `SV_IsFrontFace`
to flip the interpolated normal exactly once. The initial front convention is
counterclockwise in screen space. `flipWinding` reverses that convention only
when the renderer has established a common rigid outer reflection. Arbitrary
skin matrices do not establish one global winding flag. Actual projected
triangle/front-face tests remain required before claiming the convention is
correct in the complete renderer.

## Remaining validation and limits

The isolated candidate passed public locked normal gallery compilation. The
first cold build reported seventeen unchanged imported SharpGLTF warnings and
no authored warnings or errors; the final normal build reported zero warnings
and errors. Exact PE/PDB source matching covers the optional renderer.

An artifact-only console gate passed thirty-seven checks using the actual
embedded shader compiler and native DXBC reflection. It verified both entries,
the 128-byte row-major constant layout and offsets, the 48-byte managed vertex
layout, four compiled vertex input semantics, the texture/sampler registers,
UTF-8 source handling, and actual malformed-source diagnostics. The first FXC
attempts rejected the normal helper's multiple return paths as potentially
uninitialized. Its final single-exit form retains every finite/zero/overflow
guard and compiles with the original strict warning policy. Those failed
attempts remain recorded separately.

These compiler and ABI checks create no GPU device, root signature or PSO.
GPU gates must create all twelve PSOs and exercise color decoding
and encoding, vertex/factor multiplication, opaque alpha, cutoff equality and
rejection, straight-alpha composition and depth-write differences, front/back
faces with rigid reflection, lit normal interpolation and explicit zero/nonfinite
normal fallback. Resource failure/retirement checks must retain the device and
root signature while dependent PSOs remain owned.

This component does not implement source animation, normal generation, textures,
sampler policy, camera controls, capture, source replacement or window lifetime.
Those owners must bind matching scene generations and constants. The Lambert
profile is explicit native behavior, not a claim of PBR or browser parity.

Vortice.D3DCompiler 3.8.3 has the same pinned Vortice.Windows commit and MIT
license as the existing 3.8.3 dependencies. Its name is added to the packaged
notice; the existing license copy remains unchanged. The new shader and glue
are original shared code under the repository's zero-clause BSD license.
