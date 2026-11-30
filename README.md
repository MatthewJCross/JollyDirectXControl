# Jolly2DEngine

Jolly2DEngine is a **DirectX 11 2D and 3D engine for .NET 10 Windows applications**, designed to be embedded in WPF projects through a dedicated WPF control.

The aim is to provide a reusable foundation for building 2D and 3D games, visualisations, simulations and multimedia applications without having to build the rendering and supporting systems from scratch for every project.

> **Project status:** Jolly2DEngine is actively evolving. The engine and its APIs may change as features are added and refined. The included demos are useful examples of the engine in practice, but some may be incomplete or still under development. The editor is also included as an ongoing project and is not yet complete.

## Highlights

- **DirectX 11 rendering** hosted inside a WPF application.
- **Sprites and textures**, including sprite sheets, animation and generated/composed textures.
- **2D rendering primitives**, including sprites, lines and triangles.
- **Camera and viewport handling** for scaling and positioning the game world.
- **Game loop and object model** with scenes, game objects and time-step information.
- **Input** support for keyboard, mouse and gamepad.
- **Physics and collision** systems, including colliders and character-controller functionality.
- **Particle systems** with configurable emitters and presets.
- **Audio playback and processing** using NAudio, including equalisation, Fourier analysis, spectrum data, pitch shifting, chorus, echo and reverb.
- **UI components** for creating in-engine interface elements.
- **Tile maps** for grid-based worlds and levels.
- **Asset management** for loading and managing game resources.
- **Save/load support** for game and scene state.
- **TCP networking** with client, server and message classes.
- **Diagnostics and profiling** to help inspect engine performance.

The systems are intended to work together, while remaining useful individually where that makes sense. For example, the audio analyser and effects can also be used in a WPF music-player application rather than only in a game.

## 3D rendering

The 3D renderer complements the existing 2D pipeline; applications can combine both in the same frame.

- Indexed meshes, vertex colours, normals, UV coordinates and world/view/projection transformations.
- Perspective and orthographic cameras, depth testing, alpha blending, backface culling and wireframe rendering.
- Point and linear texture filtering; clamp, wrap and mirror addressing.
- Ambient, directional, diffuse, specular and emissive materials, alpha cutoff and two configurable point lights per material.
- Built-in greyscale, scanline and tint effects, plus custom HLSL vertex and pixel shaders with caching.
- Configurable offscreen rendering with independent depth storage and render-to-texture support.
- Offscreen RGBA8 readback and PNG capture.
- Optional back-to-front transparent mesh sorting based on projected object origins.

### Rendering performance

Persistent GPU vertex and index buffers avoid repeated uploads of unchanged meshes. Compatible consecutive unlit, opaque draws sharing mesh, texture and render state are automatically instanced in batches of up to 128, with independent transformations and colours. Other draws retain the individual rendering path. Shader initialisation failure also falls back to individual rendering.

For 10,000 compatible objects, the expected draw-call count is 79 instead of 10,000, excluding other passes. This is a theoretical draw-call reduction, not a measured FPS improvement.

The renderer exposes actual draw-call counts and CPU rendering time. CPU rendering time is not GPU execution time.

## Using the engine in a WPF application

A central part of the design is the ability to host the engine in an ordinary WPF window. Add the engine project or package to a WPF application, then place `DirectXControl` in the window's XAML.

```xml
<Window x:Class="MyGame.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:dx="clr-namespace:Jolly2DEngine.Rendering.DirectX;assembly=Jolly2DEngine"
        Title="My Jolly2D Application"
        Width="1280"
        Height="720">
    <Grid>
        <dx:DirectXControl x:Name="DirectX" />
    </Grid>
</Window>
```

Once the control is ready, create the high-level renderer and use it with a class derived from `JollyGame`:

```csharp
await DirectX.WaitForReadyAsync();

DirectXJollyRenderer renderer = DirectX.CreateJollyRenderer();
MyGame game = new(renderer);
game.Start();
```

`JollyGame` runs its update loop on a dedicated game thread. WPF controls should remain on the WPF UI thread; use an appropriate thread-safe communication method when the game and WPF interface need to exchange information.

For the complete setup sequence, lifecycle details and working examples, see the [Project Setup and First Game guide](Jolly2DEngine/Documentation/docs/SETUP_AND_USING_THE_ENGINE.md).

