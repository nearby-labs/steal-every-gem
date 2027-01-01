# Production brief: legally clean recreation of the gem-vault incremental heist

Evidence labels: **[V]** directly verified from Steam text/screenshots/trailer or gameplay video UI; **[I]** inference from observed behavior; **[C]** conflicting public evidence. Primary gameplay evidence: FonFon completion video `Z7eKZv9WO68`, vilton completion video `LZMxmilfQ44`, official Steam page/screenshots/trailer, Steam achievement schema, Steam community posts/reviews.

## 1. Fantasy, structure, and moment-to-moment loop

- First-person incremental collector/heist. **[V]** No guards, alarms, stealth fail state, enemies, or fall damage observed; pressure is economic/optimization pressure only. **[V/I]**
- The player starts above a circular/oval pit full of loose gemstones, manually extracts gems into a personal bag, physically carries or automatically sends the bag to a fence/counting house, receives money, buys larger tools/bags/automation, and repeats until literally every gem is extracted and fenced. **[V]**
- Three vertically stacked chambers: **Vault 1,000,000 gems → Strongroom 10,000,000 → Hoard 100,000,000**. Emptying/fencing one opens a floor hatch and rope to the next. **[V]** Total ending display: **111,000,000 gems stolen** because rare gems/geodes or accounting add 1M beyond nominal 110M; exact composition uncertain. **[C]**
- Completion requires the last gems to be fenced in the lobby/counting house, not merely removed from the pit. Both completion videos initially failed to trigger the ending because the player still carried unsold gems. **[V]**
- End screen example: **TIME INSIDE 3:11:04; THE TAKE $1.73T; GEMS STOLEN 111,000,000**. **[V]**
- Moment-to-moment skill is spatial: expose upper layers, make broad gradual slopes, choose rich regions, maintain momentum, keep the bag from capping, and decide when to invest in yield vs capacity vs automation. **[I]**

## 2. Gem terrain and extraction rules

- Fifteen normal gem types, five per chamber, deeper = more valuable: **[V]**
  - Vault: sapphire, emerald, amethyst, ruby, diamond.
  - Strongroom: topaz, aquamarine, garnet, tanzanite, alexandrite.
  - Hoard: peridot, spinel, fire opal, black diamond, red diamond. Hoard layers rise/fall in rich lodes rather than flat uniform strata. **[V]**
- Base Vault prices visible on wall signs/video: sapphire **$10**, emerald **$19**, amethyst **$33**; ruby about **$60**, diamond about **$90** from player ledger commentary. **[V/C]** Strongroom/hoard exact base prices are not fully verified; observed upgraded endgame sale prices were fire opal **$13,107.19**, black diamond **$22,378.13**, red diamond **$38,362.50** per gem. Red diamond was observed pre/max upgrade around **$27,000 → $33,000+**. **[V]**
- Extraction is effectively top-down/exposure-based. Players cannot tunnel directly to bottom and pull the most valuable gems through upper layers: tools pull accessible upper/exposed gems first. FonFon observed clicking deep in a shaft while emeralds above disappeared; community comments state gems never fall past their own color and steep pits cause only the top to be pulled. **[V/I]**
- Loose gems visually settle and avalanche locally, but do not meaningfully mix downward across layer colors. **[I]** Optimal play is shaving broad horizontal/gradual slopes, not vertical shafts. **[I]**
- When few gems remain, the game highlights/guides the player to leftover pieces with visible lines/markers. **[V]**
- Implementation recommendation: do **not** simulate millions of rigid bodies. Use deterministic chunked height/density fields per gem layer, spawn a small visual shell of instanced pebbles near the camera/extraction point, and conserve exact aggregate counts per chunk. This also matches sibling networking research: replicate aggregate extraction events/chunk state, never individual gems. **[I]**

## 3. Controls and interface

Verified/inferred keyboard-mouse mapping:

