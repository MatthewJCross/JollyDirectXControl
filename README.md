# Jolly2DEngine

**Version 2.0.1 — release candidate**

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
| Jolly2DBeamRider | BeamRider-inspired game demonstration |
| Jolly2DEditor | Editor tooling under development |

### Jolly3DDemo

The demo runs using the standard engine game loop and includes the following foundational scenes (later additions include streaming, named targets and stencil demonstrations):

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
4. [Original API reference](Jolly2DEngine/Documentation/docs/API_REFERENCE.md) — public API declarations organised by subsystem.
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

## Engine architecture and performance

The engine separates WPF UI ownership, game updates, DirectX rendering and audio callbacks. Simulation and presentation rates can be configured independently. Optional submission throttling avoids constructing presentation frames unnecessarily; ordered render-target operations must still be executed in order.

- High-resolution game-loop scheduling and frame submission statistics.
- Immutable frame snapshots, chunked sprite storage, reduced transient allocations and reusable scene collision scratch collections.
- Dynamic vertex/index streaming, named render targets, stencil configuration, up to four custom shader textures and asynchronous GPU mesh timing queries.
- Nonblocking polling of offscreen capture requests; CPU readback still has a cost.
- Adaptive stereo PCM ring buffering with underrun, overflow and latency-target diagnostics.
- Thread-safe logging with bounded queues, rotation, Drop or Wait overflow policies and a WPF log viewer. Wait can block producers; use Drop on latency-sensitive threads.
- Combined engine, rendering, audio, memory and logging diagnostics.
- SafeHandle-based native buffers and library access, including long-lived buffer leases for C++ interoperability. Callers coordinate access and must keep leases and modules alive until native users stop.
- Optional single-producer/single-consumer triple-buffer exchange. This is not yet integrated into DirectX frame ownership.

The engine remains independent of emulator-specific code. Applications can reference the project, package or separately built DLL; when using a DLL reference, deploy the compiled shaders and required runtime dependencies as well. No C++ compiler is needed for the engine itself.

## Measured performance

Windows Release x64 baseline, version 2.0.0, five-second samples, 60 updates/s and 120 target presents/s. Allocation figures are process-wide decimal MB.

| Workload | Updates/s | Presents/s | Allocated MB | Gen2 collections |
|---|---:|---:|---:|---:|
| Animation | 60.00 | 120.00 | 2.073 | 0 |
| 1,000 sprites | 59.99 | 119.99 | 0.296 | 0 |
| 400 cubes | 60.19 | 119.98 | 0.114 | 0 |

The sprite workload allocated approximately 99.86% less than the earlier 1.9.2 run (210.5 MB). The 2.0.0 logging Wait benchmark wrote all 100,000 messages without queue drops, and offline PCM testing recorded zero underruns. These are specific benchmark results, not guarantees for all applications. Uncapped workloads still incur substantial allocations. The latest supplied report also identifies itself as 2.0.0; 2.0.1 performance is not yet verified.

Run the EngineLab benchmark suite in Release x64. Reports and stress logs are saved under the executable's `Benchmarks` and `Logs` directories. See [benchmark results](Documentation/BenchmarkResults.md) and [performance guidance](Documentation/Performance.md).

## Extended developer resources

| Guide | Description |
|---|---|
| [Quick start](Documentation/QuickStart.md) | Application integration |
| [Architecture](Documentation/Architecture.md) | Engine design and subsystem responsibilities |
| [Threading](Documentation/Threading.md) | Thread ownership and synchronisation |
| [Native interoperability](Documentation/NativeInterop.md) | Native memory and library lifetimes |
| [API additions](Documentation/API-Reference.md) | Recent API changes |
| [Migration](Documentation/MigrationGuide.md) | Updating existing applications |
| [Troubleshooting](Documentation/Troubleshooting.md) | Common integration issues |
| [Regression](Documentation/Regression.md) | Validation checklist |
| [Developer resources](Documentation/README.md) | Documentation index |

The expanded comprehensive developer manual is available separately in Word and PDF format. Historical API documentation is retained and may not describe every current declaration.

## Advanced GPU rendering and streaming

### Dynamic geometry