## Demos and editor

The repository includes demonstration projects intended to show how the engine's systems can be used in practical applications. They provide examples to explore, learn from and build upon. **The demos are works in progress: some features or projects may be incomplete, experimental or subject to change.**

An **editor project is also included** as part of the wider Jolly2D tooling. It is still under development and **is not yet complete**; expect missing features and changes as development continues.

These projects are provided as examples and development tools, rather than being presented as finished commercial applications. The engine can also be referenced directly by your own WPF application without using the demos or editor.

### Included demonstration projects

| Project | Purpose |
|---|---|
| Jolly3DDemo | Interactive 3D rendering, lighting, camera controls and performance testing |
| Jolly2DTronCycles | 2D game demonstration |
| Jolly2DElite | Elite-inspired demonstration |
| Jolly2DEngineLab | Engine feature experimentation |
| JollyAmp | Audio application demonstration |
| JollyDrumMachine | Drum machine demonstration |
| Jolly2DEditor | Editor tooling under development |

### Jolly3DDemo

The demo runs using the standard engine game loop and offers twelve selectable scenes:

1. Coloured triangle
2. Textured triangle
3. Rotating cube
4. Overlapping cubes
5. Transparent cubes
6. Texture addressing
7. Mixed 2D / 3D
8. Stress test (up to 10,000 objects)
9. Lighting / material
10. Shader effects
11. Render to texture
12. Two point lights

| Control | Action |
|---|---|
| Right mouse drag | Orbit camera |
| Middle mouse drag | Pan camera |
| Left mouse drag | Rotate object |
| Mouse wheel | Zoom |
| WASD | Move camera |
| Q / E | Vertical movement |
| R | Reset |

Auto rotation is adjustable in degrees per second (default 90). The settings panel exposes rendering states, camera settings, lighting, shader effects and offscreen resolution. Select **Render to texture** and click **Capture offscreen** to save the last rendered offscreen texture as a PNG.

Use Release x64 for representative performance testing. Debug builds may exhibit additional overhead.

## Technology and requirements

| Item | Details |
|---|---|
| Framework | .NET 10 for Windows (`net10.0-windows`) |
| UI integration | WPF, with Windows Forms interop enabled by the engine project |
| Graphics | Direct3D 11 / DXGI through Vortice |
| Audio | NAudio |
| Platform | x64 |

Main package dependencies:

