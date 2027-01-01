# Target Mechanics Matrix

Distilled from the Steam page, official screenshots, official trailer, and four official Steam gameplay loops stored locally outside this repository. This is a reconstruction specification, not a mandate to copy assets or presentation verbatim.

## Hard progression facts

- Three vertically stacked chambers, each ten times larger than the last:
  1. **The Vault** — 1,000,000 gems.
  2. **The Strongroom** — 10,000,000 gems.
  3. **The Hoard** — 100,000,000 gems.
- Fencing the final gem in a chamber rolls the stolen counter to the chamber total and opens a floor hatch/rope descent to the next chamber.
- Full clear is 111,000,000 gems.
- Speed target: clearing the first vault inside **75 minutes** earns `Clean Getaway`.
- Solo and online co-op for up to four thieves: one shared vault/wallet, one bag per thief.
- No guards, alarms, combat, or timed fail state. The pressure is scale, logistics, routing, and upgrade optimization.

## Gem layers and values

| Chamber | Gem progression | Visual shape/language from references |
| --- | --- | --- |
| Vault | sapphire → emerald → amethyst → ruby → diamond | sapphire is dense small blue oval/faceted fill; emerald appears as larger green rectangular cuts; amethyst purple; ruby red; diamond white |
| Strongroom | topaz → ... → alexandrite | topaz is orange rectangular chunky fill; later colors include blue/cyan exposures |
| Hoard | peridot → ... → red diamond | peridot is dense green granular fill with rich red/pink lodes rising and falling through it |

Confirmed ledger examples:

- Early ledger: `SAPPHIRE 72 × $10 = $720` → sapphire base value is $10.
- Late ledger: `RUBY 494 × $150.15 = $74,174` and `DIAMOND 46,912 × $241.31 = $11.32M` → final sale values are fractional, implying facet/upgrade multipliers rather than fixed integer prices.

Layer wall signs appear inside the pit and track per-layer completion percentages.

## Player-facing opening numbers

Confirmed from official screenshots/footage:

- New run: `$0`, `0 ct`, bag `0/30`.
- Early hand collection clip: bag capacities around `150`; exact initial upgrade path must be tuned.
- Mid/late capacities seen: `6,358`, `29,137`, `52,675`, and `314,887`.
- HUD always foregrounds money, carats, current bag/capacity, collection deltas, selected tool, drone state, and interaction verb.

## Tools

Nine carried tools, escalating in collection rate and physical fantasy:

| Tool | Confirmed behavior/presentation |
| --- | --- |
| Bare hands | `CLICK GRAB`; one/few gems at a time; can trigger `GOLDEN FISTFUL +18`; starting capacity 30 |
| Bucket | dual black/brass buckets visible in first person; scoop loose fill |
| Suitcase | carried container/tool tier after bucket |
| Gem vac | handheld vacuum/scoop tier |
| Backpack vac | larger vacuum tier |
| Cargo net | physical woven net; `CLICK THROW`; thrown across the pit and dragged back full; bag/net status interacts with drone pickup |
| Net launcher | long green/brass launcher; `CLICK FIRE`; official tooltip: `Dig 1,168 → 1,811 gems a second`; confirmed price `$160M` |
| Tube lance | long brass lance with black hose; `HOLD SUCK`; continuous high-rate extraction with transparent suction cone and tube-port fantasy; confirmed price `$680M` |
| Laser pointer | black/gold pointer; red beam; `HOLD POINT`; designates a target for a swarm of tiny drones |

The bottom hotbar uses compact black square pictograms, white when selected. There are no dead slots: locked tools simply are not present until acquired.

## Loot bags and carrying logistics

- Forty-four loot bags are a separate upgrade track from tools.
- Confirmed black-market bag names/labels include `Belt Pouch`, `Satchel`, and `Vault Sack`.
- Bag capacity is central: every collection trip ends at the fence unless tube ports/drones automate delivery.
- The bag meter is segmented by gem color/type, turning inventory composition into readable information.
- Drones can fly a full bag/net back: statuses include `DRONE READY`, `DRONE ON ITS WAY`.

## Money, fencing, and the ledger

- The fence is a red/brass art-deco cash register in the lobby.
- Gems physically arc/spill into it while fencing.
- The mechanical `GEMS STOLEN` counter visibly rolls upward.
- Ledger lines show gem type, count, unit sale price, and subtotal; a final `FENCED` total appears below.
- Money formatting uses compact suffixes (`$42.87M`, `$72.95B`).
- Colored indicator lamps above the fence correspond to layer/gem progression.

## Carats and FACETS

- Carats are a second currency displayed as `N ct`.
- Geodes can crack open for `+1 ct` with a gold burst.
- FACETS lightboard confirms:
  - `4 CARATS TO SPEND`
  - `NEXT CARAT IN 2,257 GEMS`
- First board has exactly ten upgrade stones:
  1. Hands — heart red stone
  2. Bucket — orange cushion/square stone
  3. Suitcase — blue teardrop stone
  4. Gem Vac — cyan oval stone
  5. Backpack Vac — purple marquise stone
  6. Cargo Net — green square stone
  7. Phantoms — pink triangular stone
  8. Bag — blue round stone
  9. Fence — green emerald-cut stone
  10. Drones — blue/grey rectangular stone