Transient meshes use reusable, geometrically growing dynamic vertex/index buffers with WriteDiscard uploads. Persistent meshes retain their existing cache. Offscreen passes may preserve colour and depth independently using optional JollyRenderFrame clear flags; new targets always clear. Extended depth comparisons are available.

### Blend modes and custom shaders

`JollyMeshState.BlendMode` selects default, opaque, alpha, additive, premultiplied or multiply blending. `JollyMeshDraw.SecondTexture` binds an optional second texture. Custom mesh shaders can bind four textures at t0–t3 and corresponding samplers at s0–s3. Existing defaults remain unchanged.

The 3D demo includes dynamic triangle streaming, blend modes and persistent offscreen colour/depth scenes. It permits up to 100,000 animated triangles (static cube stress remains capped at 10,000). Batches split at 65,532 vertices. CPU geometry build time is reported separately from renderer CPU time; neither is a GPU timestamp.

### Offscreen capture

Offscreen capture queues up to three staging copies and polls with a nonblocking map on the render thread. Requests time out after five seconds and pending requests are cancelled at shutdown. CPU pixel copying still has a cost; capture is intended for occasional use rather than every frame. Transparent sorting is object-level, not per triangle, and submission order remains the default unless sorting is enabled.

### Named targets, stencil and GPU timing

`JollyRenderFrame(targetPasses: ...)` accepts ordered `JollyTargetPass` objects. Each name owns an independent RGBA8 colour and D24S8 depth/stencil surface, recreated on size changes. Set clear flags false to preserve contents. `JollyMeshDraw(SampleTarget: "name")` samples a previously rendered target in slot 0; sampling the active target is skipped. `CaptureOffscreenAsync("name")` captures that target; `ReleaseTarget(name)` queues disposal on the render thread. Release unused names explicitly.

`JollyMeshState.Stencil` accepts reference, masks and independent face comparisons/operations. Null disables stencil. Named passes independently clear stencil to zero.

GPU mesh timing uses four asynchronous timestamp/disjoint query sets, polls without flushing and drops samples if all slots are busy. Last/EMA/peak milliseconds are exposed on DirectXJollyRenderer; -1 means no valid sample yet. Measures mesh passes, not Present, CPU geometry generation or isolated uploads.

Jolly3DDemo adds Multiple render targets, Stencil masking and GPU benchmark (static/instanced/streamed). Test in Release x64; compare identical counts and camera settings, noting static mode disables instancing via an unlit material. Windows compilation and GPU validation are required.

## Asynchronous logging

`Jolly2DEngine.Diagnostics.JollyLogger` works without a DirectX device. Create one instance per output path and optionally register it as the global logger:

```csharp
await using var logger = new JollyLogger(new JollyLogOptions("logs/application.log"));
JollyLogger.SetCurrent(logger);
JollyLogger.Information("Engine", "Started");
logger.SetCategoryLevel("CPU", JollyLogLevel.Warning);
```

Use `IsEnabled` before constructing expensive messages. With the default Drop policy, `TryLog` does not wait for queue space; full queues reject messages (including critical messages) and count drops. The optional Wait policy blocks producers until queue space is available. `GetSnapshot` reports accepted, dropped, written and last writer error; written means submitted to the stream, not guaranteed durable on disk. `GetRecent` provides a bounded snapshot for a polling UI. `LogDiagnostics` accepts an existing engine diagnostics snapshot. Await `DisposeAsync` at normal application shutdown to drain and flush. Do not dispose from a real-time thread. Use a unique file per logger/process. Rotation keeps numbered archives; a single oversized message can exceed the configured limit. Disk errors stop the writer and are exposed in the snapshot. The WPF `JollyLogViewer` can display recent messages; its filter does not change the logger threshold.

EngineLab's **Stress-test logging** button submits 100,000 messages from four workers and reports accepted/written/dropped counts. The standalone stress test uses Wait mode; the benchmark suite also tests burst and paced Drop mode. Logs are stored under the executable’s `Logs` directory.

## PCM streaming and audio diagnostics

