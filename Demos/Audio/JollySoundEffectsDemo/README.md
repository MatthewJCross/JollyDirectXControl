
## Procedural sound effects (2.6.0 preview)

Run Demos/Audio/JollySoundEffectsDemo in Release x64. The original Sfxr editor uses engine synthesis and playback, retains SFS parameter files and WAV export.

```csharp
using Jolly2DEngine.Audio.SoundEffects;

using Jolly2DSoundEffects effects = new();
effects.Generate("PlayerLaser", JollySoundEffectPreset.Laser);
effects.Play("PlayerLaser");
```

Generate once and play repeatedly. Keep the service alive for the duration of gameplay. An existing JollyAudioManager can be passed to the constructor; StopAll then stops all effects on that manager. Cache and Generate accept volume, pitch and pan (baked into cached samples). ImportWave loads an existing audio file. Use CreatePreset and Mutate to generate variations. The service is intended for use from one game/UI thread. The demo uses a project reference for in-solution builds; external applications can reference the built engine DLL with its dependencies. Windows build and audio playback have not been tested here.
