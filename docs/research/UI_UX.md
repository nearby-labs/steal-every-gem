# UI/UX recreation brief — original gem-heist incremental game

**Mandate:** recreate the mechanics and experience, not copyrighted art, audio, video, logos, or text. Use the reference only for interaction patterns, information hierarchy, pacing, and verified player pain points. All icons, typography, gem silhouettes, characters, station models, animation, sound, and motion must be original.

## 1. Verified reference facts that must shape the design

### Scale and content
- Three stacked vaults: **1,000,000** gems in the vault, **10,000,000** in the strongroom, **100,000,000** in the hoard.
- Fifteen gem kinds, deeper layers worth more; layers gate excavation, so players generally clear upper colors before reaching lower colors.
- Nine carried tools: hands, bucket, suitcase, gem vac, backpack vac, cargo net, net launcher, tube lance, laser pointer.
- Black market also sells bags, phantom helpers, drones, swarm tiers, and room automation. Shared-wallet online co-op supports up to four thieves.
- FACETS progression spans twenty gemstones across room tabs. The vault board has ten stones; strongroom has six (`LAUNCHER`, `LANCE`, `INTAKES`, `SQUAD`, `GEODES`, `STRONGROOM`); hoard has four (`POINTER`, `SWARM`, `CHUTES`, `COUNTING HOUSE`). Steam copy claims over 200 permanent upgrades.
- Rare case has nine slots in a 3×3 arrangement: Star Ruby, Cat's Eye, Star Sapphire, Royal Amethyst, Pink Diamond, Moonstone, Black Opal, Blue Diamond, Rainbow Diamond.
- Mouse/keyboard and controller are both advertised. SteamDB lists accessibility categories: stereo sound, playable without timed input, save anytime, playable at your own pace. The game exposes 31 interface languages.

### Verified interface patterns
- Main menu over live vault scene: `NEW VAULT`, `PLAY WITH FRIENDS`, `LEADERBOARD`, `OPTIONS`, `CREDITS`, `QUIT`; first launch opens a large language grid.
- Options include mouse, stick speed, FOV, invert look, use mode, head bob, screen shake, master/sounds/music volume, mute-in-background-type option, restore defaults, language, fullscreen, vsync, frame cap, screen effects, outlines, numbers, tutorial, reduce flashing, low spec, render scale.
- Pause screen: `HEIST PAUSED`, `TIME INSIDE h:mm:ss`, then `RESUME`, `OPTIONS`, `TITLE`, `QUIT` over dimmed live world.
- HUD reference layout: cash and carat pills top-left; transient `+N GEMS` beneath; quest checklist beneath that; center dot/crosshair and contextual input prompt; hotbar bottom-left; bag count/composition/drone state bottom-center; achievement toast bottom-right.
- Exact prompt grammar: white input pill + black action pill, e.g. `CLICK GRAB`, `CLICK DIP`, `CLICK SCOOP`, `HOLD VACUUM`, `HOLD SUCK`, `CLICK FIRE`, `CLICK THROW`, `HOLD POINT`.
- New-tool acquisition raises a top-center banner such as `BUCKET — NEW TOOL ON KEY 2`, but hotbar slots themselves do not show number keys.
- Bag panel exact pattern: `BAG 20,016 / 52,675`, thin segmented gem-color composition bar, and automation line such as `DRONE READY` or `DRONE ON ITS WAY`. When full, it turns red and center prompt becomes `BAG FULL - FENCE IT`.
- Early quests include `Grab gems from the pit`, `Earn your first carat`, `Fill your bag`, `Fence your gems in the lobby`, `Open the FACETS board with E and cut a facet`, and `Buy the bucket at the black market`. Strongroom/hoard examples include `Hang an intake bell at the INTAKE BELLS board`, `Point the swarm at a lode of gems`, `Drop a beacon with right click`, and `Open a row of chutes at the sluice board`.
- Fence tooltip exact pattern: `FENCE`, `30 gems in 3.0 s`, `+$327`, `[E] FENCE GEMS`; fencing progress uses `FENCING 1.9s 146/165`. A physical ledger lists gem type, count, unit price, subtotal, and total.
- Black market tooltip pattern: title, colored underline, contextual stat delta (`Dig 8 → 23 gems a second`), price pill, then either `CLICK BUY` or `NEED $2,932 MORE`. Price plaques are yellow when affordable, pink/red when unaffordable, gray when owned.
- FACETS board has `N CARATS TO SPEND` top-left, `NEXT CARAT IN N GEMS` top-right, stones in the center, `[Q]/[R]` room tabs, bottom detail bar, and `ESC CLOSE`. Detail examples: `Fence a full bag in 3.00 → 2.71 s`, `Walk 6.05 → 6.60 m/s`, `Carats from gems +49% → +51%`; cost is shown as `N ct`, with `CLICK CUT` or `NEED N MORE CARATS`. Already-cut facets show current value plus `CUT`.
- Intake-bell board: 4×4 physical switches, heading `INTAKE BELLS`, subheading `NEXT BELL $74M`; tooltip `INTAKE BELL / Drains its cell at 15 gems a second / $9,600,000 / CLICK BUY`. Purchased cells show green indicator windows.
- Sluice board: row of eight red switches, heading `SLUICE BOARD`, subheading `NEXT ROW $6.8B`; tooltip `CHUTE ROW / Eight chutes, 320 gems a second / $6.8B / CLICK BUY`.
- Leaderboard layout: `GLOBAL/FRIENDS`, rows with rank/player/crew/time, right-side filters `THE VAULT`, `THE STRONGROOM`, `THE HOARD`, `ALL THREE`, mode `SOLO/CO-OP`, `BACK`.
- Co-op nameplates are small black pills with a suit-colored vertical stripe. Currency remains shared; there is no per-player economy HUD.

