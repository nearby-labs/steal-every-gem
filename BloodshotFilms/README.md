# BloodshotFilms

Original offline cinematic sources for **Steal Every Gem**. These files are inputs to
[`anomalyco/bloodshot`](https://github.com/anomalyco/bloodshot), not Unity runtime code.
No copied game footage, screenshots, logos, audio, fonts, bitmaps, models, or store copy are used;
the current film is procedural vector geometry, typography, motion, and synthesized audio.

## Current spike

- `escalation/steal_every_gem_escalation.blood` — an 18-second, 1080p60 original cinematic:
  a lone thief escalates from bare hands through bucket, gem vac, cargo net, tube lance,
  and industrial automation across three impossible gem chambers.
- `escalation/validate_escalation.sh` — copies the source into a sibling Bloodshot checkout,
  checks source invariants, and runs verifier/strip/render/delivery-QA commands in the pinned Docker image.

## Required local layout

The game repo's existing Docker wrapper expects the two checkouts to be siblings:

```text
<repos-root>/
  steal-every-gem/
  bloodshot/
```

Clone Bloodshot if needed. The production pin is `v0.1.2` (`51d990d40acee1a1f05b49c5e3b9806cad23548a`):

```bash
cd <repos-root>
git clone --depth 1 --branch v0.1.2 https://github.com/anomalyco/bloodshot bloodshot
```

The validation utility accepts that production pin and the explicitly validated newer `dev` revision
`ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5`; it refuses other floating revisions so future upstream
movement cannot silently change the film toolchain.

## Exact build, copy, and validation commands

From the root of `steal-every-gem`:

```bash
# 1. Build the pinned Ubuntu 24.04 Bloodshot image once.
Tools/bloodshot_docker.sh build-image

# 2. Install Bloodshot's pinned Blood toolchain inside the sibling checkout once.
# For v0.1.2 this is Blood 0.0.23; the validated dev revision uses Blood 0.0.30.
Tools/bloodshot_docker.sh setup

# 3. Copy the owned source into Bloodshot and run the invariant checks plus verifier.
BloodshotFilms/escalation/validate_escalation.sh verify
```

A passing run ends with:

```text
CLEAN (1080 frames, 0 findings, ...)
```

The manual copy step performed by the validation script is exactly:

```bash
mkdir -p ../bloodshot/src/examples/studies
cp BloodshotFilms/escalation/steal_every_gem_escalation.blood \
  ../bloodshot/src/examples/studies/steal_every_gem_escalation.blood
```

## Inspecting and rendering

After `verify` reports `CLEAN`:

```bash
# Contact sheet for visual inspection.
BloodshotFilms/escalation/validate_escalation.sh strip

# 1080p60 MP4 with procedural audio.
BloodshotFilms/escalation/validate_escalation.sh render

# WCAG picture-flash/picture-health plus signal-level audio QA on that MP4.
BloodshotFilms/escalation/validate_escalation.sh qa
```

Outputs are written under `../bloodshot/target/escalation/`:

- `verify.log`
- `strip.png`
- `steal_every_gem_escalation.mp4`
- `qa.json`

Those outputs are local validation/render artifacts. Do not commit them to this repository or to
the upstream Bloodshot checkout.
