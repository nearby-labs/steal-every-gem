# Economy and progression model — production brief

Status labels: **[V]** verified from Steam, video frames, or transcript; **[I]** inferred from incomplete evidence; **[D]** original design recommendation for the legally clean recreation.

## 1. Executive tuning thesis

Build the recreation around three nested economies:

1. **Count economy** — exactly 1,000,000 / 10,000,000 / 100,000,000 gems. This is the immutable progression clock and leaderboard currency. **[V]**
2. **Cash economy** — steeply escalating gem values finance tools, bags, machines, phantoms, drones, and swarm scaling. Cash should create meaningful choices but never become the real completion constraint after mid-hoard.
3. **Carat economy** — finite, deterministic carat income buys facet nodes. Carats are the build-crafting currency and should remain scarce until strongroom geodes.

The reference’s biggest economy problem is that late value growth outruns money sinks: once the tube lance and laser/swarm are online, cash stops mattering and bag upgrades become irrelevant. **[I, supported by transcript commentary]** The recreation should preserve the power fantasy but fix this by (a) making tube/drone throughput scale with bag capacity, (b) raising late swarm and machine sink costs, and (c) keeping autonomous extraction below directed play.

Recommended first-run pacing: **vault 45–55 min, strongroom +30–40 min, hoard +65–85 min, total 150–170 min**. Optimized solo target: **35–45 / 20–25 / 40–50 / 95–115 min**. These targets are close to observed reference pacing rather than the misleading edited video runtime. **[D]**

## 2. Verified reference benchmark

### Structure and feature inventory

- Three chambers contain exactly **1,000,000**, **10,000,000**, and **100,000,000** gems; emptying one opens a hatch downward. **[V]**
- Fifteen standard gem types, five per chamber:
  - Vault: sapphire, emerald, amethyst, ruby, diamond. **[V]**
  - Strongroom: topaz, aquamarine, garnet, tanzanite, alexandrite. **[V]**
  - Hoard: peridot, spinel, fire opal, black diamond, red diamond. **[V]**
- Nine hand-carried tools in order: bare hands, bucket, suitcase, gem vac, backpack vac, cargo net, net launcher, tube lance, laser pointer. **[V]**
- Six phantoms, six bag drones, tube ports, sixteen strongroom intake bells, sixty-four hoard floor chutes, strongroom geodes, and nine rare gems in the vault. **[V]**
- Online co-op supports up to four players: one vault, one wallet, each player with an individual bag. **[V]**
- End results track time inside, take, gems stolen, facets cut, rare gems, and solo/co-op leaderboards. **[V]**

### Observed completion pacing

| Run evidence | Vault | Strongroom | Hoard | Total in-game | Take | Facets |
|---|---:|---:|---:|---:|---:|---:|
| Odd Jobs George end screen | 54:51 | 40:38 | 1:17:40 | 2:53:46 | $1.45T | not shown in frame |
| FonFon end screen | not split in captured frame | — | — | 3:11:04 | $1.73T | 397/416 |
| completionist.me median | — | — | — | about 2h19m completion median | — | — |

Video timestamps are edited and must not be treated as real-time speedrun evidence. The end screens above are reliable. **[V]**

### Exact or strongly evidenced reference price/rate anchors