### Verified player pain points to fix, not reproduce
- Players ask basic questions despite prompts: “Wait, do we click?”, “The bag is full. What do we do?”, and “What does cut a facet mean?”
- Rare-gem benefit text disappears too quickly; one player explicitly could not read whether Royal Amethyst gave +25% profit.
- Sluice purchase feedback is inadequate: after buying, the player asks “Is anything happening?” and only infers the effect from gems disappearing.
- Laser pointer secondary input is opaque: a player asks what right click does, then discovers beacon deployment experimentally.
- Cargo lift location/purpose is poorly signposted; a player questions why it is far from the shops.
- At least one community user could not find a way back to the first vault, even though FACETS tabs provide cross-room access.
- A review reports the facet board lagging and losing upgrade previews, forcing blind purchases; this is a critical quality target.
- Hotbar slots omit persistent key numbers; new-tool hotkey teaching is transient.
- Endgame automation roles overlap enough that players question why drones matter when the tube lance/swarm is stronger.
- The segmented bag bar communicates composition color but no exact type counts, value estimate, or legend.

## 2. UX north star

**Every screen should answer five questions within three seconds, even when the pit is a chaotic mass of color and particles:**

1. What am I pointing at, and what input does it need?
2. Am I making progress right now?
3. How full is my bag, and what should I do when it fills?
4. What can I buy or upgrade next?
5. Where is the next objective, machine, exit, or room?

Preserve the reference’s best idea — a mostly diegetic, physical control-room interface — but add a clarity layer the reference lacks: dynamic input glyphs, persistent affordance labels, objective wayfinding, readable upgrade previews, explicit automation rates, accessible color/shape redundancy, and deterministic UI tests.

## 3. HUD wireframes and behavior

### 3.1 Core first-person HUD

```text
┌──────────────────────────────────────────────────────────────────────────┐
│ [$72.95B] [◆ 14 ct]                                      [VAULT 46% ▾] │
│ [+22,123 GEMS]                                                           │
│ [☐ Open a row of chutes at the sluice board]                            │
│ [☐ Drop a beacon with <RMB>]                                             │
│                                                                          │
│                         [NEW TOOL • LASER POINTER • 9]                   │
│                                                                          │
│                                    ·                                     │
│                             [<LMB> HOLD POINT]                           │
│                                                                          │
│ [HANDS]                                                  [ACHIEVEMENT]   │
│ [1][2][3][4][5][6][7][8][9]                                              │
│            [MOMENTUM +17% ▓▓▓░░]                                         │
│            [BAG 94,466 / 314,887]                                        │
│            [▓sapphire▓emerald▓ruby▓diamond░░░]                           │
│            [DRONE READY • AUTO 1,240/s]                                  │
└──────────────────────────────────────────────────────────────────────────┘
```