- [Vortice.Direct3D11](https://www.nuget.org/packages/Vortice.Direct3D11) 3.8.1
- [Vortice.DXGI](https://www.nuget.org/packages/Vortice.DXGI) 3.8.1
- [NAudio](https://www.nuget.org/packages/NAudio) 3.3.0

The engine project includes the compiled DirectX shader files required by its renderer. Keep these files available when building, packaging or publishing applications that use the engine.

## Documentation

The developer documentation is in the [`Jolly2DEngine/Documentation`](Jolly2DEngine/Documentation/README.md) folder.

Recommended starting points:

1. [Project setup and first game](Jolly2DEngine/Documentation/docs/SETUP_AND_USING_THE_ENGINE.md) — add the engine to a WPF application and get a game running.
2. [Subsystem guide](Jolly2DEngine/Documentation/docs/SUBSYSTEM_GUIDE.md) — an overview of the engine systems and how they fit together.
3. [Tile-map guide](Jolly2DEngine/Documentation/docs/TILE_MAP_GUIDE.md) — working with tile maps.
4. [Complete API reference](Jolly2DEngine/Documentation/docs/API_REFERENCE.md) — public API declarations organised by subsystem.
5. [API usage reference](Jolly2DEngine/Documentation/docs/API_USAGE_REFERENCE.md) — methods, constructors and parameters.
6. [Enums reference](Jolly2DEngine/Documentation/docs/ENUMS.md) — public enumerations.

## Design goals

Jolly2DEngine is intended to be:

- **Reusable:** build the engine once and use it in multiple WPF applications.
- **Practical:** provide useful systems for games, tools, simulations and visual applications.
- **Extensible:** allow applications to build their own behaviours and workflows on top of the engine.
- **Inspectable:** provide diagnostics and documentation to make development easier.

The engine is an evolving project. Documentation and examples will be updated as the implementation develops.

## Building

Open `JollyDirectXControl.slnx` in Visual Studio 2026 or a compatible .NET 10 development environment, restore the NuGet packages and build for **x64**.

For application integration, follow the [setup guide](Jolly2DEngine/Documentation/docs/SETUP_AND_USING_THE_ENGINE.md), which includes the WPF control, renderer initialisation and game lifecycle.

## Current status and future development

The 2D/3D engine and finalisation demo have been reported working in Windows by the project developer. The engine remains general-purpose and independent of emulator-specific code.

Current limitations and future enhancements:

- Arbitrary render-pass graphs and multiple independently scheduled passes.
- Main swap-chain framebuffer capture (current capture is offscreen only).
- GPU timestamp queries and GPU execution-time profiling.
- A dedicated custom shader demonstration scene.
- Continued regression testing, resource lifetime checks and API documentation updates.

Offscreen readback may stall the render thread; it is intended for occasional capture rather than every frame. Transparent sorting is object-level, not per triangle. Existing submission order remains the default unless sorting is enabled.

The next application-level objective is to use the generic GPU rendering facilities in JollyN64Emu, without introducing N64-specific dependencies into the engine.

See [finalisation regression checklist](E8-Finalisation.md) for test coverage targets.

## License

Add the repository's chosen licence here before publishing or redistributing the project. No licence terms are implied by this README.

### Dynamic geometry (E9 development)
Transient meshes now use reusable, geometrically growing dynamic vertex/index buffers with WriteDiscard uploads. Persistent meshes retain their existing cache. Offscreen passes may preserve colour and depth independently using the optional JollyRenderFrame clear flags; new targets always clear. The default clear colour and behaviour are unchanged. Extended depth comparisons are available. This is a source-only checkpoint: Windows build, stress tests, multiple render targets, multiple texture bindings, custom blend/stencil states and nonblocking readback remain outstanding.

### E9 GPU streaming extension
`JollyMeshState.BlendMode` selects default/opaque/alpha/additive/premultiplied/multiply blending. `JollyMeshDraw.SecondTexture` binds an optional second texture to custom pixel shaders at t1 (same sampler settings at s1). The 3D demo includes dynamic triangle streaming, blend modes and persistent offscreen colour/depth scenes. Existing defaults remain unchanged. GPU timestamps, nonblocking staging readback, stencil configuration and multiple persistent targets are not yet implemented. Windows build and GPU regression tests are required.

### E9 final development checkpoint

Dynamic streaming uses reusable vertex/index buffers. The demo permits up to 100,000 animated triangles (static cube stress remains capped at 10,000). CPU geometry build time is reported separately from renderer CPU time; neither is a GPU timestamp. Batches split at 65,532 vertices. Custom mesh shaders can bind four textures at t0–t3 and corresponding samplers at s0–s3. Offscreen capture now queues up to three staging copies and polls with a nonblocking map on the render thread; requests time out after five seconds and pending requests are cancelled at shutdown. CPU pixel copying still has a cost. Capture API compatibility and Windows runtime behaviour require testing.

Remaining: GPU timestamp queries, full stencil configuration, multiple independent persistent render targets and Windows regression validation. Existing single persistent offscreen target is retained.

### E9.12–E9.14: named targets, stencil and GPU timing

`JollyRenderFrame(targetPasses: ...)` accepts ordered `JollyTargetPass` objects. Each name owns an independent RGBA8 colour and D24S8 depth/stencil surface, recreated on size changes. Set clear flags false to preserve contents. `JollyMeshDraw(SampleTarget: "name")` samples a previously rendered target in slot 0; sampling the active target is skipped. `CaptureOffscreenAsync("name")` captures that target; `ReleaseTarget(name)` queues disposal on the render thread. Release unused names explicitly.

`JollyMeshState.Stencil` accepts reference, masks and independent face comparisons/operations. Null disables stencil. Named passes independently clear stencil to zero.

GPU mesh timing uses four asynchronous timestamp/disjoint query sets, polls without flushing and drops samples if all slots are busy. Last/EMA/peak milliseconds are exposed on DirectXJollyRenderer; -1 means no valid sample yet. Measures mesh passes, not Present, CPU geometry generation or isolated uploads.

Jolly3DDemo adds Multiple render targets, Stencil masking and GPU benchmark (static/instanced/streamed). Test in Release x64; compare identical counts and camera settings, noting static mode disables instancing via an unlit material. Windows compilation and GPU validation are required.