- WASD/mouse first-person movement and look. **[I]**
- Main mouse button performs the active tool action. Prompts include `CLICK GRAB`, `CLICK DIP`, `CLICK SCOOP`, `CLICK THROW`, `CLICK FIRE`, `HOLD STUFF`, `HOLD VACUUM`/`HOLD SUCK`, `HOLD POINT`. **[V]**
- `E` interacts: open/cut FACETS board, use teleport buttons, buy/repair/use objects. Prompt explicitly says open FACETS with `E`; teleport prompt reads `E TO THE TOP`. **[V]**
- Number keys select tools; bucket purchase notification explicitly says `NEW TOOL ON KEY 2`, cargo net on key 6, and vilton describes alternating net/net launcher on keys 6/7. **[V]**
- `Q`/`R` cycle FACETS pages/tabs: THE VAULT, THE STRONGROOM, THE HOARD. A Steam community user confirmed previous boards are selectable from any level using Q/R. **[V]**
- `ESC` closes close-up board UI. Controller is supported, but exact controller mapping is not public evidence found. **[V/I]**
- HUD: money top-left, carats below money, contextual quest checklist upper-left, active tool and 1–9 tool ribbon lower-left, bag count/capacity and gem-color composition bottom-center, drone state under bag, momentum bonus while extracting. **[V]**
- Fence/counting machine physically itemizes sales in a ledger (`SAPPHIRE 51 × $10 = $510`) and rolls a mechanical `GEMS STOLEN` counter. Fencing is non-instant (`FENCING 2.4s`, progress `159/165`) and upgradeable. **[V]**

## 4. Tools

| Tool | Cost / unlock | Verified behavior and stats |
|---|---:|---|
| Bare hands | starting | `Grab 3 gems a click`; key 1. **[V]** |
| Bucket | **$4,200** | Shop advertises `Dig 7→23 gems a second`; owned tooltip `Dip 9 gems every 0.4s`; key 2. **[V]** |
| Suitcase | **$19,000** | Scooping tool; observed `Scoop 48 gems every 0.8s`. `Stuffed case`: holding stuffs case, multiplier seen **1.8×→2.4×→3×**. Yield depends on exposed/available gems, not a vacuum-like fixed pull. **[V/I]** |
| Gem Vac | **$190,000** | Hold-to-vacuum cone. Upgrades add +15/+10 gems/sec suction, cone angle, spin-up widening +25%, hold widening up to +75%, reach +1m. **[V]** |
| Backpack Vac | **$1,000,000 release video**; **$1.8M pre-release trailer** | Shop tooltip in target footage `Dig 256→343 gems a second`; larger/longer vacuum. Can polish amethyst/ruby/diamond when vacuumed; polished sale bonus upgraded **32%→47%→57%**. **[V/C]** |
| Cargo Net | **$7,000,000 release video**; **$10M pre-release trailer** | Throw across pit and drag back. Owned purchase tooltip `Haul 3,498 gems every 5s`; target achieved ~8,000 gems per pull after upgrades. Best over broad flat surfaces; weak on steep slopes/holes. Key 6. **[V/I]** |
| Net Launcher | **$160M** | Fires a separate powered net with independent cooldown; official screenshot `Dig 1,168→1,811 gems a second`; target upgraded haul ~8,800–9,000 gems/net and cooldown ~5.4s. Key 7. **[V]** |
| Tube Lance | **$680M** | Flexible hose connects to wall tube ports. Tooltip at purchase `Dig 2,607→6,055 gems a second`; observed unplugged ~700/sec vs plugged ~3,900/sec before further upgrades; plug reach examples **42m→45m→49m**. Plugged extraction bypasses bag/sells directly through tubes. **[V]** |
| Laser Pointer | **$1.9B** | Directs swarm of tiny drones. Shop tooltip `Dig 8,337→11,200 gems a second`; starts with **32** swarm drones. Swarm harvest is sent to intakes/counting infrastructure rather than player bag. **[V/I]** |
| Bag Tube | **$8.3B** | Not a handheld tool: black-market machine upgrade. Text: a full bag “sends itself to the counting house.” **[V]** |