- Reference resolution 1920×1080; support 16:10, ultrawide, and Steam Deck-scale 1280×800. All critical HUD stays inside a 5% safe-area inset.
- Top-left cluster maximum height: 25% screen. Quest list max two active items plus one “+N more” overflow chip.
- Top-right room chip is new, compact, and collapsible: `VAULT 462,318 / 1,000,000` or `VAULT 46%`; expand on focus/hover to show gem-layer breakdown. It does not replace the physical fence counter; it removes unnecessary travel.
- The center remains visually empty except the dot, active prompt, and hold progress. Never stack tutorial text, rare-gem toast, achievement toast, and interaction prompt in the same zone.
- Bottom-center bag panel is the highest-priority persistent element. Use count, capacity, composition, drone/automation state, and estimated sale value on expanded hover/focus.
- Full-bag state: composition strip turns high-contrast red/orange, count pulses gently once, center prompt says `BAG FULL — SELL AT FENCE` or `BAG FULL — USE TUBE`, and an off-screen waypoint arrow appears until the player starts selling. Respect reduced-motion settings.

### 3.2 Bag composition and currency behavior

- Composition bar uses proportional color segments, but every gem type also has a unique silhouette/pattern and optional single-letter tag in expanded view. Never communicate type by color alone.
- If more than five types are present, show the four largest shares plus `OTHER`; expanded tooltip lists exact count, unit price, subtotal, and total estimated value.
- `+N GEMS` is a rate-limited aggregation ticker, not one event per gem. Update at most 4 times/sec and batch identical pickups over a 500 ms window.
- Cash uses consistent compact formatting above 999,999: `$1.24M`, `$5.66B`, `$447.71B`; exact full value appears in tooltip/expanded UI. Carats use a distinct diamond/carat icon, never bare `ct` alone.
- Large-number formatting is locale-aware but player-configurable: compact, full, scientific. Preserve delimiter localization.

### 3.3 Automation/status strip

- Base line examples: `DRONE READY`, `DRONE EN ROUTE 4s`, `NO DRONE`, `TUBE CONNECTED`, `SWARM AT BEACON`, `AUTO 1,240/s`.
- Show only one primary status line in the bag panel. Detailed automation rates live in a small expandable popover: drones, bells, chutes, phantoms, swarm, tubes with gems/sec and current target.
- If automation is purchased but idle for >20 seconds while gems remain, show a subtle `AUTOMATION IDLE` hint with a waypoint to the relevant control board, not an alarm.

## 4. Crosshair, prompts, and interaction grammar

```text
idle:                 ·
valid click:      [CLICK] [GRAB]
valid hold:       [HOLD ] [VACUUM]  + circular progress around dot
invalid:          [CLICK] [BUY] dimmed + reason chip: NEED $26B MORE
object use:       [E] [FENCE GEMS]
controller:       [RT] [VACUUM] / [A] [FENCE GEMS]
```

- Input pill is always light-on-dark with platform-specific glyph/text; action pill is dark with high-contrast label. Do not hard-code `CLICK` in quest text when controller is active.
- Primary interaction uses Input System actions (`Primary`, `Secondary`, `Interact`), never raw mouse button checks in UI.
- Hold interactions display circular progress around the dot and retain progress for 0.35 s if aim briefly leaves the target; cancel cleanly after that.
- Interaction priority: emergency/full-bag guidance > direct object under crosshair > nearest station within cone > generic tool action.
- Target highlighting uses a bright silhouette outline plus subtle scale/sparkle response. `OUTLINES` setting has On/Reduced/Off, but “off” never removes all affordance; prompts remain.
- Physical tooltips follow a shared component: title, colored category underline, one or two stat lines, cost/state row, input action. Maximum width 420 px at 1080p; never obscure the crosshair.
- Geode/rare rewards use world-space floating text (`+1 ct`) but are also logged to a transient feed so players who miss the world text can still understand what happened.

## 5. Tool hotbar

```text
[HANDS]
[1✊][2🪣][3▣][4🌪][5🎒][6🕸][7⌖][8◇][9↯]
```