| System | Evidence |
|---|---|
| Tools | Bucket **$4,200**, tooltip `Dig 7 → 23 gems a second`; Suitcase **$19,000**; Gem Vac **$190K**; Backpack Vac **$1M**; Cargo Net **$7M**, tooltip `293 → 598`; Net Launcher **$160M**; Tube Lance **$680M**, tooltip initially `1,811 → 6,055`; Laser Pointer **$1.9B**, tooltip `8,337 → 11,200`. **[V]** |
| Tube Lance observed behavior | Plugged into tube port: about **3,900 gems/s**, upgraded to **4,600 gems/s**; unplugged about **700–770 gems/s**; plug range starts about **42 m** and improves through facets. **[V transcript]** |
| Phantoms | Prices **$260K / $650K / $1.6M / $120M / $500M / $540M**. Early phantom copy starts at **25%** of the main tool and can improve to **40%**. **[V]** |
| Bag drones | First four prices **$1.3M / $4.4M / $8M / $14M**. Fifth/sixth prices unresolved. **[V/I]** |
| Cargo lift | Repair cost **$120,000**; “vault floor to the lobby, 17 m, no stairs.” **[V]** |
| Strongroom intake bells | First bell **$9.6M**, base drain **15 gems/s**; a later bell quoted at **$74M**. **[V]** |
| Hoard chutes | Upgrades described as raising each chute from **25 to 60 gems/s**. **[V transcript]** |
| Swarm | Per-drone extraction quoted around **361/s initially and 410/s after upgrades**; count progression reaches **256 drones**; Swarm II/III/IV visually shown at **$15B / $30B / $60B**. **[V]** |
| Bag Tube | **$8.3B**; full bag sends itself to the counting house. **[V]** |
| Bags | Starter capacity **30**. Verified prices include Belt Pouch **$6K**, Satchel **$8K**, Harvester Sack **$18K**, Knapsack **$60K**, Daypack **$120K**, Swag Sack **$3M**, Haul Sack **$12M**, Duffel **$69M**, Diplomatic **$950M**, Sugar **$19B**, Corn **$56B**, Mill **$84B**. Exact late tooltips include Sugar **719,187→835,811**, Corn **2,138,125→2,526,875**, Mill **3,887,500→4,665,000**. Final displayed capacity examples **5.52M–6.42M** after bonuses. **[V]** |
| Gem values | Sapphire **$10**, emerald **$19**, amethyst **$33**, diamond **$90**; alexandrite can rise **1,700→2,200**; red diamond quoted **$27,000** then **$33,000**. Sapphire facet example **$10→$11.50**. Ruby base unresolved. **[V/I]** |
| Facets | End total **416**. Vault board categories: Hands, Bucket, Suitcase, Gem Vac, Backpack Vac, Cargo Net, Phantoms, Bag, Fence, Drones. Strongroom: Launcher, Lance, Intakes, Squad, Geodes, Strongroom. Hoard: Pointer, Swarm, Chutes, Counting House. **[V]** |
| Facet cost examples | Fast Count 1 ct; Magpie/Bursting/Deep Bucket 2 ct; Golden Touch 3 ct; Wide Mesh/Wide Nets 7 ct; geode yield node 11 ct; capacity node 15 ct; red-diamond value capstone 38 ct. **[V]** |

## 3. Recommended recreation model

### 3.1 Gem distribution, value, and hardness

Use exact chamber totals, but do not make layers uniform. Recommended deterministic base layer shares are **30% / 25% / 20% / 15% / 10%**, with ±10% local lode noise normalized back to exact chamber totals. **[D]**

| Chamber | Layer order | Base value, $/gem | Count at recommended shares | Hardness tier |
|---|---|---:|---:|---:|
| Vault, 1M | sapphire / emerald / amethyst / ruby / diamond | **10 / 19 / 33 / 56 / 90** | 300K / 250K / 200K / 150K / 100K | 1 / 2 / 3 / 4 / 5 |
| Strongroom, 10M | topaz / aquamarine / garnet / tanzanite / alexandrite | **150 / 270 / 480 / 900 / 1,700** | 3.0M / 2.5M / 2.0M / 1.5M / 1.0M | 4 / 5 / 6 / 7 / 8 |
| Hoard, 100M | peridot / spinel / fire opal / black diamond / red diamond | **2,500 / 5,000 / 9,000 / 16,000 / 27,000** | 30M / 25M / 20M / 15M / 10M | 7 / 8 / 9 / 10 / 11 |

Only sapphire/emerald/amethyst/diamond and alexandrite/red-diamond anchors are verified; ruby and most middle values are inference. This ladder is nevertheless strongly plausible: it produces **$895.17B** base gross across all 111M gems; applying +45% gem-specific facets and +20% rare/global sale bonuses gives **$1.610T**, close to observed $1.45T–$1.73T end takes. **[I]**

Recommended price scaling: each gem type has three additive value facets of **+15% base value each** (maximum +45%). Rare/global sale bonuses are additive with one another and capped at **+20%**. Avoid multiplicative compounding beyond that. **[D]**

