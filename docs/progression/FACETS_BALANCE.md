# FACETS balance pass

Scope: the playable-core board (`PlayableCore/FacetCatalog.cs`). Stone budgets, facet ids and facet counts are unchanged.

## Method

`ProgressionPacingSimulator` (EditMode tests) plays a full run through the real `GameSimulation` at 60 ticks per second. Its player always uses the best owned tool for the exposed gem, makes a 10 s fence trip when the bag is full, buys a tool as soon as it can, and buys a bag when it costs at most half the wallet or no tool is left to save for. It never misses a click. The default policy cuts the cheapest unlocked facet first; other policies put one effect kind or one stone first.

The 10 s trip and the perfect player are assumptions. Use the results to compare versions, not to predict real play time.

## Before and after

Default policy unless stated.

| Metric | Before | After |
|---|---:|---:|
| Carats earned by the end of Vault / Strongroom / Hoard | 263 / 965 / 3,108 | 263 / 561 / 886 |
| Carats with nothing left to buy | 2,308 | 86 |
| All 416 cuts owned after | 12.0M gems | 87.0M gems |
| Vault / Strongroom / Hoard clear time (min) | 97 / 65 / 260 | 92 / 64 / 250 |
| Full run (min); 1,097 with no cuts | 422 | 406 |
| Cuts that do nothing even when their stone is bought first | 29 (52 ct) | 0 |
| Gems dug with the Tube Lance | 0 | 977,811 |
| Fastest to slowest effect-first policy (min) | 420–429 | 403–418 |
| Full-run take | $1.315T | $1.463T |

| Full-board modifier | Before | After |
|---|---:|---:|
| All-tool output | +133.5% | +156.5% |
| Output and recharge combined, excluding the Lance | x2.85–3.57 | x2.75–3.86 |
| Tube Lance output | x3.06 | x6.99 |
| Bag capacity | 268% | 268% |
| Gem value, by gem | 156–174% | 176–188% |
| Carat rate | +53% | +53% |

## Changes

1. **Carat interval.** The next carat cost `100 + 35n` gems everywhere, where `n` is lifetime carats. The growth is now 35 in the Vault, 120 in the Strongroom and 650 in the Hoard. The rising rates follow the per-chamber intervals in ECONOMY_PROGRESSION.md section 3.5, but the numbers are fitted to the 800 ct board cost.
2. **Tube Lance.** Even fully cut, it was slower than the Net Launcher on every gem. Its cuts now take it to 4,571 gems/s with the Strongroom board complete, close to the 4,600 gems/s upgraded rate in the reference. It becomes the best tool for alexandrite.
3. **Hands, Bucket and Suitcase.** Later ranks came after the tool was outgrown. They now add 1% output to all tools.
4. **Vault and Strongroom gem buyers.** Ranks III and IV usually came after that gem was sold out. They now add 1% value to all gems. The full-run take moves into the $1.45T–$1.73T range seen in the reference.

## Left alone

- **All-tool output** is the strongest kind: without it a run takes 670 min instead of 406. It is spread over many small cuts, and buying it first does not beat the other orders.
- **Bag capacity** saves about 24 min. Prices save about 3 to 4 min per kind and mainly raise the take.
- **Hoard length.** The research target is 65–85 min with the drone swarm, which the slice does not have. Cuts alone should not close that gap.
- **Uncut Tube Lance.** At 700 gems/s it is still a downgrade when bought, and it must be bought to reach the Laser Pointer.
- **The separate Progression lane** (`FacetProgressionTracker`) still uses `100 + 35n`.