Replaces the allocating PCM submission path with a reusable stereo short ring and an NAudio float sample provider. Existing WaveOut and public submission API retained. Capacity 400 ms, initial priming target 100 ms, adaptive target up to 250 ms after underruns; decreases after 200 successful reads. New PcmStatistics exposes per-stream counters in stereo frames. Overflow drops incoming tail; underruns zero-fill and re-prime. PlayedFrames counts samples delivered to NAudio, not physical playback. Initial priming silence is not counted as underruns. Statistics reset on stop/rate change. Short lock protects producer/consumer; not lock-free. Device lifecycle and volume changes still require owning thread. Music/SFX unchanged. Windows build and runtime tests not performed (SDK unavailable).

## Native interoperability

`Jolly2DEngine.Interop.JollyNativeBuffer<T>` provides zero-initialised unmanaged storage with scoped pointer access. `JollyNativeLibrary` loads an explicitly located module and protects its lifetime during synchronous export calls. Both use SafeHandle. Neither synchronises buffer contents: callers must coordinate readers and writers. Do not retain pointers or delegates outside callbacks, or use asynchronous callbacks. For native code retaining pointers across calls, use `AcquireLease` on the buffer and keep the lease strongly referenced until native users have stopped. Dispose the lease only afterwards; keep the DLL loaded for the entire native execution lifetime. Use fixed-width blittable types and matching C ABI declarations; unmanaged C# types are not automatically ABI compatible. This is in-process sharing, not interprocess shared memory.

The optional standalone test is under Tests/NativeInterop. Run `dotnet run --project Tests/NativeInterop` for managed checks. In an x64 Visual Studio developer prompt, build the sample DLL with `cl /LD /EHsc Tests\NativeInterop\native.cpp /Fe:jollyinterop.dll` and pass its absolute path after `--` to the test command. No C++ compiler is required to build the engine itself. Version 2.0.1 adds an optional actual DLL call benchmark and concurrent exchange tests. Windows execution of these tests remains to be verified.

## Frame submission and thread ownership

EngineLab forwards RenderFPS to the DirectX control. The optional SubmissionFPS gate limits frame construction independently of game logic. Call TryBeginFrame before constructing a replaceable presentation frame, never before required simulation or ordered target passes. Zero disables the gate. Static immutable frames can be submitted repeatedly if their referenced resources remain valid. Ordered sprite lists use small snapshot chunks to avoid large contiguous allocations; unordered lists retain stable sorting. Windows timer resolution requests are balanced around sleeps. Actual timing and CPU cost require measurement.

JollyTripleBuffer<T> is an opt-in latest-value exchange for one producer and one consumer. Allocate three distinct reusable objects; Publish fills the writer slot and TryConsume reads the newest published slot. Callbacks are synchronous, must not retain references or reenter the exchange; the reader must not mutate data. Intermediate values can be overwritten. This primitive is not wired into DirectX frame ownership; existing immutable frame submission remains the default. GPU resource lifetimes still belong to callers.

See [frame submission diagnostics](UPDATE-1.5.0.md), [timing changes](UPDATE-1.4.0.md), [allocation optimisation](UPDATE-1.8.0.md) and [performance changes](UPDATE-1.9.3.md).

## Release candidate improvements

Reuses scene collision and trigger scratch collections, adds process CPU measurements to EngineLab, adds concurrent exchange and optional actual DLL call benchmark to NativeInterop tests, enables XML documentation, updates setup guide and adds developer documentation. Existing APIs retained. Windows compilation, runtime regression, allocation measurements and GPU lifecycle audit remain pending. Triple buffer remains opt-in, not integrated into renderer.

See [benchmark instructions](UPDATE-1.9.0.md) and [output directory changes](UPDATE-1.9.2.md).

## Current status and future development

Version 2.0.1 is a release candidate. Windows compilation and full demo regression for this exact revision, GPU resource lifetime auditing, actual C++ DLL benchmark measurements and physical audio validation remain outstanding. Triple-buffer integration into the renderer and further allocation reduction are future work. The editor and demos remain development examples. Arbitrary render-pass graphs, main swap-chain framebuffer capture and a dedicated custom shader demonstration remain future enhancements; existing named passes, offscreen capture and mesh GPU timing are already implemented.

See [changelog](CHANGELOG.md), [2.0.0 release notes](UPDATE-2.0.0.md) and [2.0.1 release notes](UPDATE-2.0.1.md).

