# Jolly2DEngine 2.0.1 Documentation

Jolly2DEngine is a .NET 10 Windows/WPF 2D and 3D game engine using DirectX 11 for rendering and NAudio for audio. It supports games, graphical desktop applications and emulator front ends.

This documentation is intended to be the **developer manual and API reference**, not just a project description.

## Developer manual

- **[Comprehensive Developer Manual (PDF)](Jolly2DEngine_2_0_1_Comprehensive_Manual.pdf)** — 131-page reference covering architecture, starter projects, subsystem usage, examples and API declarations.
- **[Comprehensive Developer Manual (Word)](Jolly2DEngine_2_0_1_Comprehensive_Manual.docx)** — editable edition of the same manual.

## Start here

1. **[Project setup and first game](docs/SETUP_AND_USING_THE_ENGINE.md)** — create a WPF project, add the engine, create `DirectXControl`, initialise the renderer, start `JollyGame`, create scenes and objects, and use the major systems.
2. **[Subsystem guide](docs/SUBSYSTEM_GUIDE.md)** — understand lifecycle, threading, rendering, physics, input, audio, assets, saving, UI, particles and networking.
3. **[Graphics and Rendering guide](docs/GRAPHICS_AND_RENDERING_GUIDE.md)** — sprites, composition, transparency, text, triangles, textures, TV static, camera and DirectX rendering.
4. **[Audio subsystem guide](docs/AUDIO_SUBSYSTEM_GUIDE.md)** — configure playback, equaliser bands, audio effects, Fourier analysis, spectrum data and beat detection.
5. **[Tile-map guide](docs/TILE_MAP_GUIDE.md)** — create tile grids, assign an atlas, render visible tiles, configure collision, animation, hazards and conveyors.
6. **[Complete public API reference](docs/API_REFERENCE.md)** — original public declaration inventory, grouped by source file.
7. **[API usage and parameter reference](docs/API_USAGE_REFERENCE.md)** — historical method and constructor reference with parameter and return descriptions.
8. **[Enumeration reference](docs/ENUMS.md)** — original enumeration inventory and values.

## API documentation by subsystem

- `docs/api/Core_*.md` — game loop, game objects and game time
- `docs/api/Graphics_*.md` — sprites, textures, composition, static generation and render snapshots
- `docs/api/Rendering_*.md` — camera, DirectX, texture management and sprite sheets
- `docs/api/Input_*.md` — keyboard, mouse, gamepad and input facade
- `docs/api/Physics_*.md` — colliders, collision tests, physics and character controllers
- `docs/api/Scene_*.md` — scenes and scene management
- `docs/api/UI_*.md` — UI elements and controls
- `docs/api/Audio_*.md` — audio manager, effect chain, equaliser, analysis, Fourier transform and effects
- `docs/api/Assets_*.md` — asset loading and lifetime
- `docs/api/Particles_*.md` — particle emitters and systems
- `docs/api/Save_*.md` — save-state and save-slot APIs
- `docs/api/Networking_*.md` — TCP client/server/message APIs
- `docs/api/Diagnostics_*.md` — profiling and diagnostics
- `docs/api/World_*.md` — tile maps

The original API pages describe the 1.2.0 API. Consult the comprehensive manual’s current source declaration index and the engine source for additions and changes through 2.0.1. The historical descriptions have not all been revalidated.

## Engine architecture

```text
WPF application / UI thread
    +-- DirectXControl (host)
    +-- JollyLogViewer (optional)
    |
    +-- JollyGame / dedicated game thread
           +-- JollyGameTime / input
           +-- JollySceneManager
           |      +-- JollyScene
           |             +-- JollyGameObject / physics / colliders
           +-- Assets / UI / particles / save / networking
           +-- JollyRenderFrame (immutable snapshot)
                    |
                    v
              DirectXJollyRenderer
                    |
              DirectXRenderer / render thread
                    +-- Camera / textures / sprites / meshes
                    +-- DirectX 11 / presentation

Audio manager --> PCM buffer --> NAudio playback callback
Native interop --> unmanaged buffers / leases / native libraries
Logging --> bounded queue --> background file writer
Diagnostics --> engine / renderer / audio / logger snapshots
```

## Current engine features

