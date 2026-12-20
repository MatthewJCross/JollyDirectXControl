# Jolly2DEngine

Jolly2DEngine is a DirectX 11 2D and 3D game engine for .NET 10 WPF applications.

## Features

- DirectX 11 rendering
- Sprites and sprite sheets
- Animation
- 2D camera
- Physics and collision
- Particles
- Audio
- Input
- Scenes
- UI
- Save and load
- Reliable TCP networking

## 3D graphics and performance

- Indexed meshes, textures, perspective and orthographic cameras.
- Depth testing, blending, culling and wireframe rendering.
- Materials, directional and point lighting, custom HLSL shaders.
- Configurable offscreen rendering, render-to-texture and offscreen readback.
- Persistent GPU mesh caching, automatic instancing of compatible opaque meshes and render-state optimisation.
- Optional transparent mesh sorting and rendering diagnostics.
- Mixed 2D and 3D rendering through the existing engine architecture.

Targets .NET 10 Windows / WPF, x64, Vortice.Direct3D11 and Vortice.DXGI 3.8.1, and NAudio 3.3.0.

See the [developer documentation](Documentation/README.md) for engine integration. The repository includes Jolly3DDemo for interactive rendering and stress testing. GPU timestamp profiling, arbitrary render-pass graphs and swap-chain capture remain future work.

## Networking

The networking API provides a lightweight length-framed TCP server and client without requiring an additional networking package.

- `JollyNetworkServer` accepts multiple clients and supports broadcast messages.
- `JollyNetworkClient` connects to a server and exchanges messages.
- `JollyNetworkMessage` provides byte and UTF-8 text payloads.
- Network receive processing runs in background tasks so it does not block the game or WPF UI thread.

### E9 GPU streaming extension
`JollyMeshState.BlendMode` selects default/opaque/alpha/additive/premultiplied/multiply blending. `JollyMeshDraw.SecondTexture` binds an optional second texture to custom pixel shaders at t1 (same sampler settings at s1). The 3D demo includes dynamic triangle streaming, blend modes and persistent offscreen colour/depth scenes. Existing defaults remain unchanged. GPU timestamps, nonblocking staging readback, stencil configuration and multiple persistent targets are not yet implemented. Windows build and GPU regression tests are required.

### E9.12–E9.14: named targets, stencil and GPU timing

`JollyRenderFrame(targetPasses: ...)` accepts ordered `JollyTargetPass` objects. Each name owns an independent RGBA8 colour and D24S8 depth/stencil surface, recreated on size changes. Set clear flags false to preserve contents. `JollyMeshDraw(SampleTarget: "name")` samples a previously rendered target in slot 0; sampling the active target is skipped. `CaptureOffscreenAsync("name")` captures that target; `ReleaseTarget(name)` queues disposal on the render thread. Release unused names explicitly.

`JollyMeshState.Stencil` accepts reference, masks and independent face comparisons/operations. Null disables stencil. Named passes independently clear stencil to zero.

GPU mesh timing uses four asynchronous timestamp/disjoint query sets, polls without flushing and drops samples if all slots are busy. Last/EMA/peak milliseconds are exposed on DirectXJollyRenderer; -1 means no valid sample yet. Measures mesh passes, not Present, CPU geometry generation or isolated uploads.

Jolly3DDemo adds Multiple render targets, Stencil masking and GPU benchmark (static/instanced/streamed). Test in Release x64; compare identical counts and camera settings, noting static mode disables instancing via an unlit material. Windows compilation and GPU validation are required.
# Native interoperability

`Jolly2DEngine.Interop.JollyNativeBuffer<T>` provides zero-initialised unmanaged storage with scoped pointer access. `JollyNativeLibrary` loads an explicitly located module and protects its lifetime during synchronous export calls. Both use SafeHandle. Neither synchronises buffer contents: callers must coordinate readers and writers. Do not retain pointers or delegates outside callbacks, or use asynchronous callbacks. For native code retaining pointers across calls, a separate long-lived ownership protocol is required. Use fixed-width blittable types and matching C ABI declarations; unmanaged C# types are not automatically ABI compatible. This is in-process sharing, not interprocess shared memory.

The optional standalone test is under Tests/NativeInterop. Run `dotnet run --project Tests/NativeInterop` for managed checks. In an x64 Visual Studio developer prompt, build the sample DLL with `cl /LD /EHsc Tests\NativeInterop\native.cpp /Fe:jollyinterop.dll` and pass its absolute path after `--` to the test command. No C++ compiler is required to build the engine itself. Existing emulator integrations are unchanged.

## GLB models

`JollyModelLoader.Load(path, renderer)` loads static embedded GLB models; `JollyModel.Draws` supplies mesh draws to the existing frame API. See the Jolly3DModelDemo README for limitations.

## Procedural sound effects (2.6.0 preview)

Run Demos/Audio/JollySoundEffectsDemo in Release x64. The original Sfxr editor uses engine synthesis and playback, retains SFS parameter files and WAV export.

```csharp
using Jolly2DEngine.Audio.SoundEffects;

using Jolly2DSoundEffects effects = new();
effects.Generate("PlayerLaser", JollySoundEffectPreset.Laser);
effects.Play("PlayerLaser");
```

Generate once and play repeatedly. Keep the service alive for the duration of gameplay. An existing JollyAudioManager can be passed to the constructor; StopAll then stops all effects on that manager. Cache and Generate accept volume, pitch and pan (baked into cached samples). ImportWave loads an existing audio file. Use CreatePreset and Mutate to generate variations. The service is intended for use from one game/UI thread. The demo uses a project reference for in-solution builds; external applications can reference the built engine DLL with its dependencies. Windows build and audio playback have not been tested here.

## Reusable audio controls

- `JollyRotaryControl`: bindable range, logarithmic mapping, snapping and reset.
- `JollyPianoKeyboard`: configurable MIDI note range, mouse/computer keyboard input,
  note events and MVVM note commands.

Both use the `Jolly2DEngine.Controls` namespace and are independent of DirectX.