- Show hotkey numerals/controller glyphs persistently in a top corner of each slot. This is a deliberate correction to the reference.
- Slots appear in fixed acquisition order; empty future slots remain hidden until previewed by onboarding or shop ownership. Selected slot is white/filled; others dark translucent.
- Label above hotbar shows current tool for 2.5 s after switching, then collapses to an icon-only state. Reappear when aiming at a use context or when tutorial mode is verbose.
- Support number keys, mouse wheel, controller D-pad/shoulder cycling, and a hold-LB radial tool selector. Rebind all.
- Each slot exposes three states: normal, unavailable-for-context, attention/new. `attention/new` clears after first successful use, not merely after purchase.
- The hotbar must not overlap the bag panel at 1280×800; scale to 80% and use two rows only if localization/accessibility scaling forces it.

## 6. Quest/objective feed and wayfinding

- Checklist rows use square checkbox, concise sentence-case text, and optional progress (`0/4`, `12/30`). Completion animates a check and collapses after 1.2 s.
- Copy formula: **verb + object + place/input**. Examples:
  - `Fill your bag`
  - `Sell your bag at the fence`
  - `Open the facet board and cut one facet`
  - `Buy the bucket at the black market`
  - `Hang one intake bell at the bell board`
  - `Deploy a swarm beacon with <RMB>`
  - `Open one chute row at the sluice board`
- Every active quest may bind a waypoint. Use a small diamond marker in world with distance and icon; when off-screen, clamp an arrow at screen edge. Allow per-quest pinning when multiple are active.
- First-time objectives should chain, not dump: movement/aim → collect → bag full → sell → earn carat → facet → buy next tool → use new tool. Later rooms repeat this pattern for geodes, tube lance, bells, swarm, and chutes.
- If player is idle or fails a hinted action for 20–30 s, escalate one level: text hint → waypoint highlight → short animated input ghost. Never spam.
- A tutorial verbosity option controls `FULL`, `NEW MECHANICS ONLY`, `OFF`; completed tutorials are stored in save data and resettable.

## 7. Black market and machine shops

### 7.1 Physical wall layout

```text
BLACK MARKET
[TOOLS      ] hand bucket suitcase vac backpack cargo launcher lance pointer
[BAGS       ] pouch satchel ... vault sack bullion bag ...
[HELPERS    ] phantom I/II/III ... drone I/II/III/IV ...
[AUTOMATION ] swarm II/III/IV (room-dependent)
```

- Preserve the pleasure of physical objects hanging in the world, but make wall sections readable at 8–12 m with category headers, consistent spacing, and original silhouettes.
- Price/state plaque colors must pass contrast: affordable gold, unaffordable coral/red, owned neutral gray, locked dim blue. Also use icon state, not color alone.
- Tooltip fields in strict order: item name, category stripe, primary effect delta, secondary effect/capacity delta, cost/current state, action or shortfall. Example:
  - `BUCKET`
  - `Dig 8 → 23 gems/sec`
  - `$4,200`
  - `<CLICK> BUY` or `NEED $2,932 MORE`
- Show comparisons against the player’s current upgraded stats, exactly as reference does, but calculate deterministically and expose rounding rules in a tooltip.
- Purchases trigger immediate multi-channel feedback: price debit ticker, object fly-to-player or rack state change, hotbar slot flash, one-shot sound, top-center new-tool banner, and contextual first-use quest.
- Add `PIN AS GOAL` on affordable/unaffordable items. Pinned items appear in quest overflow and as a small price progress chip when browsing away.
- Machine boards share the same interaction component as the market. When buying a bell/chute row, show a 1.5–2.5 s ghost path/area preview and a temporary stat projection (`will drain ≈320 gems/s`) before activation. After activation, point a camera-beat/waypoint to the affected cells so players do not ask whether anything happened.

## 8. FACETS board redesign

### 8.1 Interaction-mode wireframe

