# Target Mechanics Matrix

Distilled from the Steam page, official screenshots, official trailer, and four official Steam gameplay loops stored locally outside this repository. This is a reconstruction specification, not a mandate to copy assets or presentation verbatim.

## Hard progression facts

- Three vertically stacked chambers, each ten times larger than the last:
  1. **The Vault** — 1,000,000 gems.
  2. **The Strongroom** — 10,000,000 gems.
  3. **The Hoard** — 100,000,000 gems.
- Fencing the final gem in a chamber rolls the stolen counter to the chamber total and opens a floor hatch/rope descent to the next chamber. Completion is ledger/fencing-based: extracting the last gem is not enough if it is still carried/loose.
- Full clear is 111,000,000 gems.
- Speed target: clearing the first vault inside **75 minutes** earns `Clean Getaway`.
- Solo and online co-op for up to four thieves: one shared vault/wallet, one bag per thief.
- No guards, alarms, combat, or timed fail state. The pressure is scale, logistics, routing, and upgrade optimization.

## Gem layers and values

| Chamber | Gem progression | Visual shape/language from references |
| --- | --- | --- |
| Vault | sapphire → emerald → amethyst → ruby → diamond | sapphire is dense small blue oval/faceted fill; emerald appears as larger green rectangular cuts; amethyst purple; ruby red; diamond white |
| Strongroom | topaz → aquamarine → garnet → tanzanite → alexandrite | topaz is orange rectangular chunky fill; aquamarine/cyan exposures follow; alexandrite is the deep high-value endpoint |
| Hoard | peridot → spinel → fire opal → black diamond → red diamond | peridot is dense green granular fill with rich red/pink lodes rising and falling through it |

Confirmed ledger examples:

- Early ledger: `SAPPHIRE 72 × $10 = $720` → sapphire base value is $10.
- Late ledger: `RUBY 494 × $150.15 = $74,174` and `DIAMOND 46,912 × $241.31 = $11.32M` → final sale values are fractional, implying facet/upgrade multipliers rather than fixed integer prices.

Current base-value model (`[V]` verified, `[I]` inferred):

| Chamber | Layer base values, $/gem |
| --- | --- |
| Vault | sapphire 10 `[V]`, emerald 19 `[V]`, amethyst 33 `[V]`, ruby 56 `[I]`, diamond 90 `[V]` |
| Strongroom | topaz 150 `[I]`, aquamarine 270 `[I]`, garnet 480 `[I]`, tanzanite 900 `[I]`, alexandrite 1,700 `[V anchor]` |
| Hoard | peridot 2,500 `[I]`, spinel 5,000 `[I]`, fire opal 9,000 `[I]`, black diamond 16,000 `[I]`, red diamond 27,000 `[V anchor]` |

This ladder is the first-pass recreation tuning model, not a claim that every middle value is exact reference data.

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
| Tube lance | long brass lance with black hose; `HOLD SUCK`; continuous high-rate extraction with transparent suction cone and tube-port fantasy; confirmed price `$680M`; observed rates about 700–770 gems/s unplugged and 3,900–4,600 gems/s plugged |
| Laser pointer | black/gold pointer; red beam; `HOLD POINT`; designates a target for a swarm of tiny drones; confirmed price `$1.9B` |

The bottom hotbar uses compact black square pictograms, white when selected. There are no dead slots: locked tools simply are not present until acquired.

## Loot bags and carrying logistics

- Forty-four loot bags are a separate upgrade track from tools.
- Confirmed black-market bag names/labels include `Belt Pouch`, `Satchel`, and `Vault Sack`.
- Verified/strongly evidenced bag anchors: starter capacity 30; Belt Pouch `$6K`, Satchel `$8K`, Harvester Sack `$18K`, Knapsack `$60K`, Daypack `$120K`, Swag Sack `$3M`, Haul Sack `$12M`, Duffel `$69M`, Diplomatic `$950M`, Sugar `$19B`, Corn `$56B`, Mill `$84B`; late capacities include Sugar 835,811, Corn 2,526,875, and Mill 4,665,000 before bonuses.
- `docs/research/ECONOMY_PROGRESSION.md` contains the current complete first-pass 44-entry ladder; entries not marked verified are recreation tuning, not reference facts.
- One observed upgraded capacity path is 30 → 80 → 280 → 500 → 850 → 1,500 → 7,600 → 14,000; because FACETS also increase capacity, treat this as a player path rather than fixed base capacities.
- Bag capacity is central: every collection trip ends at the fence unless tube ports/drones automate delivery.
- The bag meter is segmented by gem color/type, turning inventory composition into readable information.
- Drones ferry the player's bag contents to the fence; they are not general autonomous miners. Carry-share upgrade evidence includes 48% → 54% → 60% → 66% → 70% → 76% → 80%. Statuses include `DRONE READY`, `DRONE ON ITS WAY`.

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
- Store copy says twenty gemstones across FACETS light boards. Current best evidence indicates three board pages rather than two equal boards: vault board with ten stones, strongroom board with six stones (Launcher, Lance, Intakes, Squad, Geodes, Strongroom), and hoard board with four stones (Pointer, Swarm, Chutes, Counting House). End total is 416 facets. Achievement copy still says `all ten stones`, suggesting either the achievement text is stale or only one board is required for that achievement; preserve this ambiguity in achievement logic until further evidence.