| Area | Capabilities |
| --- | --- |
| Timing | High-resolution scheduling, independent update, submission and presentation rates |
| Graphics | Sprites, text, primitives, meshes, render targets, camera and tile maps |
| Frame submission | Immutable snapshots, cached frames, submission throttling and presentation statistics |
| Audio | Music, effects, analysis and adaptive stereo PCM streaming |
| Logging | Asynchronous file logging, rotation, Drop/Wait overflow policies and WPF log viewer |
| Native interoperability | Scoped native buffer access, persistent leases and native library exports |
| Threading | Optional single-producer/single-consumer triple-buffer exchange |
| Diagnostics | Engine health snapshots, memory and GC statistics, CPU and timing benchmarks |

## Extended guides

These links refer to the repository-level documentation directory:

- [Quick start](../../Documentation/QuickStart.md)
- [Architecture](../../Documentation/Architecture.md)
- [Threading and ownership](../../Documentation/Threading.md)
- [Native interoperability](../../Documentation/NativeInterop.md)
- [Performance](../../Documentation/Performance.md)
- [Benchmark results](../../Documentation/BenchmarkResults.md)
- [API additions](../../Documentation/API-Reference.md)
- [Migration](../../Documentation/MigrationGuide.md)
- [Troubleshooting](../../Documentation/Troubleshooting.md)
- [Regression testing](../../Documentation/Regression.md)

## Example applications

| Demo | Focus |
| --- | --- |
| [Jolly2DEngineLab](../../Tests/Jolly2DEngineLab/) | Engine experiments and benchmark suite |
| [Jolly2DBeamRider](../../Demos/2D/Jolly2DBeamRider/) | Arcade gameplay |
| [Jolly2DElite](../../Demos/2D/Jolly2DElite/) | Space-game rendering |
| [Jolly2DTronCycles](../../Demos/2D/Jolly2DTronCycles/) | Light-cycle gameplay |
| [Jolly3DDemo](../../Demos/3D/Jolly3DDemo/) | 3D graphics |
| [JollyAmp](../../Applications/JollyAmp/) | Audio playback and visualisation |
| [JollyDrumMachine](../../Applications/JollyDrumMachine/) | Audio sequencing |

## Important implementation facts

- Target: `net10.0-windows`.
- WPF and Windows Forms are enabled because the DirectX host uses WPF/WinForms interop.
- The project targets x64.
- DirectX shader bytecode is packaged under `Rendering/DirectX/Shaders`.
- The normal game update loop runs on a dedicated `Jolly2D Game Thread`.
- Input edge states should be read during update before `EndFrame()` advances them.
- `DirectXJollyRenderer` is the recommended high-level renderer; use `DirectXRenderer` directly only when building lower-level integrations.

## API conventions

Unless a specific type says otherwise:

- Positions, sizes and velocities are expressed in engine world units.
- `float` values are used for world/render quantities.
- Colours use `JollyColor` with components in the `0..1` range; `JollyColor.FromBytes` is provided for `0..255` colour input.
- Audio volumes are clamped to `0..1`.
- Sprite opacity is clamped to `0..1`.
- Boolean input methods named `Is...Down` represent held state; `Is...Pressed` and `Is...Released` represent frame transitions.

## Threading and resource ownership

- Keep simulation updates independent of optional presentation submissions. Use `TryBeginFrame` before building replaceable frames, not before required simulation or ordered render-target work.
- Reuse immutable render frames only while referenced resources remain valid.
- Marshal WPF UI changes to the dispatcher. Do not access UI controls directly from game or audio threads.
- Keep native leases and libraries alive until native workers stop. Synchronise shared memory contents separately.
- The triple-buffer exchange is opt-in; it is not integrated into the DirectX frame pipeline.
- Choose Drop logging for nonblocking producers or Wait when backpressure is acceptable.

## Performance and validation

Run Jolly2DEngineLab in Release x64. Reports are written to `Benchmarks/` and logs to `Logs/` beneath the executable directory. Compare like-for-like workloads, distinguishing cached and rebuilt frames. Inspect update and presentation rates, jitter, allocations, GC counts, CPU utilisation and audio/logging counters.

Version 2.0.1 is a release candidate. Windows compilation, full demo regression, native DLL integration tests and GPU resource lifecycle validation remain outstanding. See [release notes](../../UPDATE-2.0.1.md) and [changelog](../../CHANGELOG.md).

## Source of truth

The current engine source is authoritative. This documentation retains the detailed 1.2.0 guides and adds the 2.0.1 comprehensive manual and newer subsystem guidance. Update API inventories and usage descriptions alongside future source changes. XML documentation generation is enabled, but public-member comment coverage is not exhaustive.