```text
┌──────────────────────────────────────────────────────────────────────────┐
│ [Q] THE VAULT   THE STRONGROOM   THE HOARD [R]                           │
│ [◆ 41 CARATS]                                  [NEXT ◆ IN 11,922 GEMS]  │
│                          FACETS                                          │
│                                                                          │
│   [gem stone] [gem stone] [gem stone] [gem stone] [gem stone]            │
│   HANDS 12/23 BUCKET 8/16 ...                                            │
│   [gem stone] [gem stone] [gem stone] [gem stone] [gem stone]            │
│                                                                          │
│ ┌──────────────────────────────────────────────────────────────────────┐ │
│ │ TIP IT OUT                                      COST 2 ◆             │ │
│ │ Fence a full bag in 3.00s → 2.71s                                    │ │
│ │ Effect: −10% fencing time • Stone: FENCE • Progress 7/24             │ │
│ │ [<CLICK> CUT] / [NEED 2 MORE CARATS] / [CUT]                         │ │
│ └──────────────────────────────────────────────────────────────────────┘ │
│ [ESC/Ⓑ CLOSE]                                  [FILTER: AFFORDABLE ▾]   │
└──────────────────────────────────────────────────────────────────────────┘
```

- Keep the reference’s light-board fantasy and gemstone shapes, but create original facet mesh/silhouette art. Do not reuse the reference layouts pixel-for-pixel.
- Every stone label uses explicit progress `cut/total`, not the ambiguous bare number. If content unlocks in rings, show locked sockets distinctly from available uncut sockets.
- Node states: uncut-affordable, uncut-unaffordable, cut, locked, hidden/unrevealed. Each uses shape, brightness, icon, and tooltip — not color alone.
- Hover/focus always previews effect before purchase. This is a hard acceptance criterion because the reference had a reported bug here.
- Bottom inspector contains exact current value, next value, delta percentage, cost, stone/category, and action. Long localized text wraps to two lines; if it still overflows, use compressed stat tokens rather than shrinking below minimum font size.
- Q/R cycles room tabs on keyboard; controller uses shoulder buttons. Tabs are accessible from any room, explicitly solving the “can't go back” confusion.
- Board interaction takes camera focus, disables tool firing, and leaves world simulation running in co-op. Solo may continue simulation because there is no combat threat. Esc/B/right-click closes.
- Add filters: `ALL`, `AFFORDABLE`, `UNCUT`, `TOOLS`, `ECONOMY`, `AUTOMATION`; optional `RECOMMENDED` highlight based on current bottleneck. Do not auto-spend.
- Performance target: opening board <100 ms locally; hover preview updates same frame; no hitching while hundreds of thousands of gems simulate.

## 9. Rare-gem case

- Physical 3×3 display remains in the lobby, with original plinths/silhouettes. Empty plaques show names as collection goals; filled slots display the unique gem and colored rim light.
- Collected rare gems deposit automatically, matching the reference’s good friction reduction. Immediately show a top-center buff card for **at least 6 seconds** and add it to a persistent inspectable log.
- Rare buff card format:
  - `STAR SAPPHIRE`
  - `Tools dig +15% faster`
  - `Added to the rare case`
- Hover/focus on a pedestal shows discovery state, permanent buff, where/room it was found, and flavor text. Empty slots may show a non-spoilery hint tier unlocked after the first rare.
- Full-case completion gets a unique celebration: case lighting sweep, sound sting, achievement/result toast, and permanent case plaque. Rewards must remain understandable if the player is looking away: queue a center-top recap and journal entry.

## 10. Onboarding and first-session flow

1. **First boot:** language grid → optional accessibility quick page (reduce flashing, outlines, UI scale, tutorial verbosity) → title.
2. **New vault:** 2–3 s original Bloodshot-generated establishing transition or lightweight in-engine camera sweep; never block input for more than 5 s.
3. Spawn facing the pit. If no input for 5 s, show movement/look hints one at a time.
4. Aim at gems: prompt `CLICK/RT GRAB`; first successful grab flashes bag count and `+N GEMS`.
5. At 80% bag fill, pre-teach: `Almost full — the fence buys your bag` with waypoint.
6. At full: center state and waypoint. Once at fence, show exact count/value/time and `E/A FENCE GEMS`.
7. After first sale: cash ticker, ledger breakdown, then quest to open/cut facet.
8. First facet: explain carats with a 2-line non-modal hint: `Carats are earned by stealing gems. Spend them here for permanent upgrades.`
9. First tool purchase: top-center key banner, persistent hotbar numeral, first-use microquest, then no repeated tutorial.
10. Later rooms use room-specific onboarding cards only on first encounter: geodes/cracking, cargo lift/return, intake bells, net launcher, tube lance, laser beacon, sluice chutes.

