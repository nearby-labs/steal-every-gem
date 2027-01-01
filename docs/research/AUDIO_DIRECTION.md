# Audio Identity & Implementation Brief — Vault Gem Heist Recreation

**Scope.** Production-ready audio direction for an original, legally clean recreation of the mechanics/experience of *I Found A Vault Full Of Gems So Now I'm Stealing Every Single One* in Unity 7 beta, using Bloodshot where useful for procedural/source-clean audio generation. This is not a license opinion; maintain a provenance manifest and review all third-party terms before shipping.

---

## 1. Verified reference observations

### Game facts that drive audio
- Three vertically stacked spaces: **Vault = 1,000,000 gems**, **Strongroom = 10,000,000**, **Hoard = 100,000,000**.
- Fifteen gem types in value layers; nine carried tools: bare hands, bucket, suitcase, gem vac, backpack vac, cargo net, net launcher, tube lance, laser pointer/drone swarm.
- Machines: tube ports, sixteen intake bells, sixty-four floor chutes; geodes; FACETS light boards; phantoms; bag-carrying drones; rare gems; floor fences; cargo lift; teleport buttons.
- Solo and up to four-player online co-op; one wallet; no guards and no alarms.
- Thirty-eight achievements confirm audio-worthy milestones: first fence, layer discoveries, every tool purchase, first/all facet cuts, golden fistful, Magpie, rare gems, full crew, repaired machines, vault/strongroom/hoard completion, speedrun, co-op completion.

### Reference audio evidence
- The Steam gameplay trailer uses separate upbeat electronic promotional music with bright synths, punchy drums, whooshes, UI-like beeps, and a final jingle. Treat as marketing context, not gameplay truth.
- In sampled no-commentary longplay segments across the three vaults, continuous gameplay music was not audible. The dominant soundscape was repetitive digging/scraping, metallic/gem clinks, footsteps, machinery, intermittent chimes, low room/machine rumble, and narrow/center-heavy stereo.
- Measured channel correlation in those gameplay captures was **0.979–0.999** versus **0.881** in the trailer, supporting the observation that gameplay is much narrower/center-weighted than the promo mix.
- Late strongroom sample: a clear two-pitch completion chime occurs, followed by a quieter near-silent gap. Hoard entry sample: tool impacts transition into a heavy mechanical sliding hatch sound and deep subterranean rumble.
- Final completion window: gem chime, completion stinger, machinery wind-down, then silence. Credits end with upbeat retro/electronic music.
- End credits visible in the longplay credit sounds to Joseph Sardin/Pierre Sibanarco of BigSoundBank and BMacZero/Zane Little Music of OpenGameArt, marked CC0; music credits include CleytonKauffman’s “Buy Something!” and Alex McCulloch/Pro Sensory’s “Tuesday Vibraphone,” “Jazz (Saxophone),” and “Once in a While,” marked CC0.
- OpenGameArt describes “Buy Something!” as bossa-nova/elevator/store music. This establishes a light lounge/shop/caper reference point, but do not reuse or imitate the exact tracks.
- Player-facing reviews aggregated from Steam call the game fun/relaxing and satisfying, but criticize late-game drag; one review says the final big tool was not very satisfying. Audio must therefore make automation feel more alive rather than merely louder.

---

## 2. Creative audio identity

### Pillars
1. **Gems are the rhythm section.** Every scoop, cascade, pour, intake, and chute produces tuned crystalline micro-percussion. High collection rates become musical texture rather than noise.
2. **A cozy caper, not a stealth thriller.** There are no guards or alarms. Use playful jeweler/lounge/caper color, not constant tension or surveillance motifs.
3. **Human-scale becomes industrial.** Hands and buckets sound intimate/dry; vacuums, tube ports, bells, chutes, and drones progressively add width, depth, machinery rhythm, and room resonance.
4. **Depth changes the acoustic world.** Vault is close and controlled; Strongroom is concrete/machine-like; Hoard is vast, low, and reverberant.
5. **Rewards are precise, tactile, and sometimes silent.** Completion should duck the world, isolate the final gem, hold a short silence, then release a hatch/stinger.

