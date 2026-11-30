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
