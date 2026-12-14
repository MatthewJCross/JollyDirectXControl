# Jolly3DDemo — E1–E4 preview

Open JollyDirectXControl.slnx, select Jolly3DDemo as startup project and build Release x64. This demo references the engine project directly. Windows DirectX 11 and d3dcompiler_47.dll are required. The new shader is compiled lazily on first mesh rendering; existing 2D-only applications do not compile it.

## Visual checks

| Scene | Expected result |
|---|---|
| Coloured triangle | Interpolated red, green and blue |
| Textured triangle | Checker pattern multiplied by vertex colours |
| Rotating cube | Six textured faces, perspective and rotation |
| Overlapping cubes | Near surfaces obscure distant surfaces with depth enabled |
| Transparent cubes | Alpha blending; depth writes disabled; approximate ordering |
| Texture addressing | UVs outside 0–1 demonstrate clamp, wrap and mirror |
| Mixed 2D / 3D | Sprite overlay remains visible |
| Stress test | Adjustable number of cubes and live FPS / submitted triangle counts |

Toggle point/linear filtering, culling, wireframe, orthographic projection and rotation. Use the orbit, pitch and distance sliders or Reset camera. Resize the window and verify the depth buffer and aspect ratio follow the new dimensions. Run existing Tron Cycles and Engine Lab demos to check 2D regressions.

## Engine API

Create immutable JollyMesh geometry, a JollyCamera3D and per-draw JollyMeshDraw records. Submit meshes using the four-argument JollyRenderFrame constructor. The original three-argument constructor remains intact. World and view-projection matrices use System.Numerics row-vector conventions. Meshes render before existing 2D geometry and sprites. Textures use the existing renderer's texture registration system. Transparent objects should be submitted back-to-front by the caller.

The preview uses reusable dynamic GPU vertex/index buffers, a cached render-state set and a resize-aware depth target. Geometry is uploaded per draw; static GPU mesh caching, instancing, GPU timing, arbitrary shaders and render targets/readback are future work. The demo uses a WPF dispatcher timer for simple interactive testing, not the JollyGame loop. FPS is the existing engine presentation metric; triangle and mesh counts are submitted counts, not GPU counters.

## Verification status

Source and project XML reviewed; Windows build and GPU execution have not been performed in the Linux editing environment. The existing local NuGet package is unchanged; build the engine project to obtain the updated DLL.

## E9 streaming checks
- Dynamic triangle streaming: use Count to select up to 10,000 animated triangles; compare FPS and GPU calls with the static Stress test (different geometry workloads).
- Blend modes: choose opaque, alpha, additive, premultiplied or multiply in the side panel. Premultiplied mode expects premultiplied source colour.
- Persistent render target: toggle Preserve offscreen colour/depth; change scene or target size to reset. Capture offscreen exports the target.
- Regression: exercise all original scenes, resize, camera input, and Tron in Release x64.
- GPU timestamps, nonblocking staging readback, full stencil controls and multiple independently persistent targets remain outstanding. Capture is asynchronous to the caller but may block the render thread.

E9: Select Dynamic triangle streaming and test 10,000, 25,000, 50,000 and 100,000 triangles. Expect multiple batches above 21,844 triangles. Compare CPU build and render times separately. Test Capture offscreen in Render to texture, including repeated captures, resizing and closing. Check all original scenes and Tron. GPU execution time is not measured by the CPU counters.