## License

No licence terms are implied by this README. Confirm the repository licence before redistribution.

## GLB model preview

See [Jolly3DModelDemo](Demos/3D/Jolly3DModelDemo/README.md) for the static GLB loader and viewer.

### 2.2.1 GPU skinning preview
Jolly3DModelDemo now selects GPU skinning by default; uncheck to compare CPU deformation. Uncheck Shared animation pose for staggered clip phases. The new vertex shader uses a persistent second vertex stream for joints/weights and a constant buffer for up to 128 bone and normal matrices. Larger palettes use CPU deformation. GPU draws are individual indexed draws, not GPU-skinned hardware instancing. Existing static mesh shaders are unchanged. Windows build and shader runtime testing are required. PBR remains pending.

## 2.2.2 PBR preview
GLB metallic/roughness factors and maps, normal maps (derivative tangent frame), ambient occlusion and emissive maps are supported by the built-in mesh pixel shader. Base colour and emissive maps are decoded from sRGB in the PBR shader. Direct directional GGX lighting and approximate ambient diffuse lighting are provided; no image-based lighting or shadows yet. The demo PBR checkbox selects the original lighting or PBR. Crowd counts extend to 2000; GPU skinning is retained. GPU-skinned instancing, culling and interrupted crossfade improvements are not included. Only TEXCOORD_0 and existing sampler behaviour are supported. Windows build and runtime shader compilation have not been tested.

## 2.2.3 crowd batching preview
Opaque compatible GPU-skinned draws are batched in groups of three using a constant-buffer palette (not a structured buffer). Each instance retains independent transforms and bone matrices. PBR remains enabled. Shader creation failure falls back to individual draws. Demo adds unlimited presentation and render draw count; presentation FPS may include repeated simulation frames. Frustum culling, LOD, structured buffers and crossfade interruption fixes remain pending. Windows build and shader execution not tested.

## 2.2.4 preview
Structured vertex shader bone/instance rows, up to 256 compatible draws per batch; individual GPU draw fallback on resource/shader creation failure. Optional approximate padded bind-pose frustum culling (off by default; not guaranteed for extreme animations). CSV benchmark samples 100/250/500/1000/2000 models after five seconds each, saving to Documents. Samples are snapshots, not interval averages. Existing GPU timestamp queries retained. LOD, animation throttling and interrupted crossfade fixes deferred. Windows build and shader execution not tested.

### 2.2.5 adaptive LOD preview

Optional GPU model LOD in Jolly3DModelDemo, disabled by default for baseline comparisons. Five screen-size bands (350/160/80/35 pixels) select cached representative-vertex clustering meshes. Clustering considers position, coarse normal and UV bins and dominant joint; retained vertices keep their original joint indices and weights. Degenerate and duplicate oriented triangles are removed. This is approximate, not an error-bounded simplifier; visual seams and silhouette changes are possible. Actual triangle counts and LOD distribution are shown; CSV includes LOD setting and submitted triangles. First use builds meshes synchronously and can briefly stall. No animation throttling or hysteresis in this preview. CPU animated meshes retain full detail. Fixed Vortice PS resource slot uint cast. Windows build and rendering not tested here.

## 2.3.0 game framework preview

New Jolly3DGameDemo (Release x64): WASD, Shift, Space, C, right drag and wheel. Starts with a cube player; Open character GLB loads a Y-up character and chooses clips containing idle/walk/run. Models without idle use bind pose. Terrain uses a sampled heightfield and triangle-consistent height queries. Character collision uses axis-aligned boxes and simple gravity, not a full physics solver. Camera obstacle avoidance, scene manager, shadows, skybox, NPCs and raycasting are not included yet. Keyboard polling is scoped to the active demo window to work with the WinForms render host. Existing renderer remains unchanged. Windows compilation/runtime not verified.

### 2.3.1 – Scene and patrol preview
Adds JollyScene3D, slab-based obstacle raycasts, six waypoint patrol agents with independent animation controllers, and optional third-person camera collision against expanded obstacle bounds and sampled terrain. The demo status shows the camera ray hit distance. Patrols are waypoint-based, not navmesh pathfinding; raycasts cover obstacle AABBs only, not terrain or mesh triangles. NPCs do not collide with one another. Shadows and skyboxes remain pending. Windows build and runtime not tested.