Additional tool details: cargo net and net launcher have separate cooldowns and can be alternated. Changing tools may cancel part of pull animation but does not remove cooldown; players were unsure whether this was intended. **[V/I]**

## 5. Loot bags and capacity

- Exactly **44 loot bags** are advertised. **[V]** Capacity is separate from, and additive with, FACETS bag upgrades. **[V]**
- Confirmed early sequence: Pouch **$1,500, bag 30→80**; Belt Pouch about **$6K**; Satchel **$8,100**; Harvester Sack about **$18K**; Knapsack about **$60K**; Daypack; Rucksack; Trail Pack **$550K**; Swag Sack **$3M**; Cargo Sack; Haul Sack **$12M**; Vault Sack. **[V/C]**
- Confirmed strongroom sequence names include Duffel Bag **$69M**, Holdall, Carpet Bag, Kit Bag, Gladstone Bag, Mail Sack, Saddle Bag, Sea Bag, Portmanteau, Bullion Bag. Duffel adds about **21,000** capacity. BullionBag-era capacity exactly **314,887**. **[V/I]**
- Confirmed hoard sequence begins Diplomatic Bag **$950M, 314,887→349,874**; later names include Bulk Bag, Coal Sack, Tote Bag, Flour Sack, Hoard Sack, Sugar Sack, Grain Sack, Coffee Sack, Wool Sack, Rice Sack, Salt Sack, Seed Sack, Corn Sack, Malt Sack, Cotton Sack, Feed Sack, Cocoa Sack, Silk Sack, and final **EVERY BAG**. **[V/I]**
- Final black-market capacity in target run: **6,220,000** with `EVERY BAG`. FACETS then raised capacity **6,420,000→6,620,000** for one final 38 ct `Hoard Belt` cut; target lacked carats for the last two remaining facets. **[V]** Vilton reported final bag cost **$112B** and ~**5.5M** capacity, suggesting either a different purchase point/version or that he miscounted before final facet/bag tiers. **[C]**

## 6. Phantoms, hauling drones, and swarm

- Six phantoms copy/assist with the currently held tool. **[V]** Confirmed costs: Phantom 1 **$260K**, 2 **$650K**, 3 **$1.6M**, 4 **$120M**, 5 **$500M**, 6 **$540M**. **[V]**
- Phantom visuals are translucent circular extraction fields/hands beside the player. Exact upgrade text: `COLD HANDS — Phantom strike 12.0% → 13.2% of yours`, cost 1 ct. Thus “strike” is at least partly a fraction of player yield; players often misread it as proc chance. Separate `Phantom chop` timing improves **0.93s→0.4s**; later strike values heard up to **37%/42%**. **[V/C]**
- Six bag-hauling drones fly to the player when bag is full/nearly full, take a fraction/loads of bag contents, fly to fence, then cool down. **[V]** Likely first four costs **$1.3M/$4M/$8M/$14M**; early dialogue rounded first as $1M, so exact first is conflicted. **[C]** Remaining two drone costs unresolved; target roughly saved **$288M** before buying the last pair. **[I]**
- Drone upgrades: carry fraction of bag up to at least **87%**, later text heard as **110%**; loads per drone **1→2**; cooldown down to about **5s**; speed **5→10m/s**. Multiple drones overlap so player can dig continuously. **[V/C]**
- Laser swarm: initial **32** drones. Black-market expansions exactly: Swarm II **$15B, 32→64**; Swarm III **$30B, 64→128**; Swarm IV **$50B, 128→256**. **[V]** Hive Mind achievement = buy Swarm IV. **[V]**
- Swarm AI digs broad areas downward, can be redirected by laser target, has limited target range, struggles with deep holes/steep unreachable terrain, and can look lost while hoovering nearly invisible singles. Player + swarm cooperation is optimal. **[V/I]**
- FACETS example: `TEMPEST — Each swarm drone strips 353→357 gems a second`, cost **38 ct**. At 256 drones target estimated ~110,000 gems/sec at 410/drone/sec. **[V]**

