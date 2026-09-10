# Native viewport gallery fixture notices

The gallery's native D3D12 probe is development-only code. Its hardware enumeration,
non-pumping fence wait and `ISwapChainPanelNative` binding patterns are adapted from
BethesdaMultitool, copyright (c) 2026 slfx77, under the MIT license reproduced in
`LICENSE.BMT.txt`. The reviewed donor is the isolated BMT native viewport candidate
based on `8d868e72`, specifically `GpuDevice12.cs`, `D3D12FenceWaiter.cs`,
`GpuCommandRecorder12.cs` and `GpuSwapChainSurface12.cs`. No game scenes, textures,
shaders or format readers are copied into this fixture.

The fixture uses public NuGet packages with their existing upstream identities:

| Packages | Version | Upstream source commit | License copy |
| --- | --- | --- | --- |
| Vortice.Direct3D12 | 3.8.2 | `6f9ca59c0c37f5178f15e7fa4e2cd197e4733d08` in [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) | LICENSE.Vortice.txt |
| Vortice.DXGI, Vortice.DirectX, Vortice.WinUI | 3.8.3 | `9e609cb9439c9872aa1b339f177e40ec96f77239` in Vortice.Windows | LICENSE.Vortice.txt |
| SharpGen.Runtime, SharpGen.Runtime.COM | 2.4.2-beta | `6990bcafe124a4c22515ad19cee5a081da8db67b` in [SharpGenTools](https://github.com/SharpGenTools/SharpGenTools) | LICENSE.SharpGen.txt |
| Vortice.Mathematics | 2.1.0 | `fa05ec6dcba48f3f7331791da6dc7f3d866b2ad6` in [Vortice.Mathematics](https://github.com/amerkoleci/Vortice.Mathematics) | LICENSE.Vortice.Mathematics.txt |

All these dependencies declare MIT licensing. The SharpGen package additionally
retains its package copyright: (c) 2010–2017 Alexandre Mutel, 2017–2023 Jeremy
Koritzinsky, 2023–2024 Amer Koleci. The exact upstream license texts are copied
without changing their original copyright lines. These files and this notice
are copied to gallery build and publish output. The gallery's locked package
graph records resolved packages and content hashes; this notice does not change
the licenses or packaging of other Shared projects.