## 2.3.2 environment preview
JollyEnvironment3D adds a procedural gradient sky, directional and ambient lighting controls, and approximate terrain-following contact shadows. The game demo exposes toggles and sun azimuth/ambient sliders. Contact shadows are translucent terrain patches, not shadow maps; no mesh occlusion, skybox textures or image-based lighting are implemented. Windows build and visual validation pending.

## 2.3.3 directional shadow preview

JollyRenderFrame.DirectionalShadow opts the main mesh pass into a 2048-square directional shadow map. JollyDirectionalShadow.Create builds an orthographic light camera; bias and strength are configurable. The renderer writes light-space depth to an R32 float target with a separate depth stencil, then samples it with nine-tap PCF in the built-in lit and PBR shaders. Existing skeletal and crowd vertex shaders are reused. Set CastShadow=false on sky or other excluded meshes. Blended and custom shader meshes are excluded from casting. The demo offers a Shadow map checkbox; turn it off to use contact shadows. Fixed scene-centred coverage, no cascades, no automatic contact fallback on resource creation failure, and no hidden first-person player shadow. Extra shadow pass adds GPU work. Windows build and HLSL runtime validation not performed.

## 2.4.0 preview

Adds optional equirectangular PNG/JPEG sky textures, four-connected A* navigation for patrol agents, capsule/box horizontal collision and ray/triangle query, JSON obstacle layouts, and a standalone top-down Jolly3DLevelEditor. Open saved layouts using Open level in Jolly3DGameDemo. The editor places fixed-size buildings on the demo terrain; it is not a full 3D viewport editor. Navigation is grid-based, not a polygon navmesh. HDR/IBL, rigid-body dynamics, full mesh picking, cascaded shadows and animation LOD transitions are not implemented. Windows build and runtime validation remain outstanding.

## 2.4.1 development preview

Added `JollyPhysicsWorld3D` and `JollyRigidBody3D`, with fixed 120 Hz stepping, gravity, axis-aligned box contact resolution, mass-weighted impulses, friction and restitution. `JollyScene3D.Physics` advances with scene updates. Add bodies to `Physics.Bodies`; position is the box centre and mass zero denotes a static body. This is a translational discrete solver, not rotational rigid-body physics. No demo rendering or editor integration yet. HDR/IBL, cascaded shadows, polygon navmesh, animation optimisation and full 3D editor remain outstanding. Windows build/runtime not verified.

### 2.4.1 physics and navigation integration update

In Jolly3DGameDemo press B to drop a dynamic box above the player (maximum 128). Boxes render in the main scene and shadow pass. Loading a level clears the boxes. Diagnostics show body count and combined scene simulation time. The physics broad phase uses sweep-and-prune; NPCs have local separation steering, not guaranteed collision avoidance. The remaining HDR/IBL, cascaded shadows, polygon navigation, rotational physics, animation/LOD and full 3D editor work is not included. Windows compilation and runtime testing are required.

## 2.4.1 animation and navigation preview

NPC pose evaluation is cached at distance-dependent rates (full, 30, 15 and 8 Hz); animation clocks continue advancing. Screen-space mesh LOD uses 15% hysteresis. Grid routes are simplified using radius-expanded obstacle segment tests. No polygon navmesh or blended geometry transitions yet. Windows build and runtime not tested.

### 2.4.1 HDR lighting preview
Load a modern scanline-RLE Radiance .hdr panorama using HDR lighting in Jolly3DGameDemo. Clear HDR restores previous lighting. The loader projects linear HDR radiance into six cosine-weighted directional lobes; PBR uses these for diffuse illumination and approximate roughness-dependent specular reflections with Reinhard tone mapping. This is low-frequency lighting, not a full-resolution reflection map or prefiltered cubemap. The sky texture remains independently selected. Cascaded shadows are not implemented in this update. Windows/HLSL compilation remains untested.

## 2.4.1 rotational and polygon navigation preview

