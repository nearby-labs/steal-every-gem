# Reference Audit — Gem-Heist Recreation

This document distills publicly observable facts about the reference game, `I Found A Vault Full Of Gems So Now I'm Stealing Every Single One` (Steam app `5601470`), plus the linked 100% playthrough video at <https://www.youtube.com/watch?v=Z7eKZv9WO68>. It is a mechanics and experience reference only. We must not copy copyrighted art, video, audio, logos, text, or assets verbatim.

## Core fantasy and identity

You are a masked thief alone inside an impossible underground vault complex. There are no guards, alarms, combat, or time pressure. The pleasure is the tactile fantasy of stripping an absurdly large treasure hoard down to the last gem while your tools escalate from bare hands to industrial machinery and autonomous drone swarms.

One-sentence identity for our recreation:

> A tactile first-person incremental heist where you personally excavate, vacuum, net, and automate the theft of every gemstone in three increasingly impossible vaults.

## Confirmed structure

- Three vertically stacked treasure chambers:
  1. **The Vault** — 1,000,000 gems.
  2. **The Strongroom** — 10,000,000 gems.
  3. **The Hoard** — 100,000,000 gems.
- Emptying a chamber opens a hatch in its floor; a rope/drop leads to the next chamber.
- Fifteen gem varieties are arranged in five-value layers per chamber, worth more as depth increases:
  - Vault: sapphire through diamond.
  - Strongroom: topaz through alexandrite.
  - Hoard: peridot through red diamond.
- Layers rise and fall in rich lodes rather than remaining perfectly flat.
- Gems are fenced for money at a large red mechanical **Fence** machine in the lobby/upper floor.
- The black market sells carry tools, automation, and machine upgrades.
- No fail state; progress is completionist and speedrun-oriented.
- Online co-op supports up to four thieves with one shared wallet and individual bags.
- Mouse/keyboard and controller are supported.

## Confirmed tools and escalation order

Nine carried tools, each taking more gems than the previous tier:

1. Bare hands
2. Bucket
3. Suitcase
4. Gem vac
5. Backpack vac
6. Cargo net
7. Net launcher
8. Tube lance
9. Laser pointer / drone-swarm designator

Observed trailer/playthrough behavior:

- Hands collect a few gems per interaction.
- Bucket visibly scoops a small volume.
- Vac tools draw a visible stream/arc of gems toward the nozzle.
- Cargo net is thrown across the pit and dragged back full.
- Tube lance appears as a long industrial tube/nozzle with high-volume extraction.
- Laser pointer paints a target and dispatches tiny drones that strip gems from the marked region.
- The player wears black gloves; the active tool is visible in first person.

## Confirmed machines and automation

- **Tube ports** shoot a filled bag directly to the fence.
- **Sixteen intake bells** hang above the strongroom and are managed at a switchboard.
- **Sixty-four floor chutes** sit beneath the hoard and are opened in rows at a sluice board.
- **Six drones** can fly bags to the fence.
- **Six phantoms** copy the tool currently in the player's hands.
- **Four floor fences** and a **cargo lift** must be repaired while descending.
- Free teleport buttons around every pit return the player to the top.

## Confirmed progression systems

- **Loot bags:** 44 total bag/capacity upgrades.
- **FACETS light board:** twenty gemstones, re-cut facet by facet using carats recovered from stolen gems so they cannot be traced.
- **Rare gems:** nine rare gems embedded in the vault fill; each has its own bonus and a display case slot.
- **Geodes:** embedded in strongroom fill; cracked open for carats.
- **Hand tricks:** work with every tool, including Magpie, Sticky Fingers, and The Knack.
- **Quests/objectives:** early examples include filling the bag, selling at the fence, buying a bigger bag, opening the facets board, and cutting a facet.
- **Leaderboards:** solo and co-op, global/friends, per vault and whole run.
- **Achievements:** 38 in the reference.

## Reference achievement list