Hardness should never hard-block collection. Use efficiency `0.15 + 0.85 * min(1, toolPower / gemHardness)`. Tool power: hands 1, bucket 2, suitcase 3, gem vac 4, backpack vac 5, cargo net 6, net launcher 7, tube lance 8, laser 10. This makes deeper layers inefficient rather than impossible and preserves sequence breaking. **[D]**

### 3.2 Tool unlock ladder and throughput

| Tool | Cash price | Unlock target, casual solo | Base sustained gems/s | Role |
|---|---:|---:|---:|---|
| Bare hands | — | start | 3 | teaches grab/fence loop |
| Bucket | $4,200 **[V]** | 4–6 min | 15 | first scoop power spike |
| Suitcase | $19,000 **[V]** | 8–11 min | 42 | manual multi-scoop |
| Gem Vac | $190,000 **[V]** | 15–18 min | 105 | first hold-to-collect tool |
| Backpack Vac | $1M **[V]** | 21–25 min | 230 | sustained mobility |
| Cargo Net | $7M **[V]** | 29–34 min | 430 | area denial / pit clearing |
| Net Launcher | $160M **[V]** | strongroom +3–6 min | 1,450 | long-range area pull |
| Tube Lance | $680M **[V]** | strongroom +8–13 min | 750 unplugged / 3,900 plugged | first direct-to-counting-house tool |
| Laser Pointer | $1.9B **[V]** | hoard +2–4 min | 9,800 direct plus swarm direction | directs swarm, final power fantasy |

Base rates are **[D]** tuned from, but not identical to, reference tooltip ranges. Do not implement the tooltip range as pure random noise; treat it as context-sensitive minimum/maximum or current/maximum depending on upgrades. **[D]**

Momentum: continuous collection builds +0% to +40% tool rate over 8 seconds, decaying after 1.5 seconds idle. This rewards flow but should not multiply swarm or machines. **[D]**

Phantoms: each copy uses the equipped tool at **25% base efficiency**, improvable to **40%** through facets. Stagger their actions and cap total squad phantom contribution at **+165%** of the player’s unassisted rate to avoid exponential laser-swarm abuse. Reference prices remain the benchmark. **[D, with 25/40% verified]**

### 3.3 Forty-four-bag ladder

The reference advertises 44 loot bags, but only about 40 names are evidenced. The table below is therefore a complete recreation ladder, not a claim of exact reference names. `*` marks original filler names. Most prices/capacities are **[D]**; verified anchors are retained where known. Capacities are base values before rare/facet multipliers.

| # | Bag | Capacity | Price |
|---:|---|---:|---:|
| 0 | Lining Pockets | 30 | starter |
| 1 | Pouch | 80 | $800 |
| 2 | Belt Pouch | 150 | $6K **[V price]** |
| 3 | Satchel | 300 | $8K **[V price]** |
| 4 | Harvester Sack | 600 | $18K **[V price]** |
| 5 | Knapsack | 1,000 | $60K **[V price]** |
| 6 | Daypack | 1,700 | $120K **[V price]** |
| 7 | Rucksack | 2,800 | $220K |
| 8 | Trail Pack | 4,500 | $420K |
| 9 | Weekender* | 5,800 | $750K |
| 10 | Swag Sack | 7,000 | $3M **[V price]** |
| 11 | Cargo Sack | 13,000 | $5.5M |
| 12 | Haul Sack | 22,000 | $12M **[V price]** |
| 13 | Vault Sack | 33,000 | $20M **[I price]** |
| 14 | Duffel Bag | 54,000 | $69M **[V price]** |
| 15 | Holdall | 74,000 | $105M |
| 16 | Carpet Bag | 94,000 | $135M |
| 17 | Kit Bag | 118,000 | $160M **[V price]** |
| 18 | Gladstone Bag | 148,000 | $210M |
| 19 | Mail Sack | 170,000 | $270M |
| 20 | Saddle Bag | 195,000 | $340M |
| 21 | Sea Bag | 220,000 | $420M |
| 22 | Portmanteau | 245,000 | $570M |
| 23 | Bullion Bag | 275,000 | $720M **[I price]** |
| 24 | Diplomatic Bag | 320,000 | $950M **[V price]** |
| 25 | Bulk Bag | 360,000 | $1.5B |
| 26 | Coal Sack | 410,000 | $2.3B |
| 27 | Shipping Sack* | 470,000 | $3.4B |
| 28 | Tote | 535,000 | $5B |
| 29 | Flour Sack | 620,000 | $7.5B |
| 30 | Hoard Sack | 719,000 | $11B |
| 31 | Sugar Sack | 835,000 | $19B **[V price]** |
| 32 | Grain Sack | 960,000 | $25B |
| 33 | Coffee Sack | 1.10M | $32B |
| 34 | Wool Sack | 1.26M | $40B |
| 35 | Rice Sack | 1.44M | $45B |
| 36 | Salt Sack | 1.64M | $48B |
| 37 | Seed Sack | 2.138M | $50B |
| 38 | Corn Sack | 2.526M | $56B **[V price/capacity anchor]** |
| 39 | Malt Sack | 2.88M | $64B |
| 40 | Cotton Sack | 3.30M | $72B |
| 41 | Jute Sack* | 3.45M | $76B |
| 42 | Feed Sack | 3.8875M | $80B |
| 43 | Mill Sack | 4.665M | $84B **[V price/capacity anchor]** |

