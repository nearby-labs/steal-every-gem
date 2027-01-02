# UI/UX lane integration notes

Branch: `feature/ux-hud`
Base: `feature/core-foundation` (`4d16117`)
Runtime owner: `Assets/Scripts/Runtime/UI`

## Composition and startup

- `UiBootstrapModule` is a parameterless `[GameBootstrapModule]` at `BootstrapOrders.Presentation` (`1000`). Normal module discovery registers all UI services.
- `UiRuntimeBootstrapper` is only an isolation fallback: after scene load it creates a `GameBootstrapper` when none exists. Integrated scenes should still place/configure the authoritative `GameBootstrapper`; when present, the fallback does nothing.
- `UiSceneLifecycleService` creates the persistent runtime-generated uGUI root in interactive non-batch play. EditMode/batch tests do not spawn scene UI.
- UI observes foundation services/events/snapshots and does not own economy, inventory, progression, machine, or player rules.

## Required integration adapters

Register these before `GameRuntime` freezes the service registry if the corresponding feature must be functional:

1. `IGameFlowUiGateway` — required for New Vault, Continue, co-op, leaderboards, return-to-title, and authoritative pause integration. Without it, those actions are capability-disabled or report unavailable; only local pause and quit are enabled. No fake session/network behavior is substituted.
2. `IInteractionPromptSource` — required for exact hit-context prompts, live hold progress, custom input text, and urgent state. The fallback derives prompts from `IPlayerInteractionService`, but it cannot know the real ray hit or hold progress.
3. `IFacetCutCommandService` — required for FACETS purchase/cut commands. Without it the board remains inspectable but cut actions are disabled with an explicit integration message.
4. `IFacetPresentationProvider` — required for data-backed FACETS effect previews, values, lock state, and carat costs. Missing preview data intentionally makes a stone unavailable as `PREVIEW DATA REQUIRED`; the UI never allows blind purchase of an unknown upgrade.
5. `IShopOfferPresentationProvider` — recommended for black-market authored effect copy, ownership, and lock state. Purchase execution itself is already delegated to `IEconomyService.TryPurchase` by `ShopOfferInteractionTarget`.
6. `IRareGemPresentationProvider` — required for exact permanent rare-gem benefit text. The default provider supplies only canonical ordering, original display/flavor copy, and blank benefit text so unverified bonuses are not invented.
7. `IObjectivePresentationProvider` — optional display titles, waypoint IDs, and tutorial-hint flags for objective rows.
8. `IWaypointPresentationSource` — optional world-space objective wayfinding markers.
9. `IGemChunkWorldPositionProvider` — required for floating extraction-count text. The ledger coordinate is implementation-independent, so UI intentionally renders no guessed popup position when this adapter is absent.
10. Local-player toolbelt registration — UI resolves `IPlayerToolbelt` with `ResolveAll` and selects `PlayerIndex == 0` (falling back to the first registration). If the player lane only exposes a provider, integration must register the per-player toolbelt instances or a thin presentation facade in the service registry. Do not replace this with a singleton global toolbelt for multiplayer.

## Foundation services consumed read-only/observe-only

- HUD: `IEconomyService`, `IInventoryService`, `IGemLedger`, `IMachineAutomationService`, `IProgressionService`, `GemCatalog`.
- Hotbar: `IPlayerToolbelt`, `ToolCatalog`, wallet affordability from `IEconomyService`.
- Objectives/toasts: progression/economy/machine/facet/rare-gem events.
- Prompts: `IPlayerInteractionService` plus the exact prompt adapter above.
- Settings: UI owns only `ui.settings`; rendering/audio/player lanes should subscribe to `UiSettingsChangedEvent` and consume `UiSettingsSnapshot` values they implement.

## Black-market scene binding

Place `ShopOfferInteractionTarget` on each physical black-market plaque/prop and assign its `offerId` to the authoritative economy offer ID. The component implements `IInteractionTarget`; `Interact` calls `IEconomyService.TryPurchase`. It does not apply upgrade effects.

## Input and navigation

- The runtime root creates `EventSystem` + `InputSystemUIInputModule` and assigns default UI actions.
- Menus, settings rows, FACETS, and rare-case grids are selectable uGUI controls with explicit close/cancel handling.
- Hotbar cycling currently uses direct device polling for gamepad shoulders and Q/E; pause uses Start/Escape; FACETS uses F where appropriate. Central gameplay input actions should replace this polling when the player/input integration exposes the canonical action map.

## Research/contract corrections to resolve centrally

- Deep research indicates FACETS is best evidenced as three board pages (`10+6+4`, 20 stones, 416 total facets), while the foundation `VaultComplexDefinition` still says 2 boards × 10 stones. UI uses dynamic board indices and does not hard-code either count; integration must correct the data contract/catalog.
- Chamber completion should be fenced-ledger-based rather than excavation-only. UI displays the progression snapshot it is given and does not reinterpret completion.
- Rare-gem bonus names/effects are only partly verified. UI deliberately leaves default benefit text blank until progression/data supplies exact copy through `IRareGemPresentationProvider`.

## Validation status in this workspace

- `./Tools/unity_batch.sh compile` cannot start compilation on this VM: Unity exits 198 because the editor has no entitlement (`No valid Unity Editor license found`).
- License-free static compile validation used Unity 7's bundled dotnet/compiler, Unity reference assemblies, exact runtime/tests source, uGUI package source copied to `/tmp` with validation-only patches for inaccessible editor-internal bridge APIs, and minimal Input System API stubs. Result: **0 errors** for runtime and EditMode test sources.
- `Assets/Tests/EditMode/UI/UiPresentationLogicTests.cs` covers formatting, settings validation/versioning, pause clock restoration, toast queue/deduping, canonical rare slots, and text parsing. A license-free external dotnet harness executed all six tests successfully; they still need a licensed Unity EditMode run before release because editor licensing is unavailable here.