Use these as design equivalents, not exact text/assets:

1. Fence first gems.
2. Reach emerald layer.
3. Reach amethyst layer.
4. Reach ruby layer.
5. Reach diamond layer.
6. Buy bucket.
7. Buy suitcase.
8. Buy gem vac.
9. Buy backpack vac.
10. Buy cargo net.
11. Cut first facet.
12. Fully cut one stone.
13. Fully cut all ten stones (reference text says ten despite twenty gemstones elsewhere; investigate/choose coherent adaptation).
14. Grab a golden fistful.
15. Snatch a gem with Magpie.
16. Steal first rare gem.
17. Collect all nine rare gems.
18. Deploy every phantom and drone.
19. Repair four floor fences and lift.
20. Earn one million dollars from stolen gems.
21. Empty the vault.
22. Empty the vault within 75 minutes.
23. Drop into strongroom.
24. Buy net launcher.
25. Buy tube lance.
26. Hang every intake bell.
27. Crack one geode.
28. Crack 100 geodes.
29. Empty the strongroom.
30. Drop into the hoard.
31. Buy laser pointer.
32. Buy Swarm IV.
33. Open every chute row.
34. Empty the hoard.
35. Complete the whole heist in one run.
36–38. Additional late/coop achievements; one is `Four Thieves` and is rare. Research agents should fill exact remaining names if public sources provide them.

## Observed visual language

Source: ten Steam screenshots and the 30-second Steam gameplay trailer, analyzed frame by frame.

- Art direction is clean, saturated, toy-like 3D with hard-edged low/mid-poly geometry and dramatic scale contrast.
- Vault architecture: circular/elliptical pit inside a dark green-blue tiled metal shell, gold/brass rails, black support mesh, hanging chains, industrial lamps, banners, checkered black-and-white lobby floor, red/gold art-deco carpet and trim.
- The pit surface is a dense granular carpet of chunky faceted gems. Individual gems read as large colorful crystalline nuggets rather than small particles.
- Chamber colors are instantly readable:
  - sapphire layer: saturated blue with occasional green lodes.
  - emerald layer: vivid green.
  - amethyst: purple.
  - ruby: red/pink.
  - diamond/white: bright white/silver.
  - strongroom/hoard introduce teal, orange/gold, and richer mixed seams.
- Gems form visible lodes, veins, pits, mounds, and excavation craters rather than a flat uniform surface.
- HUD is minimal: money and carats top-left, contextual center prompt, tool name bottom-center, bag capacity bottom-center/right, compact square hotbar bottom-left.
- Shop UI is diegetic: a black-market wall display with large item plaques, gold frames, prices, small descriptive text, and click/buy prompts.
- The fence is a physical red machine with a weighing/counting display and visible gems moving through it.
- The FACETS board is a physical wall-mounted lightboard with gem icons, small counters, and gold trim.
- Multiplayer thieves are simple masked humanoid figures in bright solid colors.

## Moment-to-moment feel requirements

- Every scoop/vacuum pulse must produce immediate visual extraction, audio variation, counter movement, and bag feedback.
- Gems should arc, tumble, clatter, sparkle, and disappear into the tool/bag with weight.
- Big machines should transform the scale of collection rather than merely increasing a number.
- Reaching a new layer must feel like uncovering a new biome: color shift, musical change, achievement, camera/fov/impact feedback, and visible lodes.
- Emptying a chamber must be a signature event: final counter rollover, silence/beat, hatch opening, descent reveal.
- The player should always have a next visible objective within seconds.

## Legal/originality constraints

- Do not copy Steam screenshots, trailer footage, title artwork, audio, models, UI bitmaps, exact logos, or store text.
- Do not use the video or screenshots as shipped assets.
- Rebuild mechanics and atmosphere with original procedural geometry, shaders, music, foley, typography, and cinematics.
- Names of generic gems/tools/mechanics may be used where functional/descriptive, but original presentation and text should be distinct.