Physics bodies now expose quaternion orientation, angular velocity, box inverse inertia and off-centre impulses. The game demo renders rotating boxes. Collision response still uses enclosing AABBs and does not solve angular contact impulses. JollyPolygonNavigation provides A* over supplied convex polygons with reversed shared edges; automatic mesh generation, portal funneling and NPC integration are not included. Cascaded shadows, prefiltered HDR cubemaps, blended LOD and the interactive 3D editor remain outstanding. Windows build and runtime tests have not been performed.

### Rendering preview (2.4.1)
- Three nested player-centred directional shadow maps (12, 28 and 64 unit half-extents), with PCF and overlap blending. Not camera-frustum-fitted CSM.
- Floating-point HDR panorama with CPU box-filter mip chain and roughness-dependent reflection sampling. Not GGX-prefiltered cubemaps; six-lobe fallback retained.
- NPC LOD transitions use complementary screen-space dithering over 250 ms; one LOD casts shadows at a time. Temporary extra geometry during transition.
- Windows build, HLSL compilation and visual testing required.

### 2.4.1 navigation and editor preview
NPCs now request cached rectangular polygon routes generated around radius-expanded obstacle footprints, with grid fallback for large layouts or failed routes. The editor now uses a WPF perspective viewport with orbit, zoom, box picking, numeric position/size editing and compatible JSON saving. It does not yet support GLB placement, rotation, or DirectX editor rendering. Windows build/runtime not tested.

## 2.5.0 editor preview
The editor now hosts the engine DirectXControl, with scene hierarchy, inspector, asset preview browser, orbit/orthographic views, box picking, drag move/scale, snapping, undo/redo, and environment preview controls. JSON remains the existing obstacle-only format; GLB previews and environment settings are not persisted. Rotation, gizmos, terrain editing, play mode and full scene serialization remain pending. Build and runtime validation require Windows.

## Procedural sound effects (2.6.0 preview)

Run Demos/Audio/JollySoundEffectsDemo in Release x64. The original Sfxr editor uses engine synthesis and playback, retains SFS parameter files and WAV export.

```csharp
using Jolly2DEngine.Audio.SoundEffects;

using Jolly2DSoundEffects effects = new();
effects.Generate("PlayerLaser", JollySoundEffectPreset.Laser);
effects.Play("PlayerLaser");
```

Generate once and play repeatedly. Keep the service alive for the duration of gameplay. An existing JollyAudioManager can be passed to the constructor; StopAll then stops all effects on that manager. Cache and Generate accept volume, pitch and pan (baked into cached samples). ImportWave loads an existing audio file. Use CreatePreset and Mutate to generate variations. The service is intended for use from one game/UI thread. The demo uses a project reference for in-solution builds; external applications can reference the built engine DLL with its dependencies. Windows build and audio playback have not been tested here.

## 2.8.0 release candidate
See [release notes and testing guide](RELEASE-2.8.0.md).


## Repository layout

- `Jolly2DEngine/` — engine library.
- `Demos/2D/`, `Demos/3D/`, `Demos/Audio/` — showcase projects.
- `Applications/` — JollyAmp and JollyDrumMachine.
- `Editors/` — 2D and 3D editors.
- `Tests/` — test and benchmark projects, including standalone NativeInterop.

## Reusable audio controls

Jolly2DEngine includes `Jolly2DEngine.Controls.JollyRotaryControl` and
`Jolly2DEngine.Controls.JollyPianoKeyboard`, with WPF dependency properties,
MVVM bindings, configurable rendering and standard MIDI note events. They are
independent of DirectX and can be used by standalone WPF synth applications.
See [Audio controls guide](Jolly2DEngine/Documentation/AUDIO_CONTROLS_GUIDE.md).
Run `Demos/Audio/JollyControlsDemo` for an interactive test tone and control demo,
or `Tests/JollyControlsChecks` for Windows smoke checks.

## Shared audio DSP (2.8.0 RC3)

Added reusable stereo effect processing, multi-slot effect racks, filters, signed
envelopes, envelope curves and LFOs under `Jolly2DEngine.Audio.Dsp`. Existing
audio APIs remain supported. See [the audio DSP guide](Jolly2DEngine/Documentation/AUDIO_DSP_GUIDE.md)
and the `Tests/JollyAudioDspChecks` console project.
