# Escalation cinematic spike

`steal_every_gem_escalation.blood` is the first original Bloodshot cinematic source for
**Steal Every Gem**. It is a deterministic 18-second 2D motion-cinematic written entirely in
Blood: every frame is generated from `t_ns`, with no external footage, images, audio samples,
models, logos, or copied reference assets.

## Creative premise

A lone thief begins beneath a mountain of light, takes the first stones by hand, then scales
through increasingly industrial extraction methods until the chamber itself becomes the machine.
The thief is intentionally an original angular silhouette with a cyan visor, not a reproduction
of any existing character or key art.

## Beat map

| Time | Act | Original visual/mechanical content |
| ---: | --- | --- |
| 0.0–3.0s | Vault | A vast brass-rimmed chamber of sapphire/emerald fill; the thief enters as a small silhouette. |
| 3.0–6.5s | Bare hands | A procedural glove closes on the bed, loose stones arc into a bag, and the counter begins at `+1 GEMS`. |
| 6.5–7.375s | Bucket | Hand-carried load becomes a swinging bucket. |
| 7.375–8.25s | Gem vac | Suction turns motion into a stream. |
| 8.25–9.125s | Cargo net | A woven diamond net throws a wider capture pattern. |
| 9.125–10.0s | Tube lance | A hand-held industrial lance opens a cyan extraction cone. |
| 10.0–13.5s | Automation | Sixteen intake bells, colored extraction streams, floor chutes, and six courier drones take over. |
| 13.5–16.0s | Descent | Three impossible chambers move past with ledger counts `1,000,000`, `10,000,000`, and `100,000,000`. |
| 16.0–18.0s | Title | Original crystalline mark and title card: `STEAL EVERY GEM / EVERY LAST ONE`. |

## Technical shape

- Duration: 18 seconds (`1080` frames at 60 fps)
- Canvas: `bloodshot.CanvasSpec.hd1080p60()`, deep color, 8 shutter samples
- Grade: `CinemaGrade.apple_dark()` with deterministic per-frame grain
- Picture: procedural polygons, gradients, lattice-generated gem beds, text-safe lower-third plates,
  and declared hard cuts in `Scene.cuts`
- Audio: synthesized cinematic impacts, harmonic ticks, anticipation riser, cascade ticks,
  lock hits, proof stamps, whoosh, and verify chime mastered through `Track.master_clean`
- Determinism: no wall clock, no unseeded randomness, no cross-frame state in `draw`

## Validation command

From the root of `steal-every-gem`, after preparing the sibling checkout and image as described in
`BloodshotFilms/README.md`:

```bash
BloodshotFilms/escalation/validate_escalation.sh verify
```

The utility checks these source invariants before invoking Bloodshot:

- stable namespace `bloodshot.steal_every_gem_escalation`
- explicit 18-second scene duration
- exact chamber ledger strings `1,000,000`, `10,000,000`, and `100,000,000`
- deterministic animated grain via `.with_grain_frame(..., 0)`
- procedural WAV mastering through `bloodshot.write_wav_i16`
- explicit hard-cut declarations

It then copies the source byte-for-byte into
`../bloodshot/src/examples/studies/steal_every_gem_escalation.blood` and requires the Bloodshot
verifier to print `CLEAN`. After `render`, `validate_escalation.sh qa` reruns the delivery QA gate
against `../bloodshot/target/escalation/steal_every_gem_escalation.mp4`.

## Local validation result on 2027-01-01

Performed in the pinned Ubuntu 24.04 Docker image (`gem-heist-bloodshot:u24`). The same unmodified
source compiled and verified cleanly against both production-pinned Bloodshot `v0.1.2`
(`51d990d40acee1a1f05b49c5e3b9806cad23548a`, Blood 0.0.23) and the newer validated `dev` revision
`ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5` (Blood 0.0.30):

```text
v0.1.2: CLEAN (1080 frames, 0 findings, 326 ms)
dev:    CLEAN (1080 frames, 0 findings, 248 ms)
```

Canonical `v0.1.2` render validation also completed:

- full 1080p60 MP4 render: 1080 frames in 18.000 seconds, H.264 video plus 48 kHz stereo AAC audio
- repeated 120-frame raw-frame hash runs: all 120 BGRA SHA-256 frame hashes matched exactly, and the two proof MP4s were byte-identical
- Bloodshot delivery QA: passed picture and audio checks, 0 flash violations, 0 clipped samples, 0 clicks
- decoded MP4 inspection: 1080/1080 video frames, mean volume `-25.1 dB`, max volume `-2.5 dB`
- embedded verifier audio QA: integrated loudness `-20.52 LUFS`, true peak `-2.60 dBTP`

A 12-frame contact sheet and targeted stills for the hand, vacuum, cargo-net, and tube-lance beats were
rendered and visually inspected before final render validation. No Unity playtesting was performed or
claimed; this spike is offline media only.
