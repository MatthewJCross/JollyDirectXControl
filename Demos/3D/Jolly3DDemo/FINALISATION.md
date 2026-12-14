# 3D renderer optimisation pass

Immutable JollyMesh instances now reuse GPU vertex/index buffers. Unused buffers are evicted after 120 render submissions (checked every 60); all cached buffers are disposed with the renderer. Reuse mesh instances rather than recreating them every frame. Draw order is preserved, including transparent geometry. Consecutive identical mesh, shader, texture and render-state bindings are skipped. Each draw still uploads its own constants and issues DrawIndexed; this is not instancing.

Regression checklist (Windows, Release x64): run every demo scene; change render target resolution repeatedly; test mouse/keyboard; test 100, 1000 and 10000 objects; switch back to a simple scene; resize and close; run Tron and other existing 2D demos. Compare FPS with the previous build on identical settings.

Outstanding: framebuffer readback, general render graph, game-loop migration, instancing, transparent sorting, GPU timestamps and Windows regression verification. Existing single offscreen pass and custom shader ABI are unchanged.