## 7. Fixed machines and chamber infrastructure

- Four floor fences plus one cargo lift in the Vault must be repaired for `Back in Business`. Floor fences act as remote selling points. B2 fence repair about **$22K**, final fence **$2.5M**, cargo lift **$120K**. Cargo lift is mostly obsolete because free teleport buttons are everywhere; lift speed upgrade observed **5.5m/s**. **[V/I]**
- Free teleport buttons are placed around every pit and return the player straight to the rim/top. **[V]**
- Strongroom tube ports accept/shoot the bag to the fence/counting system. One interaction/purchase was heard as **$1.6M**, but exact per-port activation cost is unresolved. **[C]**
- Sixteen intake bells hang over the strongroom in a **4×4 switchboard/cell grid**. First bell exactly **$9.6M**, second exactly **$74M**. Tooltip: `Drains its cell at 15 gems a second`. Bells passively extract their cell and are economically inefficient compared with active tools. If a cell is already empty, its bell cannot be bought/used; this can soft-lock the all-bells achievement for that run. **[V/I]**
- Hoard floor has **64 chutes in 8 rows of 8**. Sluice board has 8 levers, one per row. First row exactly **$6.8B**; second **$8B**; later sequence heard/seen approximately **$11B, $18B, $19B, $25B, $26B**, final exactly **$68B**. **[V/I]** Tooltip at one point: `CHUTE ROW — Eight chutes, 320 gems a second`; final row purchase confirms same text. **[V]** Facets raise per-chute drain; target described current/max as **25→60 gems/sec per chute**. **[V/C]**

## 8. FACETS/carats upgrade system

- FACETS are physical light-board upgrade gems. Exactly **20 gemstones** across three pages: **10 Vault + 6 Strongroom + 4 Hoard**. **[V]**
  - Vault page: HANDS, BUCKET, SUITCASE, GEM VAC, BACKPACK VAC, CARGO NET, PHANTOMS, BAG, FENCE, DRONES. **[V]**
  - Strongroom page: LAUNCHER, LANCE, INTAKES, SQUAD, GEODES, STRONGROOM. **[V]**
  - Hoard page: POINTER, SWARM, CHUTES, COUNTING HOUSE. **[V]**
- Carats are a second currency earned by gem extraction and geodes. UI shows e. `NEXT CARAT IN 46 GEMS` early, `2,257`/`4,281` midgame, `24,198` late; threshold/rate scales and is modified by carat-gain facets. **[V/I]**
- Gems/stones are literally re-cut facet-by-facet: click yellow exposed facets; cut regions become colored. Numbers under stones are remaining exposed/available cuts, and new facets can appear as systems unlock, so they are not static total node counts. **[V/I]**
- Board pages can be cycled with Q/R from any vault; players do **not** need to physically return upward. Dropping down appears one-way physically, but progression is not soft-locked. **[V]**
- Example verified facet effects/costs:
  - `LONG REACH — Tool reach +0.3→+0.6m`, **1 ct**. **[V]**
  - Magpie: each grab snatches a rich gem from **4m**. **[V]**
  - Golden Touch: every eighth grab yields **4×** gems. **[V]**
  - Two Buckets: second bucket picks **25%→40%** as many gems as first. **[V]**
  - Grab speed improvement about **0.08s**; hand pickup **7→8** gems in one node. **[V]**
  - Bag nodes include **+8/+9/+40/+400** capacity; aggregate facet capacity can reach thousands/millions. **[V]**
  - Fence full-bag time **3s→2.6s**. **[V]**
  - Generic tool speed nodes **+6%/+5%**; walk speed nodes; loose-gem pickup radius **1.7m**. **[V]**
  - Momentum cap **0%→30%→40%** plus momentum-gain nodes. Continuous digging builds momentum; bag-full/interruption drops it toward zero. **[V/I]**
  - Rich-gem preference nodes make grabs/dips take rich gems first; one tooltip: `RICH DIP — Dips pick rich gems 0→0.5m past the rim`, **1 ct**. **[V]**
  - `HEART OF STONE — A geode gives 1→2 carats`, **11 ct**; later geodes give 3 ct. **[V]**
  - `STONE EYE — Carats from your digging +59%`. **[V]**
  - `ALEXANDRITE DEALER — Alexandrite $1,711.88→$2,020.01 a gem`, **11 ct**. **[V]**
  - `BELLOWS — Unplugged 700→810 gems a second`, **11 ct**. **[V]**
  - `TEMPEST — Each swarm drone strips 353→357 gems a second`, **38 ct**. **[V]**
  - `HOARD BELT — Bag 6,420,000→6,620,000 gems`, **38 ct**. **[V]**