Critical fix: bag capacity must remain relevant after tube automation. Set drone payload, tube batch size, and Bag Tube cooldown scaling from current bag capacity. Example: a tube port accepts one bag-batch every 5 s, so larger bags directly increase cash throughput. **[D]**

### 3.4 Machines and logistics

| Machine/system | Recommended cost and tuning |
|---|---|
| Cargo lift | Keep **$120K** reference anchor; mandatory quality-of-life gate in early vault. **[V/D]** |
| Bag drones | Six personal drones. Recommended prices **$1.3M / $4.4M / $8M / $14M / $32M / $55M**; first four verified, last two inference/design. Each empty run carries 70% of bag base, upgradable to 110%; cooldown 12 s base, 5 s max. **[V/D]** |
| Phantoms | Keep reference prices **$260K / $650K / $1.6M / $120M / $500M / $540M**. Unlock first three in vault, latter three in strongroom. **[V/D]** |
| Tube ports | Four strongroom ports. First free as tutorial, others **$25M / $75M / $180M**. Lance plug range starts 42 m; facets increase to 55 m. **[D, 42m verified]** |
| Intake bells | Sixteen bells in 4×4 cells. Keep first at **$9.6M** and one mid-cell around **$74M** as anchors. Recommended row prices in millions: row 1 `9.6/12/15/19`, row 2 `24/30/38/48`, row 3 `60/74/92/115`, row 4 `145/180/225/280`; total about **$1.37B**. Row base rates **15/20/25/30 gems/s**, facet maximum 2×. **[V anchors/D curve]** |
| Bag Tube | Keep **$8.3B**. It auto-sends full bags but uses bag-batch logistics; it must not erase the value of capacity. **[V/D]** |
| Swarm | Laser includes Swarm I at 64 drones. Swarm II/III/IV add +64 each to 256. Reference prices **$15B/$30B/$60B** are too cheap for the recreation’s late cash curve; recommended **$25B/$60B/$140B**. Per-drone rate starts 361/s, max 410/s; theoretical maximum 104,960 gems/s when fully directed. **[V anchors/D pricing]** |
| Floor chutes | Sixty-four physical chutes, purchased in four batches of sixteen. Recommended batch costs **$4B/$8B/$15B/$28B**. Base 25 gems/s each, upgraded maximum 60; true autonomous maximum **3,840 gems/s**. **[V rates/D costs]** |

Design invariant: **unattended autonomous extraction should remain below 15% of fully attended extraction**. Swarm is not idle income; drones only excavate inside or near the player-painted laser zone and finish at most one queued zone after the player stops. **[D]**

### 3.5 Carats and FACETS

Use the reference’s **416 total facets** and the same chamber boards. Strongly inferred distribution: vault 240, strongroom 112, hoard 64. Fresh strongroom stones initially display 16 facets each, while hidden cuts can unlock later; black numeric labels are remaining unlockable cuts, not prices. **[I/V]**

Recommended natural carat pity intervals per chamber, where `n` is the number of natural carats already earned in that chamber:

- Vault: `35 + 300n` gems per next carat → about **82 natural carats** over 1M gems.
- Strongroom: `150 + 750n` → about **163** over 10M.
- Hoard: `400 + 2200n` → about **301** over 100M.