## Black market

- Brass/green wall-mounted shop with physical objects hanging on hooks.
- UI supports categories; `BAGS` is a visible tab.
- Tooltip format example: item name, short capability line (`Dig 1,168 → 1,811 gems a second`), price, `CLICK BUY`.
- Confirmed/strongly evidenced tool prices: Bucket `$4,200`, Suitcase `$19,000`, Gem Vac `$190K`, Backpack Vac `$1M`, Cargo Net `$7M`, Net Launcher `$160M`, Tube Lance `$680M`, Laser Pointer `$1.9B`.
- Tooltip anchors include Bucket `Dig 7 → 23 gems a second`, Cargo Net `293 → 598`, Net Launcher `1,168 → 1,811`, Tube Lance `1,811 → 6,055`, Laser Pointer `8,337 → 11,200`.
- Phantom prices: `$260K / $650K / $1.6M / $120M / $500M / $540M`.
- First four bag-drone prices: `$1.3M / $4.4M / $8M / $14M`; final two are unresolved.
- Black market sells both carried tools and logistical/machine upgrades.

## Machines and automation

- Tube ports: brass/clear pneumatic pipes along pit walls; signage reads `TUBE PORT`; they accept a carried bag/batch locally and credit the normal central sale/counting economy without a lobby trip. Exact close-up evidence: `7,642 gems in, 0.3 s`, `+$1,666,211`, `E FENCE GEMS`. Tube Lance plug range starts around 42 m and improves through facets.
- Strongroom: sixteen giant brass intake bells suspended on chains over the fill. Bells vary in size/readiness and are managed from a switchboard. First bell `$9.6M`, base drain about 15 gems/s; a later bell quote is `$74M`.
- Hoard: sixty-four floor chutes, strongly inferred as 8 rows × 8 chutes at a sluice board. Chute rates are described as upgrading from 25 to 60 gems/s each. Row cost evidence includes `NEXT ROW $6.8B` and later `NEXT ROW $68B`.
- Six drones fly collection containers back to the fence.
- Six phantoms copy the tool in your hands. They appear as small masked thief figures in colored suits with white cartoon eyes and name tags (examples: Teo, Mags, June). Early phantom copy starts around 25% of the main tool and can improve toward 40%.
- Four floor fences and a cargo lift are broken on the way down and can be repaired, enabling local fencing/logistics deeper in the shaft. Repairs are staged: floor-fence repair evidence `$22K`, cargo-lift segment `$120K`, later lift part `$2.5M`.
- Bag Tube costs `$8.3B` and sends a full bag to the counting house.
- Free teleport buttons around every pit return thieves to the top.

## Rare gems and geodes

- Nine rare gems hide in the vault fill; each has a unique bonus and a display place in the case.
- Verified rare-gem bonus types include tool dig +15%, reach +1 m, gem value +10%, fencing speed +25%, phantom dig +25%, bag capacity +25%, drone carry +30%, gem value +50%, and gem value +25%. Cat's Eye is associated with tool reach; Black Opal is associated with phantom dig +25%. Other exact bonus-to-name mappings remain unresolved.
- Geodes appear as dark rock bowls/clusters filled with teal crystals in strongroom fill.
- Cracking a geode produces a celebratory gold burst and at least `+1 ct`; upgrade evidence shows yield can rise from 1 to 2 carats.
- Achievement targets include first geode and 100 geodes.

## Feedback and game feel invariants

- Every interaction verb is explicit and diegetic-adjacent: `CLICK GRAB`, `CLICK THROW`, `CLICK FIRE`, `HOLD SUCK`, `HOLD POINT`, `CLICK BUY`.
- Collection produces immediate numeric reinforcement (`+25 GEMS`, `GOLDEN FISTFUL +18`, `+22,123 GEMS`).
- Continuous extraction builds a visible `MOMENTUM +N%` bonus meter.
- Gems should feel like dense physical matter: moving sheets, cascading fragments, holes exposing deeper colors, and visible extraction paths.
- Extraction mastery is top-down/bench/slope routing, not degenerate vertical tunneling: upper layers block access until enough surface is opened, and cascades carry material downslope.
- Laser pointer/swarm uses a right-click/beacon-style marked area with finite range; players actively reposition and clear upper material so the swarm can reach richer lower layers.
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
