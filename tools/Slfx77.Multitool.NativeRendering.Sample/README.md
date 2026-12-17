# Public native renderer example

`CustomTriangleRenderer` is a separate assembly with no `InternalsVisibleTo` access. It implements the normal `INativeViewportRenderer` contract and uses `Direct3D12RenderContext` to prepare its own root signature and shaders, then draw on the stock native viewport's recorder and presentation surface.

The example declares a `b7, space2` root constant and an `SV_VertexID` triangle. It does not depend on the normalized scene renderer, its vertex format, material layout, or shader source. The interface's ordinary `Render` call draws green over blue; its overload demonstrates caller-selected red output and a synchronous application callback.

The containing viewport owns the graphics lease and surface. It must establish GPU retirement before disposing this renderer. Preparation and frame contexts are borrowed only during their callbacks. A pipeline or resource owner may retain the stable borrowed device while its graphics lease remains alive. Recorder and target handles must never escape their callbacks. Do not submit or close the borrowed command list, or change the lease or surface lifetime from a callback. A callback exception or cancellation after frame admission aborts and faults that render context; retire it and use a new context. Early cancellation does not submit work.

The ControlGallery route `--native-recording-probe <trace.jsonl>` loads this external assembly and records actual presented-frame pixels, resize, cancellation, failure recovery through a sibling context, and lifecycle rejection evidence.