- Public comment/players report some stacking is not additive or does not stack as expected; exact carat formula unresolved. Do not copy this ambiguity: implement explicit additive/multiplicative rules and tooltip the effective total. **[C/I]**

## 9. Rare gems and geodes

Nine rare gems in the Vault fill, each automatically goes into a display case when found. **[V]** Confirmed names/effects:

| Rare gem | Effect |
|---|---|
| Star sapphire | “tools dig 15% faster and more gems” heard; second clause uncertain. **[C]** |
| Cat’s eye | +1m tool reach. **[V]** |
| Star ruby | gems sell +10%. **[V]** |
| Royal amethyst | about +25% profit; exact wording uncertain. **[C]** |
| Black opal | phantoms trigger/dig about +25% more often/stronger; wording uncertain. **[C]** |
| Pink diamond | +35% bag capacity. **[V]** |
| Moonstone | drones carry +30% gems. **[V]** |
| Blue diamond | gems sell +25%. **[V]** |
| Rainbow diamond | name/placement verified; effect unresolved. **[V/I]** |

- Rare gems are embedded in normal fill and appear as special large/visible specimens. Full Case achievement requires all nine. **[V]**
- Geodes occur in strongroom fill, visually dark rock bowls with teal crystals. Cracking yields base **1 ct**; facet upgrades raise to **2** then **3 ct**. Achievements at 1 and 100 geodes. **[V]**

## 10. Economy/pacing reference points

- Initial bag 30; 30 sapphires at $10 = first $300. **[V]**
- Price ladder: Bucket $4.2K, Suitcase $19K, Gem Vac $190K, Backpack Vac $1M, Cargo Net $7M, Net Launcher $160M, Tube Lance $680M, Laser Pointer $1.9B. **[V]**
- Phantom price ladder: $260K/$650K/$1.6M/$120M/$500M/$540M. **[V]**
- Swarm ladder: $15B/$30B/$50B. **[V]**
- Sluice ladder approximate/exact: $6.8B/$8B/$11B/$18B/$19B/$25B/$26B/$68B. **[V/I]**
- Target completion run: Vault cleared in ~44–55 min video time; achievement threshold is **75 min**. Strongroom clear roughly another 25–35 min. Hoard dominates total time. Full run end screen **3:11:04**, take **$1.73T**. **[V/I]**
- Achievement rates imply most owners finish Vault (87.3%) and Strongroom (73%), fewer max machines (Every Bell 24.7%, Every Chute 56.2%), and full crew of four is rare (2.9%). **[V]**

## 11. Multiplayer and leaderboards

- Online co-op up to **four Steam friends**: “one vault, one wallet, each of you a masked thief with your own bag.” **[V]**
- Shared world/economy/progression but individual carried bags. Colored masked thief avatars display names overhead; screenshot shows Teo, Mags, June plus first-person player. **[V/I]**
- Exact join/host/invite flow, drop-in rules, scaling, friendly collision, and ownership of upgrades are not publicly verified. **[I]**
- Leaderboards: GLOBAL/FRIENDS, categories THE VAULT / THE STRONGROOM / THE HOARD / ALL THREE, split SOLO / CO-OP; example rank row crew 4, time **56:42**. **[V]**
- Multiplayer achievements: clear any one chamber with crew; fence with full four-player crew; clear entire run with crew. **[V]**

