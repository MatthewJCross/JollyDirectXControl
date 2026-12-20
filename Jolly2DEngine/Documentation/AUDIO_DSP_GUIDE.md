# Shared audio DSP — 2.8.0 RC3

The new `Jolly2DEngine.Audio.Dsp` namespace provides reusable, sample-clock DSP for synthesizers, audio tools and games. It is independent of the WPF controls and NAudio output device. Existing audio APIs and controls remain available without changes.

## Components

- `JollyStereoEffect`: persistent stereo processor with delay, chorus, flanger, phaser, tremolo, reverb, early reflections, EQ, overdrive, distortion, exciter, rotary/ensemble and combined effect families. The 33 effect selections share software DSP kernels; they are not exact reproductions of hardware algorithms.
- `JollyEffectRack`: 1–8 preallocated slots, serial or parallel-average routing, smoothed bypass.
- `JollyOnePoleLowPass` and `JollySmoothedLowPass`: independent voice/channel filters, with the latter offering two-pole Butterworth filtering and coefficient smoothing.
- `JollySegmentEnvelope`: up to eight signed segments, a held sustain level and release on note-off.
- `JollyEnvelopeCurves`: linear, exponential, logarithmic and Bezier curve evaluation.
- `JollyLfo`: sine, triangle, square and rising/falling saw modulation.

## Creating a stereo rack

```csharp
using Jolly2DEngine.Audio.Dsp;

JollyEffectRack rack = new(48000, 3);
rack.Configure(
[
    new JollyEffectSettings(JollyEffectKind.Chorus1, DelayLeft: 20, Rate: 0.8),
    new JollyEffectSettings(JollyEffectKind.StereoDelay,
        DelayLeft: 250, DelayRight: 375, Feedback: 25),
    new JollyEffectSettings(JollyEffectKind.Hall1, Decay: 2.0)
], serialRouting: true, reset: true);
```

In the audio render callback, pass an interleaved stereo float span to `rack.Process(samples)`, or call `rack.Process(ref left, ref right)` for double-precision frames. Construct and configure the rack outside the per-sample loop. Use the same existing audio lock for settings updates, rendering and clearing. Instances are stateful and must not be shared concurrently across independent channels or voices.

Delay and pre-delay settings are milliseconds (delay 1–2000 ms), decay is seconds, LFO rate is Hz, EQ gains are dB, and mixes, feedback, depth and damping are percentages. OutputLevel uses the 0–99 scale. The default mix crossfades dry and wet; `AdditiveMix: true` uses a wet send added to the original input. Output limiting remains the caller's responsibility. Settings changes within one effect kind smooth the wet/dry mix; switching effect family clears its state. `Clear()` resets the effect history.

## Example envelope

```csharp
JollySegmentEnvelope envelope = new();
envelope.Start(0,
[
    new JollyEnvelopeSegment(1, 0.01),
    new JollyEnvelopeSegment(0.65, 0.15, JollyEnvelopeCurve.Exponential)
], new JollyEnvelopeSegment(0, 0.3), 48000);

// Once per voice sample:
double level = envelope.Next();

// On note-off:
envelope.Release();
```

Signed values are supported for pitch/filter modulation as well as amplitude. A zero-duration segment consumes one frame.

## Application migration

- JollyM1Synth: retain ROM decoding, effect parameter mapping, programs/combinations, synthesis and output. Replace local effect processors with the shared rack.
- JollyD50Synth: retain LA synthesis, patch mapping and tone routing; use shared DSP instances per required signal path while preserving tone and global effect routing.
- JollyFMSynth: retain operator algorithms, patch settings and voice allocation; replace local effects, filters and curve/envelope primitives. Match additive wet-send behavior and original parameter ranges when adapting.

Legacy audio effect classes are not removed in this release. Do not delete the application-local processors until sound/level regression checks have been performed against the original application. The new implementation is not guaranteed to sound identical to every old algorithm.

## Build and checks

Build the engine in Visual Studio with Release | x64. Run the new console test project:

```powershell
dotnet run --project Tests/JollyAudioDspChecks/JollyAudioDspChecks.csproj -c Release -p:Platform=x64
```

Copy the freshly built Jolly2DEngine.dll into a consuming application's Libraries folder. This archive is source only; the existing LocalPackages directory is retained from RC2 and does not contain a newly built RC3 package.