- Numbers beside stones seen in official capture include Hands 14, Bucket 4, Suitcase 6, Gem Vac 10, Backpack Vac 11, Cargo Net 11, Phantoms 5, Bag 13, Fence 14, Drones 12.
- Locked/unpurchased systems show a `BLACK MARKET` overlay; stones gain visible cuts/facets as carats are invested.
- Store copy says twenty gemstones across FACETS light boards; the first board visibly contains ten, so implement two boards of ten. Achievement copy still says `all ten stones`, suggesting either the achievement text is stale or only one board is required for that achievement; preserve this ambiguity in tuning until further evidence.

## Black market

- Brass/green wall-mounted shop with physical objects hanging on hooks.
- UI supports categories; `BAGS` is a visible tab.
- Tooltip format example: item name, short capability line (`Dig 1,168 → 1,811 gems a second`), price, `CLICK BUY`.
- Confirmed late prices: Net Launcher `$160M`, Tube Lance `$680M`.
- Early price row partly legible from official loop: Bucket roughly `$4K`, Suitcase roughly `$12K`, Gem Vac roughly `$150K`, Backpack Vac roughly `$1.5M`, Cargo Net roughly `$10M`; treat these as approximate until more evidence.
- Black market sells both carried tools and logistical/machine upgrades.

## Machines and automation

- Tube ports: brass/clear pneumatic pipes along pit walls; signage reads `TUBE PORT`; extraction fantasy is gems being sucked/shot away rather than manually carried.
- Strongroom: sixteen giant brass intake bells suspended on chains over the fill. Bells vary in size/readiness and are managed from a switchboard.
- Hoard: sixty-four floor chutes, opened row by row at a sluice board.
- Six drones fly collection containers back to the fence.
- Six phantoms copy the tool in your hands. They appear as small masked thief figures in colored suits with white cartoon eyes and name tags (examples: Teo, Mags, June).
- Four floor fences and a cargo lift are broken on the way down and can be repaired, enabling local fencing/logistics deeper in the shaft.
- Free teleport buttons around every pit return thieves to the top.

## Rare gems and geodes

- Nine rare gems hide in the vault fill; each has a unique bonus and a display place in the case.
- Geodes appear as dark rock bowls/clusters filled with teal crystals in strongroom fill.
- Cracking a geode produces a celebratory gold burst and at least `+1 ct`.
- Achievement targets include first geode and 100 geodes.

## Feedback and game feel invariants

- Every interaction verb is explicit and diegetic-adjacent: `CLICK GRAB`, `CLICK THROW`, `CLICK FIRE`, `HOLD SUCK`, `HOLD POINT`, `CLICK BUY`.
- Collection produces immediate numeric reinforcement (`+25 GEMS`, `GOLDEN FISTFUL +18`, `+22,123 GEMS`).
- Continuous extraction builds a visible `MOMENTUM +N%` bonus meter.
- Gems should feel like dense physical matter: moving sheets, cascading fragments, holes exposing deeper colors, and visible extraction paths.
- The game’s power fantasy is not combat; it is watching manual labor become industrial automation.

## Environment and art direction

- Lobby/pit rim: black-and-white checkerboard floor, deep red carpet with gold art-deco compass/star geometry.
- Walls: dark green tiles with thin brass grid lines, black support mesh, brass rails, hanging lamps.
- Ceiling: dark coffers/grid, sparse warm pendant lights.
- Banners: vertical heraldic gem banners in purple/red/green/gold.
- Vault initial vista: bright skylight/vertical light shaft at far end over a blue gem field.
- Strongroom: orange fill, brass bells, chains, tube pipes.
- Hoard: immense circular/elliptical green pit with red lodes and upper balcony.
- Characters: small masked thieves in saturated monochrome suits, black masks, large white eyes.

## UI evidence

- Leaderboard overlay: `GLOBAL`/`FRIENDS`, rows with rank/player/crew/time; board filters `THE VAULT`, `THE STRONGROOM`, `THE HOARD`, `ALL THREE`; mode filters `SOLO`/`CO-OP`.
- Interface is minimal in gameplay and uses large high-contrast uppercase type in black translucent panels.
- Officially supports mouse/keyboard and controller, save anytime, no timed inputs, and 31 interface languages.

## Achievement-derived system checklist

All 38 achievements have been extracted to local reference evidence. They validate these required systems:

- first fencing; reaching emerald/amethyst/ruby/diamond layers
- buying bucket/suitcase/gem vac/backpack vac/cargo net/net launcher/tube lance/laser pointer
- first facet, one completed stone, every facet achievement
- golden fistful and Magpie hand trick
- first/all nine rare gems
- all phantoms and drones active
- repairing four floor fences plus lift
- earning $1M
- clearing vault/strongroom/hoard/full run
- 75-minute vault speedrun
- hanging all bells, cracking 1/100 geodes, opening every chute row
- co-op clear, full crew of four, co-op full run