### Sonic signature
**“Crystalline caper lounge”**: glass/FM plucks, soft brushed or electronic percussion, rounded synth bass, vibraphone/marimba-like tuned percussion, jeweler’s-workshop clicks, pneumatic machinery, and modal jewel impacts. Original composition; no copied melody, samples, or exact arrangement.

Recommended musical kernel:
- **Core tempo:** 96 BPM, 4/4; menu sparser/slower feel, finale brighter/faster feel without changing loop timing.
- **Mode:** D Dorian for the main motif; darker/lower orchestration in Strongroom; more open/luminous orchestration in Hoard.
- **Motif contour:** five- to eight-note ascending gem arpeggio followed by a falling answer; use scale degrees 1–♭3–5–9–♭7 as a recurring pluck figure.
- **Loop unit:** 8 bars at 96 BPM = 20 seconds; sections can be horizontally chained in 20/40/60-second musical cells.

This is intentionally slower and more relaxed than the promotional material because the game is multi-hour incremental play.

---

## 3. Adaptive music design

### Layer system
Use synchronized stems, all looped on the same bar grid:

| Layer | Content | Default use |
|---|---|---|
| L0 Silence/space | no music or sparse pad tail | opening, post-completion hush, player idle in menu-like states |
| L1 Pulse | soft sub/round bass + very light kick or low pulse | first vault entry, early manual phase |
| L2 Pluck | glass-FM/vibraphone motif | after first sale / once core loop is understood |
| L3 Groove | brushed hats/light percussion + bass movement | bucket/suitcase/vac progression, sustained collection flow |
| L4 Machinery harmony | muted industrial percussion, pads, low metallic accents | Strongroom and machine repair |
| L5 Automation sparkle | fuller arpeggio, airy pad, high gem-like counterpoint | Hoard/drone/chute automation |
| L6 Finale layer | bright cadence/extension | final 10% of each vault and completion sequences |

### Horizontal states
- **Menu:** L0+L2 only, sparse motif every 2–4 bars.
- **Vault early:** L1+L2.
- **Vault flow:** L1+L2+L3.
- **Vault completion approach:** add L5 at low volume for final 10–15%.
- **Strongroom:** same motif in lower instrumentation; L1+L3+L4.
- **Hoard:** L1+L2+L4+L5, but reduce lead melody density to avoid fatigue under machine SFX.
- **Credits/finale:** original upbeat electronic-caper arrangement, not the reference track.

### Transition rules
- Compute desired layer gains every frame, but apply changes only on beat/bar boundaries using `AudioSettings.dspTime` and `AudioSource.PlayScheduled` for sample-accurate stitching.
- Use 1-bar fades for ordinary layer changes, 2-bar fades for depth transitions, and immediate/150 ms fade-out for completion silence.
- Drive intensity from a smoothed `collectionRate`, `automation01`, `depthIndex`, `remainingGems01`, and `recentReward` rather than directly from raw click count.
- Duck music 3–6 dB when reward stingers or dense machine cascades peak; use a slow enough release (~500–900 ms) that it does not pump.

### Bloodshot music production path
- Use Bloodshot `Score`/`Groove` with deterministic seeds to compose original stems; use `bounce_stems` for Unity layer control.
- Use `Score.bounce_loop`/loop QA for seamless loops; concatenate loop+loop and verify cyclic seam, loudness, clicks, true peak, stereo correlation, and mono compatibility.
- Do not bake vertical adaptivity into one stereo file. Bake stems, then mix adaptively in Unity.
- Pin the Bloodshot commit. It is MIT-licensed but explicitly early 0.1.x and unstable.

---

## 4. Sound effects bible

### Gem vocabulary
Use modal/granular synthesis rather than a single “coin” cliché.

**Single gem pickup**
- 2–4 ms noise/impulse excitation into 3–5 inharmonic resonators.
- 80–300 ms decay depending on gem size/value.
- Bright but controlled: avoid sustained harsh 3–5 kHz accumulation.
- Per-family pitch/timbre table: deeper/rarer gems generally higher brilliance and longer decay, not uniformly higher pitch. Reserve a few lower “expensive” fundamentals so dense high play does not become piercing.
- Randomize ±15–25 cents and ±1–2 dB; never repeat the exact same variant back-to-back.