Rules: one hint at a time; dismiss after successful use; never repeat across sessions; tutorial off removes hints but not critical locked-state explanations.

## 11. Menu flow

```text
BOOT
 → LANGUAGE (first boot only)
 → ACCESSIBILITY QUICK START (first boot only, skippable)
 → TITLE
    ├─ CONTINUE (if save exists)
    ├─ NEW VAULT → overwrite/reset confirmation if save exists
    ├─ PLAY WITH FRIENDS → HOST / JOIN / INVITES → LOBBY → START
    ├─ LEADERBOARD
    ├─ OPTIONS
    ├─ CREDITS
    └─ QUIT

GAMEPLAY
 → ESC/START pause: RESUME / OPTIONS / TITLE / QUIT
 → room completion: SUMMARY → descend/continue
 → all rooms: RUN RESULTS → submit/view leaderboard → FREE ROAM / NEW VAULT / TITLE
```

- Loading screen includes room/objective-specific input tips and a deterministic progress indicator; no copyrighted loading art.
- Co-op lobby needs player list, ready states, host badge, invite/join code or Steam invite path, latency/status, shared-wallet explainer, and drop-in handling. No split-screen.
- Connection screens must include joining, reconnecting, host migration/failure, offline leaderboard unavailable, and retry/cancel states.
- Results screen: room/time, gems stolen, money earned, carats spent, rare gems found, crew size, personal bests, leaderboard rank if online, then clear next action.

## 12. Leaderboard

- Follow reference information architecture but improve density/state handling:
  - top-left title, `GLOBAL/FRIENDS` segmented control;
  - rows: rank, player/crew names, crew size, completion time;
  - right filters: Vault, Strongroom, Hoard, All Three; Solo/Co-op;
  - player row pinned/highlighted; `BACK` bottom-left.
- Required states: loading skeleton, empty/no entries, offline/error with retry, friends not signed in, submitting run, submission failed but cached.
- Times use `m:ss` under an hour and `h:mm:ss` beyond. Tie-break deterministically by earlier completion timestamp.
- Show filter selection and mode in the page title or row metadata so screenshots are unambiguous.

## 13. Feedback, juice, and comprehension

- Every successful action should respond in <100 ms locally with animation/audio/haptic cue; network-confirmed economy can reconcile afterward.
- Fencing/selling is the main dopamine beat: physical gem pour, progress bar `FENCING t count/total`, ledger lines filling, cash rolling upward, and final sound flourish. Do not cover the machine with a full-screen UI.
- Floating numeric feedback must be aggregated and culled: golden fistful/stuffed/rare events get world-space text; routine per-gem pickups only update HUD ticker.
- Achievement/quest toasts queue bottom-right, maximum two visible, 4–5 s each; critical progression cards (rare gems, room unlock) use top-center and do not overlap crosshair prompts.
- Error feedback always states the reason and next action: `Bag full — sell at fence`, `Need $26B more`, `No swarm beacon deployed — use <RMB>`, `Chute row already open`.
- Room completion deserves a strong transition: counter rollover, hatch/light reveal, summary card, descent prompt. Do not make the player discover progression only through ambiguous environment changes.

## 14. Controller support

Recommended default mapping, all rebindable:

| Action | Keyboard/mouse | Controller |
|---|---|---|
| Move / look | WASD / mouse | LS / RS |
| Primary tool | LMB | RT |
| Secondary/beacon | RMB | LT |
| Interact/confirm | E | A |
| Back/close | Esc/right-click | B |
| Pause | Esc | Start |
| Tool select | 1–9, wheel | D-pad, RB cycle, hold LB radial |
| Facets previous/next tab | Q/R | LB/RB while board open |
| Jump/up-down if applicable | Space/Ctrl | A/RS click or contextual prompt |