Total natural supply about **546 ct**. Carat-yield facets reduce interval growth additively, capped at **-35%**, raising potential natural supply to about **677 ct**. **[D, fitted to observed “next carat” magnitudes]**

Geodes: place exactly **100 geodes** in strongroom, 20 per layer. Base yield 1 ct; two yield cuts raise maximum to 3 ct. Maximum geode supply **300 ct**. Auto-crack uncollected geodes when their containing cell is fully emptied so completionists are not forced into pixel hunting. **[D; “crack 100 geodes” achievement verified]**

Recommended full-cut cost target: **800 ct exactly** across all 416 facets, distributed as vault **360**, strongroom **240**, hoard **200**. Stone-level budgets:

- Vault 24-facet stones: Hands 30, Bucket 32, Suitcase 34, Gem Vac 34, Backpack Vac 36, Cargo Net 38, Phantoms 34, Bag 36, Fence 56, Drones 30 = **360 ct**.
- Strongroom stones: Launcher 38, Lance 44, Intakes 28, Squad 26, Geodes 42, Strongroom 62 = **240 ct**.
- Hoard stones: Pointer 42, Swarm 48, Chutes 46, Counting House 64 = **200 ct**.

These are total stone budgets, not uniform node costs. Keep early utility cuts cheap (1–3 ct), make premium economy cuts expensive, and preserve a high-end red-diamond capstone around **38 ct**. **[D]**

### 3.6 Rare gems

Nine rare gems spawn only in the vault at deterministic but seed-randomized positions. Keep one display case slot each. Recommended fixed effects rather than random-effect rerolling:

| Rare gem | Recommended effect |
|---|---|
| Star Sapphire | +8% all sale value |
| Star Ruby | +6% all sale value, +10% ruby value |
| Royal Amethyst | +6% all sale value |
| Pink Diamond | +20% bag capacity |
| Moonstone | drones carry +20% and fly +10% faster |
| Cat’s Eye | carat interval growth -10% |
| Rainbow Diamond | +6% all sale value |
| Blue Diamond | +10% diamond-line values |
| Black Opal | phantoms have +15% uptime/effectiveness |

Cap total sale-value rare bonuses at +20%, capacity bonuses at +35%, and carat growth reduction at -35%. Reference transcripts observed varying percentages, so exact reference effects are unresolved. **[D/I]**

### 3.7 Throughput curves

Use separate rates rather than one aggregate “DPS” number:

```text
E_direct = toolRate * hardnessEfficiency * toolFacetMultiplier * momentum
E_assisted = sum(phantom contributions) + swarmDirectedRate
E_autonomous = sum(intake bells) + sum(floor chutes)
E_effective = min(E_direct + E_assisted + E_autonomous,
                  logisticsCapacity,
                  availableSurfaceRate)
```

Indicative solo rates after typical mid-tier facets, not theoretical maxima: **[D]**

| Stage | Direct active gems/s | Assisted/directed gems/s | True autonomous gems/s | Dominant limiter |
|---|---:|---:|---:|---|
| Hands | 3–5 | 0 | 0 | bag round trips |
| Bucket | 12–20 | 3–8 | 0 | bag round trips |
| Suitcase | 35–60 | 10–25 | 0 | fencing time |
| Gem Vac | 80–140 | 25–70 | 0 | bag capacity |
| Backpack Vac | 180–320 | 60–180 | 0 | drone cooldown |
| Cargo Net | 350–700 | 150–600 | 0 | surface access/travel |
| Net Launcher | 1.2K–2.5K | 400–1.5K | 60–240 | tube-port access |
| Tube Lance | 750 unplugged / 3.9K plugged | 1K–4K | 240–720 | plug coverage |
| Laser + Swarm I | 8K–12K | 20K–26K swarm | 1.6K chutes | painted surface |
| Laser + Swarm IV | 10K–15K | 80K–105K swarm | up to 3.84K chutes | remaining surface/layout |

Idle/offline rule: bells and chutes operate offline at **25% rate**, capped at **2 hours**, no carats or rare drops offline, and automation never consumes the final **5%** of a chamber. This preserves the “empty it yourself” fantasy while giving machines meaning. **[D]**