**Scoop/cascade**
- Split each collection into staggered grains over 60–200 ms.
- Low-rate collection: individual ticks.
- Medium-rate: clustered cascades.
- High-rate: continuous granular stream with density, brightness, and amplitude parameters; do not spawn one voice per gem.

**Gem bed / avalanche**
- Lowpassed granular noise plus sparse individual jewel ticks.
- Loudness/brightness follows visible velocity and mass; settle tails must decay quickly so the pit does not hiss constantly.

**Rare gem**
- Distinct two- or three-note harmonic ping + short sub thump + 300–500 ms shimmer tail.
- Always paired with a visual flash/case UI cue.

**Geode**
- Dry stone fracture transient, internal crystal bloom, then small cascade.
- Make the crack materially different from normal gem ticks: broadband snap + short rocky debris noise.

### Tool vocabulary
| Tool | Required sonic character | Implementation notes |
|---|---|---|
| Bare hands | skin/palm scoop, finger brushes, tiny gem collisions | 6–8 soft scoop variants; no metal tool transient |
| Bucket | rim knock, scrape, handle creak, gem pour | separate scrape/pour layers; pitch down for fuller bucket |
| Suitcase | shell thump, hinge/latch, zip/fabric movement | latches should read as container progression, not generic UI |
| Gem vac | small motor spool, suction hiss, hose rattle | loop RPM/air noise tied to suction state; gems rattling inside hose |
| Backpack vac | lower/larger motor, body movement, stronger airflow | more low-mid weight, not just louder gem vac |
| Cargo net | rope/fabric swish, weighted drag, mass movement | long textured drag loop with gem aggregate noise |
| Net launcher | pneumatic/spring launch, net unfurl, landing spread | powerful but short; avoid gun-like violence |
| Tube lance | resonant tube, pressure valve, high-velocity suction ticks | tube modes around low-mid frequencies; continuous stream aggregation |
| Laser pointer | precise electronic chirp, low beam hum, target confirmation | subtle; the reward is the drone response, not a loud laser |
| Drone swarm | small rotor chorus, servo ticks, bag strain, coordinated movement | multiple pitch-offset narrowband rotor loops, low enough volume to avoid mosquito fatigue |
| Phantoms | ghosted copies of current tool | same tool sound delayed/chorused/reverberated at reduced level |

### Machine vocabulary
- **Tube ports:** pressure build, solenoid clunk, bag launch whoosh, rattling tube travel, arrival thump at fence. Spatialize travel if visible/audible along the tube.
- **Intake bells:** resonant metal bell bodies plus suction noise. Give the sixteen bells related modal pitches so full activation forms a mechanical chord rather than sixteen identical clangs.
- **Floor chutes:** heavy grate slide, latch clunk, low avalanche rumble, distant gem ticks. Sixty-four chutes must be grouped/instanced, not individually voiced.
- **Cargo lift/floor fences:** hydraulic/motor hum, cable tension, relay clunks, repair completion lock-in.
- **Teleport buttons:** warm relay click + short reverse shimmer/confirmation; no huge sci-fi teleport explosion.
- **Fence/ledger/black market:** gem pour onto tray/scale, mechanical counter ratchet, rolling total ticks, ledger stamp/lock. Create an original cash-register-like reward without copying a stock register sample.
- **FACETS board:** light-board hum, gem rotation, micro-grinder/cutting wheel, facet snap ping, completion arpeggio.

### UI vocabulary
Use jeweler/workshop materials rather than generic digital beeps.
- Hover: 20–40 ms glass/metal tick, quiet.
- Confirm/click: two-part wooden/glass tap, 60–100 ms.
- Back/close: softer reversed or lower variant of confirm.
- Deny: dull muted thud; no harsh buzz.
- Purchase: mechanical stamp + small gem/coin cascade + rising motif fragment.
- Panel open/close: metal/paper slide or soft pneumatic movement.
- Slider: quantized micro-ticks; do not emit continuous noise while dragging.
- Achievement/quest: short crystalline chime, distinct from ordinary pickup.
- Leaderboard/completion screen: subdued ceremonial chord, not a fanfare every time.

