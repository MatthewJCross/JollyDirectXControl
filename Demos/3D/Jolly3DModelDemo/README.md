# Jolly3DModelDemo — GLB static model preview

Set Jolly3DModelDemo as startup project, x64. The bundled Sample.glb opens automatically. Open GLB selects another model. Right drag orbits, middle drag pans, wheel zooms. Reset restores the camera. Toggle textures, lighting, wireframe and automatic rotation.

Engine API: `JollyModelLoader.Load(path, renderer)` after DirectX readiness; `model.Draws(world, viewProjection, eye)` returns mesh draws for `JollyRenderFrame`. Models preserve original units; the demo alone centers and scales them. Meshes and textures are reused within a model. The demo caches opened models until exit, so restart to reload modified files or release cached assets.

Supported subset: GLB 2.0, embedded buffer and PNG/JPEG images, triangle lists, indexed/nonindexed geometry, interleaved accessors, vertex colors, UV0, normals (generated if absent), scene hierarchy, matrix/TRS, base color and basic alpha modes. Existing engine lighting is used, not full glTF PBR. Culling is disabled; texture sampling uses linear wrap. Standalone glTF, external assets, sparse accessors, compressed meshes, skinning, morph targets and animation are not implemented. Required extensions are rejected. Static preview does not apply animation or morph targets. No settings persistence yet.

Validation: source inspection and sample container checks only; Windows WPF/DirectX build and runtime testing are required.

## Skeletal preview
Supports four joint weights, inverse bind matrices, node animation and LINEAR/STEP/CUBICSPLINE interpolation. Select a clip and toggle Play / loop; adjust speed with the slider. CPU skinning produces transient indexed meshes for the existing DirectX renderer. GPU skinning, morph targets, animation blending and full PBR remain future work. The supplied marine model is not redistributed; open your own copy. Windows compilation and visual validation are required.

### Animation controller and crossfade preview
Switch clips to crossfade local bone transforms. Set fade duration to zero for immediate switching. Pause and drag the timeline to inspect poses. Each controller owns its playback state; models can be shared. Interrupting a fade starts from the outgoing clip, not the composite pose. CPU skinning remains active; GPU skinning and PBR are not included in this update. Windows compilation and runtime verification are required.

## 2.2.0 preview 1
Select 1, 10, 50 or 100 characters and reset camera to frame the crowd. Shared animation pose evaluates CPU skinning once per frame; disabling it evaluates the same pose separately for each model for comparison. Disable lighting to permit existing hardware instancing for opaque, non-masked parts. Lit and transparent parts retain the normal renderer. CPU preparation includes pose evaluation and draw creation; submitted draws are not hardware draw calls. GPU skinning, PBR and independent crowd animation are not implemented in this preview.