### 3.8 Co-op scaling

No exact reference scaling evidence was found. Recommended squad model: **[D]**

| Players | Effective extraction multiplier vs equal-skill solo | Expected clear-time ratio |
|---:|---:|---:|
| 1 | 1.00× | 1.00 |
| 2 | 1.70× | 0.62–0.68 |
| 3 | 2.30× | 0.48–0.55 |
| 4 | 2.80× | 0.40–0.46 |

Implementation rules:

- Keep gem counts fixed; never multiply chamber contents by player count.
- Shared wallet, separate bag contents, separate tool instances.
- First copy of a black-market tool is full price; additional squad copies cost **35%** of base. Bags are personal and full price.
- Phantom cap is squad-wide: maximum six active phantoms, not six per player.
- Drone logistics scale per player, but tube/chute/bell machine rates are world-fixed.
- Rare gems are world-unique; first extractor claims for the squad and the squad votes/assigns case bonus instantly.
- Leaderboards are segmented by player count and completion category.

### 3.9 Milestones, speedrun targets, and acceptance tests

| Milestone | Casual target | Optimized target | Acceptance signal |
|---|---:|---:|---|
| First emerald exposure | 3–5 min | 1.5–2.5 min | player understands layered value |
| Bucket purchase | 4–6 min | 2.5–4 min | no early cash dead zone |
| Suitcase purchase | 8–11 min | 5–7 min | scoop loop feels 2–3× better |
| Gem Vac purchase | 15–18 min | 10–13 min | manual travel still matters |
| Cargo lift repaired | 16–22 min | 10–14 min | vertical loop opens |
| Backpack Vac purchase | 21–25 min | 14–18 min | sustained vacuum fantasy |
| First drone | 27–32 min | 19–23 min | bag interruption drops sharply |
| Cargo Net purchase | 29–34 min | 21–26 min | area-clearing power spike |
| Vault clear | 45–55 min | 35–45 min | hatch payoff |
| Net Launcher | strongroom +3–6 min | +2–4 min | immediate new-tool use |
| Tube Lance | strongroom +8–13 min | +5–8 min | logistics paradigm shift |
| Strongroom clear | +30–40 min | +20–25 min | most geodes found naturally |
| Laser Pointer | hoard +2–4 min | +1–2 min | swarm onboarding |
| Bag Tube | hoard +6–10 min | +3–5 min | logistics automation payoff |
| Swarm IV | hoard +25–40 min | +15–25 min | late money sink, not instant |
| Hoard clear | +65–85 min | +40–50 min | final statistical cleanup remains active |
| Whole run | 150–170 min | 95–115 min | leaderboard spread remains meaningful |

Recommended leaderboard medal bands for solo whole-run completion: gold **<100 min**, silver **<130**, bronze **<170**. Vault-only achievement benchmark can remain **75 minutes**; a harder optional badge at **45 minutes** is appropriate for optimized play. **[D]**

## 4. Entity-count and performance model

Never create one persistent object per gem. Preserve exact counts statistically and materialize visuals deterministically. **[D]**

Required architecture:

1. **Canonical density grid**: vault `128×128×8` cells, strongroom `192×192×12`, hoard `256×256×16`. Store packed count/type/flags per cell; total canonical state under ~5 MB. Average hoard load is about 95 gems per cell.
2. **Deterministic materialization**: cell position plus world seed generates gem offsets, rotations, color variation, and rare/lode variations. No per-gem persistent transform is needed.
3. **Near-field instancing**: materialize at most **20K low-end / 40K high-end** individual gem instances inside interaction radius.
4. **Mid-field clusters**: one mesh/cluster visually represents 10–100 gems, but the exact represented count is encoded in metadata and decremented accurately.
5. **Far field**: heightfield/voxel surface shading only; no gem instances.
6. **Physics cap**: at most **300 live rigidbody gem/projectile parcels**. Collected gems convert immediately to inventory counts; never simulate the whole pile.
7. **Network replication**: replicate compressed chunk/cell deltas and aggregate counters, never per-gem entities. Target fewer than **20 extraction delta events/s/client**.
8. **Cleanup wave**: when a chamber reaches its final 2–5%, materialize exact remaining pockets as visible collectible clusters so the ending feels intentional rather than statistical.

