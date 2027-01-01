# Audio provenance

All audio in this lane is original and generated in code at runtime or validation time. No reference-game recordings, copied samples, extracted video/audio, logos, or third-party sample libraries are used.

## Generation model

- Gem clinks, cascades, collection streams, geodes, and rare-gem rewards are procedural combinations of modal resonators, filtered noise grains, deterministic envelopes, and nonlinear soft clipping.
- Tool, machine, drone, movement, UI, and reward cues are procedural filtered oscillators/noise/transient layers parameterized per gem, tool tier, machine kind, and cue subtype.
- Ambience beds are seamless procedural noise/oscillator fields; sparse chamber one-shots use deterministic seeded scheduling.
- Music is an original six-layer 8-bar loop at 96 BPM. Pulse, pluck, groove, machinery, sparkle, and finale stems are synthesized as separate synchronized PCM clips. Chamber variants transpose and re-voice the arrangement without changing stem length.
- `PcmBuffer.ComputeStableHash` is the validation fingerprint for deterministic renders. Recipe cache keys encode kind, seed, duration, sample rate, channel count, synthesis parameters, seamless-loop flag, and variant.

## Source-clean evidence hooks

Run `Steal Every Gem/Audio/Render and Validate All Audio` in the Unity editor. The generated `Assets/Audio/audio_validation_report.txt` validates catalog coverage, finite/non-silent PCM, peak ceilings, deterministic repeated renders, loop-boundary continuity heuristics, variant distinctness, and synchronized music lengths.

The audio runtime never loads external `.wav`, `.ogg`, `.mp3`, `.aiff`, or video-derived files. The only generated Unity asset expected on disk is the mixer routing asset `Assets/Audio/Resources/StealEveryGemMixer.mixer`; it contains routing and parameter metadata, not copied audio content.