## 12. Achievements

38 verified exact achievements. **[V]**

```text
1. Hot Goods — Fence your first gems. [ACH_FIRST_BANK]
2. Emerald Layer — Steal your way down to the emeralds. [ACH_EMERALD]
3. Amethyst Layer — Steal your way down to the amethysts. [ACH_AMETHYST]
4. Ruby Layer — Steal your way down to the rubies. [ACH_RUBY]
5. Diamond Layer — Steal your way down to the diamonds at the bottom. [ACH_DIAMOND]
6. Bucket — Buy the bucket at the black market. [ACH_BUCKET]
7. Suitcase — Buy the suitcase at the black market. [ACH_SUITCASE]
8. Gem Vac — Buy the gem vac at the black market. [ACH_GEM_VAC]
9. Backpack Vac — Buy the backpack vac at the black market. [ACH_BACKPACK_VAC]
10. Cargo Net — Buy the cargo net at the black market. [ACH_CARGO_NET]
11. First Cut — Cut your first facet on the light box. [ACH_FIRST_FACET]
12. Untraceable — Cut every facet of one stone. [ACH_FIRST_STONE]
13. Flawless — Cut every facet on all ten stones. [ACH_EVERY_FACET]
14. Golden Fistful — Grab a golden fistful. [ACH_GOLDEN]
15. Five-Finger Discount — Snatch a gem with Magpie. [ACH_MAGPIE]
16. Rare Find — Steal your first rare gem. [ACH_FIRST_RARE]
17. Full Case — Steal all nine rare gems for the case. [ACH_ALL_RARES]
18. Full Crew — Put every phantom and every drone on the job. [ACH_FULL_CREW]
19. Back in Business — Fix the four floor fences and the lift. [ACH_EVERY_FLOOR]
20. Big Score — Make a million dollars from stolen gems. [ACH_MILLIONAIRE]
21. Every Single One — Steal every single gem in the vault. [ACH_MILLIONTH_GEM]
22. Clean Getaway — Steal every single gem inside 75 minutes. [ACH_QUICK]
23. The Floor Gives Way — Drop down the rope into the strongroom. [ACH_STRONGROOM]
24. Net Launcher — Buy the net launcher at the black market. [ACH_LAUNCHER]
25. Tube Lance — Buy the tube lance at the black market. [ACH_LANCE]
26. Every Bell Hung — Hang every intake bell at the switchboard. [ACH_EVERY_BELL]
27. Cracked — Crack open a geode. [ACH_FIRST_GEODE]
28. Stone Cold — Crack open 100 geodes. [ACH_GEODES]
29. Ten Million — Steal every single gem in the strongroom. [ACH_STRONGROOM_CLEAR]
30. The Hoard — Drop down the rope into the hoard. [ACH_HOARD]
31. Laser Pointer — Buy the laser pointer at the black market. [ACH_POINTER]
32. Hive Mind — Buy Swarm IV at the black market. [ACH_SWARM]
33. Every Chute Open — Open every row of chutes at the sluice board. [ACH_EVERY_CHUTE]
34. A Hundred Million — Steal every single gem in the hoard. [ACH_HOARD_CLEAR]
35. The Whole Heist — Steal every gem from the vault down to the hoard in one run. [ACH_FULL_RUN]
36. Partners in Crime — With a crew, steal every gem in the vault, the strongroom or the hoard. [ACH_CREW_CLEAR]
37. Four Thieves — Fence gems with a full crew of four. [ACH_CREW_OF_FOUR]
38. Thick as Thieves — With a crew, steal every gem from the vault down to the hoard. [ACH_CREW_FULL_RUN]
```

## 13. Implementation-ready architecture guidance