This makes 111M gems an accounting problem, not a scene-graph problem. The player still sees dense fields and exact counters, but the runtime never attempts impossible entity counts. **[D]**

## 5. Implementation-ready tasks

1. Create a data-driven `EconomyConfig` asset containing chamber totals, layer shares, values, hardness, tool prices/rates, bag ladder, machine costs, carat intervals, and all multipliers from this brief.
2. Implement exact-count chamber inventory as packed density-grid state; include deterministic materialization and a debug validator proving initial/final totals equal 1M/10M/100M.
3. Implement five-layer type sampling per extraction volume using weighted cell composition, not random independent gem spawns.
4. Implement tool power/hardness efficiency and expose current effective gems/s in a debug overlay.
5. Implement the nine-tool unlock chain with the verified reference cash anchors and the proposed sustained-rate table.
6. Implement the full 44-row bag ladder as data; mark original filler names for replacement during art/narrative pass.
7. Make drone payload, tube batch size, and Bag Tube throughput scale with current bag capacity.
8. Implement phantom copies with 25%→40% efficiency, staggered uptime, and a squad-wide contribution cap.
9. Implement strongroom tube ports, plug ranges, plugged/unplugged lance rates, and automated sale routing.
10. Implement sixteen intake bells and sixty-four floor chutes as statistical machines with visible physical proxies, not per-gem consumers.
11. Implement swarm direction as laser-painted excavation zones with one queued zone after input stops; do not allow fully autonomous swarm clearing.
12. Implement carat pity intervals per chamber, interval-growth reduction facets, geode yields, and auto-cracking on final cell completion.
13. Implement the 416-facet board structure and stone cost budgets; ensure the total cost is exactly 800 ct and first-ring utility cuts are affordable.
14. Implement nine deterministic rare gems with capped additive effects and a seeded but reproducible placement system.
15. Implement offline/away extraction at 25% machine rate, 2-hour cap, no carats/rares, and final-5% lockout.
16. Implement co-op scaling exactly as specified: fixed world count, shared wallet, individual bags, squad-wide phantom cap, and leaderboard segmentation.
17. Add telemetry for gems/s, cash/min, carat/hour, bag-full downtime, travel time, purchase timestamps, layer exposure timestamps, and chamber-clear timestamps.
18. Add a simulation harness that can fast-forward a scripted player and report milestone timings; tune until casual and optimized targets fall inside the stated bands.
19. Add performance tests validating visual instance caps, rigidbody caps, memory use, and network event budgets at worst-case hoard density.
20. Add endgame cleanup presentation for the final pockets so the last thousand gems remain legible and satisfying.

## 6. Principal risks and open questions

- Exact reference ruby and middle-layer values remain unverified; the proposed ladder is validated indirectly by end-take magnitude but should not be represented as fact.
- The exact 44 reference bag names are not fully recovered; two or more names in the table are deliberate filler for the recreation.
- Drone 5/6 prices, full intake-bell pricing, chute purchase pricing, and the exact facet-cost graph remain unresolved.
- The reference’s facet labels hide/unlock additional cuts, so the 240/112/64 distribution is strong inference rather than a directly observed total breakdown.
- Co-op economy scaling is entirely unverified and must be treated as original design.
- If exact reference swarm prices are retained without other changes, late cash will trivialize pacing; either raise prices or accept a much shorter hoard.
- If tube/lance logistics bypass bag capacity, most late bag purchases become pointless.
- A literal actor-per-gem implementation is impossible at the target scale; visual multiplicity must be designed honestly into extraction accounting.

## 7. Sources

- Steam store page, app 5601470: https://store.steampowered.com/app/5601470/
- FonFon reference video: https://www.youtube.com/watch?v=Z7eKZv9WO68
- Odd Jobs George reference video: https://www.youtube.com/watch?v=cQWdD2nkosU
- vilton reference video: https://www.youtube.com/watch?v=LZMxmilfQ44
- stenwick longplay: https://www.youtube.com/watch?v=HtbJbRUffRM
- Achievement list mirror: https://gamethings.pro/steam/app/5601470/i-found-a-vault-full-of-gems-so-now-im-stealing-every-single-one/achievements/
- Completion-time aggregate: https://completionist.me/steam/app/5601470