- Use Unity Input System action maps `Gameplay`, `Board`, `Menu`, `Lobby`, `Shared`. Prompt glyphs come from active control scheme and device, with graceful fallback text.
- Aim assist for small facet nodes, plaque buttons, and machine switches: light magnetism/friction within a narrow cone, never snap-to-target in the gem pit.
- Menus are fully navigable with directional input; world shopping remains crosshair-based because it fits the fantasy. Controller focus indicators must be visible and consistent.
- `USE` supports hold and toggle modes for continuous tools. Toggle mode must show `ACTIVE — press again to stop` to avoid confusion.
- Rumble/haptics: light ticks on collection batches, stronger pulses on purchase/facet/rare/room completion; intensity setting including off.

## 15. Accessibility, localization, and readability

- Baseline settings copied conceptually from reference: mouse/stick sensitivity, FOV, invert look, use hold/toggle, head bob, screen shake, volume buses, mute when unfocused, fullscreen/vsync/frame cap, screen effects, outlines, numbers scale, tutorial, reduce flashing, low spec, render scale.
- Required additions: remapping, UI scale 75–150%, subtitle/caption scaling for any voice/text callouts, colorblind-safe gem palette, high-contrast HUD, reduced particles, reduced camera motion, flashing intensity cap, hold-to-toggle conversion, autopause on focus loss, input glyph visibility.
- Gem identity uses color + shape + cut pattern + optional label. Bag composition, ledger, banners, walls, and gem models must use the same token system.
- Localization budget: design for 31+ languages, minimum 140% English text expansion, Cyrillic/CJK/Arabic validation, runtime locale switching, Smart Strings for plurals/gender/numbers, no baked-in text. Russian community screenshots show even short HUD strings can expand substantially.
- Minimum readable sizes at 1080p: body 20 px, prompts 24 px, major numbers 28–34 px, board inspector 24 px. UI scale multiplies rather than reflowing unpredictably.
- Contrast target WCAG AA for HUD text (4.5:1) against worst-case bright gem backgrounds. Use translucent backing plates and dynamic contrast, not bare white text.

## 16. Unity 7 / Bloodshot implementation guidance

- Use Unity 7 runtime UI Toolkit for HUD, menus, leaderboard, settings, and board overlays: UXML structure, USS theme, runtime data binding, Localization package Smart Strings, and vector/vector-like icons where possible.
- Use World Space panel renderers selectively for station plaques/tooltips/nameplates; keep the core HUD in screen space. Batch/pool repeated nameplate/tooltip elements.
- Put interaction copy and stats in data assets, not hard-coded UXML. Item definitions should expose id, room, category, cost curve, prerequisites, stat preview delegates, icon, input hints, and tutorial quest id.
- Central services: `HudState`, `InteractionPromptService`, `QuestService`, `EconomyFormattingService`, `InputGlyphService`, `ToastService`, `WaypointService`, `AccessibilitySettingsService`.
- Use Bloodshot only for original cinematic/loading/transition material and procedural motion-tests, not for copyrighted reference recreation or runtime-critical HUD. Runtime interaction must remain responsive in Unity even if cinematic content is absent.
- Build deterministic UI tests around golden data: affordability states, facet preview generation, localized overflow snapshots, controller glyph switching, quest sequencing, large-number formatting, and board tab navigation.

## 17. Highest-priority acceptance criteria

1. During a scripted chaotic endgame scene, a new player can identify bag fullness, sale destination, active input, quest destination, and automation state within three seconds in a silent video test.
2. No facet purchase can be made blindly: every node shows preview, cost, current/next value, and state before confirm, with zero lag under load.
3. Buying any bell/chute/automation shows both immediate world feedback and a readable projected/actual rate.
4. Rare-gem buffs remain readable for at least six seconds and are permanently inspectable in the case/journal.
5. Controller and keyboard prompts switch dynamically in gameplay, board, market, quests, and menus without hard-coded mouse terms.
6. Russian, Arabic, Simplified Chinese, and English HUD snapshots pass overflow/contrast checks at 1280×800 and 1920×1080.
7. The player can navigate from gameplay to leaderboard/options/facet tabs/room exits and back without a mouse.
8. Full-bag guidance is impossible to miss but does not obscure the crosshair for more than one short prompt cycle.
9. Shared-wallet co-op makes ownership/contribution understandable without adding four competing economy panels.
10. No UI asset, icon, animation, sound, text block, or layout is copied verbatim from the reference.