### Completion/selling stingers
- **First sale:** short tutorial-like reward motif; never repeat at full intensity.
- **Normal sale:** gem pour + counter ratchet + terminal stamp/lock; scale intensity with sale value but cap repetition.
- **New layer:** low room shift + single bright layer-specific chime.
- **Tool unlock:** mechanical presentation clunk + motif fragment colored by the tool.
- **Vault completion:** final gem ping → music/ambience duck to silence or near-silence (~400–800 ms) → counter roll → deep hatch release → musical cadence.
- **Final completion:** extended payoff in which collected-gem granular percussion resolves into the main motif, then transitions to a relaxed credits loop.

---

## 5. Ambience and spatial audio

### Ambient beds
- **Lobby/fence:** warm quiet room tone, low HVAC, distant electrical ballast, occasional building tick. Very low level; avoid hiss fatigue.
- **Vault pit:** controlled interior reflections, subtle gem-bed settling, metal/structural ticks, occasional granular slope movement.
- **Strongroom:** concrete/machine room hum, pipe resonance, fan/air handler, valve ticks, dormant bell overtones.
- **Hoard:** vast low air movement, distant chute rumble, long structural resonance, sparse jewel-bed movement. Make silence feel large rather than empty.

Use random one-shot emitters for metal expansion ticks, small gem settling, pipe knocks, servo/valve movement. Randomize intervals; avoid clockwork repetition.

### Unity spatial settings starting points
- Music/UI: `spatialBlend = 0` (2D), priority high.
- Player tool sources: mostly near-field, `spatialBlend` 0.5–0.8 so they remain present but positioned.
- World machines/drones/gem emitters: `spatialBlend = 1`.
- Doppler: 0 for most sources; 0.1–0.3 maximum for drones/flying bags if noticeable motion benefits.
- Starting distances: gem ticks min 1/max 12 m; player tools min 1/max 18 m; drones min 2/max 35 m; machines min 4/max 60 m. Tune to actual level scale.
- Music priority near 0; reward/UI next; player tool and nearby gem feedback before ambient or distant machinery.

### Reverb/occlusion
- Native fallback: Reverb Zones or mixer send levels per volume: Vault short chamber, Strongroom concrete/plate, Hoard large/long but low wet level.
- Better optional path: Steam Audio (Apache 2.0) for occlusion/reflections. Validate Unity 7 compatibility early because its public compatibility statement is broad but not Unity-7-specific.
- Lightweight fallback occlusion: raycast only important looping emitters every 0.1–0.2 s; lowpass from 22 kHz open to roughly 900–1800 Hz occluded, with 6–12 dB level reduction.
- Vertical depth transition: lowpass/attenuate upper lobby as the player descends; hatch state should alter occlusion and reverb sends.

---

## 6. Mixing and loudness

### Mixer hierarchy
```text
Master
├─ Music
│  ├─ Music_Pulse
│  ├─ Music_Pluck
│  ├─ Music_Groove
│  ├─ Music_Machinery
│  └─ Music_Sparkle
├─ Ambience
│  ├─ Amb_Beds
│  └─ Amb_OneShots
├─ Gameplay
│  ├─ Gems
│  ├─ Tools_Player
│  ├─ Tools_Coop
│  ├─ Machines
│  ├─ Drones
│  └─ Movement
├─ UI
├─ Stingers
└─ AccessibilityCues (optional/nonessential reinforcement)
```

### Starting balance philosophy
- Gem feedback and tool causality are the loudest moment-to-moment elements.
- Music sits several dB behind gameplay and never competes with dense cascades.
- Ambience should disappear when muted emotionally, not dominate.
- Stingers may briefly lead the mix but must be short.
- Use ducking from Stingers/Gameplay density into Music and Ambience; do not sidechain every individual gem tick.

### Targets
- Runtime target for PC capture: approximately **−18 LUFS integrated ±1.5 LU**, true peak at or below **−1 dBTP**; validate against actual gameplay rather than normalized individual clips.
- Bloodshot cinematic/default pipeline target is documented as **−16.5 LUFS** with **−1.6 dBTP** ceiling; use that for rendered cinematics/trailers unless a distribution platform requires otherwise.
- Maintain intentional dynamic range; do not normalize sparse foley to music loudness.

---

## 7. Randomization, aggregation, and performance