1. Build a deterministic aggregate gem-world model: per chamber, per layer, per chunk counts/heights; conservation invariant `generated = remaining + loose buffers + bags + machine buffers + fenced`. **[I]**
2. Render gems as instanced visual shells/proxies generated from aggregate density. Only simulate a few hundred visible rigid bodies for juice; never make correctness depend on them. **[I]**
3. Implement extraction as sampled volume/ray/cone/net shapes over exposed upper layer density. Enforce top-down access and slope/depth occlusion explicitly. **[I]**
4. Build one data-driven `ToolDefinition` schema: cost, key slot, action type, cadence/cooldown, base yield, cone/radius/reach, hold behavior, bag/direct-to-counting routing, upgrade modifiers. **[I]**
5. Build one data-driven `FacetNode` schema: page/stone, prerequisite facet/system unlock, carat cost, stat operations, exact before→after preview. Avoid the original’s reported buggy/no-preview behavior. **[I]**
6. Implement money sinks in layers: hand tools → bags → phantoms/drones → nets → tube infrastructure → swarm/chutes. Tune so active play always beats passive machines but automation prevents tedious backtracking. **[I]**
7. Implement inventory composition by gem type and ledger sale itemization; fencing/counting should be physical, timed, upgradeable, and satisfying. **[I]**
8. Implement one-way descent plus teleport-to-top buttons and Q/R facet-board paging from the start. **[I]**
9. For co-op, server-authoritative host/relay max 4, shared wallet/world, individual bag inventories. Replicate compact extraction events/chunk baselines, not individual gems. Use stable player IDs for run state. **[I]**
10. Implement exact conservation and end conditions before content polish: chamber clear only when extraction and required fencing conditions are met; hatch opens after final local/lobby sale. **[I]**
11. Implement achievements/leaderboards as separate data tables mirroring the verified 38-achievement progression, but use original names/art/text in the recreation. **[I]**
12. Add post-completion/free-roam or refill sandbox only as a recreation improvement if desired; the reference appears not to provide a way to refill cleared vaults, leaving some facet completion impossible in target footage. **[V/I]**

## 14. Principal design risks observed in the reference

- Late game becomes repetitive; reviewer explicitly said meaningful upgrades ran out and final tool was unsatisfying. Countermeasure: more varied hoard objectives, machine interactions, and spatial routing rather than only bigger numbers. **[V/I]**
- Intake bells are cost-inefficient and can become unavailable once cells are empty, making `Every Bell Hung` easy to miss. Countermeasure: allow retroactive hanging or make bells strategically useful. **[V/I]**
- Cargo lift is obsolete because teleports are free and abundant. Countermeasure: either remove it, make it transport bags/automation, or gate teleports. **[V/I]**
- Swarm AI struggles with holes/range/invisible singles and creates tedious cleanup. Countermeasure: robust navigation, target fallback, cleanup scan mode, and clear leftover indicators. **[V/I]**
- Carat economy can leave the player a few carats short of full facet completion after all gems are gone. Countermeasure: guarantee exact carat supply or provide repeatable/postgame carat sources. **[V/I]**
- Publicly reported bugs: facet board lag/lost upgrade preview, character moving on its own after backpack vacuum, black-screen launch incident. Countermeasure: deterministic UI previews, input-state cleanup on tool swap, and robust graphics fallback. **[V]**
- Exact stacking of percentage upgrades is opaque/possibly non-additive. Countermeasure: explicit stacking semantics and effective-stat preview. **[C/I]**

## 15. Remaining unverified details worth treating as tuning approximations, not canon

- Exact base prices for ruby/diamond and all Strongroom/Hoard gems; exact price-upgrade node sequence. **[I]**
- Exact per-tool unupgraded DPS beyond shop projections, especially Gem Vac/Net Launcher. **[I]**
- Full 44-bag price/capacity table; many names verified but not all costs. **[I]**
- Exact costs for drones 1/5/6 and all intake bells. **[I]**
- Exact laser-pointer input distinction (hold main action vs right-click targeting) and controller mapping. **[I]**
- Exact multiplayer session/ownership/scaling rules beyond the one-wallet/individual-bag guarantee. **[I]**