### Repetition control
- Use Unity Audio Random Containers with Shuffle for variant pools; Shuffle removes clips until all have played, while Random can repeat.
- Use `Avoid Repeating Last` where available; require at least 2–3 clips before repetition for common impacts.
- Randomize volume/pitch modestly: gem ticks ±15–25 cents/±1–2 dB, heavy impacts ±30–50 cents/±2–3 dB, UI almost no pitch variation.

### Voice-count safety
Never bind one AudioSource per gem or per machine cell.
- `<=12` gem events/s: individual voices.
- `12–40/s`: cluster into cascades.
- `>40/s`: continuous granular loop + parameter modulation.
- Cap simultaneous ordinary gem voices (start with 24–32) and reserve voices for stingers/UI/player.
- Group the 16 intake bells and 64 chutes into zones/emitter clusters.
- Monitor Unity Audio Profiler: playing sources, audio voices, DSP CPU, streaming CPU, memory.

### Import strategy
- Master/generate at **48 kHz**, 24-bit WAV.
- UI/very short transients: PCM where quality matters.
- Frequent noisy impacts/footsteps/gem debris: ADPCM is appropriate according to Unity guidance.
- Music/ambience: Vorbis/MP3; use Streaming for long loops/ambience, but remember each streaming instance has overhead (Unity documents roughly 200 KB even before audio data).
- Enable Load In Background where scene-start hitches appear; do not preload every vault’s content at once.

---

## 8. Accessibility and player comfort

Required settings:
- Master volume plus separate Music, Ambience, SFX, UI, and Machinery/Drones sliders. Speech is absent, so no speech slider is required unless voice/chat is added.
- Mono/downmix toggle.
- Reduced Audio Intensity mode: caps gem cascade density, lowers 2–5 kHz harshness, reduces rotor/vacuum persistence, and softens repetitive machine loops.
- Optional non-speech captions/visual cue labels for important events: `[rare gem]`, `[hatch opening]`, `[machine repaired]`, `[drone bag arriving]`.
- No essential information may be audio-only: pair rare gems, completion, machine state, drone delivery, and layer breakthroughs with visible animation/UI.
- Pause behavior: music lowpass/attenuate rather than hard mute; gameplay loops stop cleanly; resume without burst clicks.

Comfort rules:
- Avoid perpetual high-pitched rotor whine.
- Compress repetition, not just volume: high-rate actions aggregate into musical streams.
- Give players a machinery/drone slider because these are the most fatigue-prone continuous loops.

---

## 9. Source-clean production plan

### Preferred hierarchy
1. **Original procedural synthesis in Bloodshot/C#** — cleanest and most distinctive.
2. **Original in-house foley** — record glass beads, ceramic/plastic fragments, metal fasteners, fabric nets, hoses, small fans, latches, and containers; keep session/provenance records.
3. **CC0 libraries** — BigSoundBank/OpenGameArt/Freesound only after checking every asset page and preserving URL/license/author/hash in an asset manifest. CC0 permits commercial use without permission, but provenance warranties are limited.
4. **Sonniss GDC bundles** — royalty-free commercial use without attribution, unlimited projects; license prohibits AI/ML training use. Suitable for media production if terms are accepted.
5. **Bfxr/Bfxr2** — useful for prototyping; Bfxr explicitly says generated sounds may be used commercially or otherwise. Use as inspiration/placeholder, not final high-fidelity sound.
6. **Avoid** BBC Sound Effects unless separately commercially licensed; its free use is non-commercial/personal/educational/research.
7. **Never rip** the Steam trailer, YouTube longplay, the original game’s files, or recognizable stock effects/music.

### Provenance manifest fields
`asset_id, file, generator/tool, source_url, author, license, license_url, date_acquired, hash, modifications, credits_text, bloodshot_seed/commit, approval_status`.

---

## 10. Implementation architecture

### Runtime systems
- `AudioManager`: central routing, pooling, voice budget, settings, mixer control.
- `AudioEventDefinition` ScriptableObject: resource (clip/Audio Random Container), mixer group, priority, cooldown, max instances, randomization, spatial settings.
- `AudioEvent` payloads: position, velocity, gem type, count/value, tool tier, machine zone, player-local vs remote-coop.
- `PooledAudioSource`: supports ARC, one-shots, loops, distance settings, occlusion component.
- `GemAudioAggregator`: converts raw gem events into individual/cluster/stream modes.
- `AdaptiveMusicSystem`: stem scheduler using dspTime/PlayScheduled, bar-quantized layer transitions, completion breaks.
- `AmbienceDirector`: depth-based loop crossfades, random one-shot emitter timing, hatch state.
- `AudioOcclusion`: selective raycast lowpass/attenuation for important loops.
- `AudioSettingsMenu`: volume sliders, mono, reduced intensity, captions toggle.
- `AudioDebugOverlay`: voices, event rates, clipping, CPU, memory, top emitters, missing event warnings.

### Co-op
- Local player tool sounds slightly drier/more forward.
- Remote player tools spatialized and attenuated; optionally slight timbral offset per player.
- Shared wallet/selling rewards play as local UI for the seller and softer spatial/world confirmation for others.
- Never multiply identical collection cascades by four players at full gain; use a shared voice budget.

---

## 11. Implementation backlog, priority ordered

1. **Audio foundations:** create mixer hierarchy, snapshots, exposed parameters, volume settings save/load, pooled source system, AudioEventDefinition schema, provenance manifest.
2. **Gem audio prototype:** implement modal/granular gem synthesis or generate variants offline; validate satisfying scoop at 1x, 10x, and 100x collection rates.
3. **Core feedback:** hands, bucket, suitcase, gem vac, backpack vac; bag full/empty; sell/fence loop.
4. **Adaptive music MVP:** one original 8-bar loop with five stems; bar-quantized layer mixing; pause/menu snapshots.
5. **Ambience MVP:** lobby/vault/strongroom/hoard loop layers with depth crossfades and hatch occlusion.
6. **Completion language:** first sale, layer discovery, tool unlock, vault completion/hatch/final completion stingers with dramatic silence.
7. **Advanced tools:** cargo net, net launcher, tube lance, laser pointer/drone swarm, phantoms.
8. **Machines:** tube ports, intake bells, floor chutes, floor fences/cargo lift/teleport; implement clustered emitters.
9. **FACETS/geodes/rare gems:** cutting board, geode crack, rare gem case interactions.
10. **Co-op pass:** remote-player spatialization, voice budget sharing, sale/completion notification behavior.
11. **Bloodshot pipeline:** pin commit; deterministic generation scripts; 48 kHz/24-bit WAV bounce; loop seam and loudness QA in CI/build tooling.
12. **Accessibility pass:** sliders, mono, captions/visual equivalents, reduced intensity mode.
13. **Optimization pass:** import settings per category, voice caps, distant emitter culling, ARC pools, streaming/decompression decisions, Audio Profiler capture.
14. **Mix pass:** measure gameplay captures at early/mid/late states; tune LUFS/true peak; verify mono, small speakers, headphones, and muted playability.
15. **QA regression:** automated event audit (no missing definitions), stress test max machines/drones/co-op, 30-minute soak, loop seam clicks, pause/resume, scene transitions, save/load persistence.

### Acceptance criteria
- Every player action produces audible feedback within one frame/50 ms of visible cause.
- No one voice per gem at automation scale; audio remains stable at maximum machine/drone counts.
- No audible loop seams, clicks, or abrupt machine stops.
- Music transitions happen on musical boundaries except intentional completion silence.
- Rare/completion events remain understandable with music muted and with all sound muted (visual equivalents).
- Final PC capture lands near loudness target without clipping; mono does not lose essential cues.

---

## 12. Key risks
- Unity 7 beta instability or undocumented audio regressions; use stable Unity audio APIs and validate early.
- Bloodshot 0.1.x breaking changes and platform setup complexity; pin commit and containerize.
- Steam Audio compatibility with Unity 7 is uncertain; keep native reverb/raycast fallback.
- Over-bright high-frequency gem noise causes fatigue in long sessions.
- Voice explosion from millions of gems/drones/machines if aggregation is not designed first.
- License/provenance errors, especially user-uploaded CC0 material or unclear generated-output terms.
- Excessively literal copying of reference music/SFX or use of YouTube/trailer audio would violate the clean-room requirement.
- Adaptive stems can consume memory/CPU if every long stem is streamed or decompressed without a loading plan.
