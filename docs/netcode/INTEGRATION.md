# Co-op Netcode Integration

Lane branch: `feature/netcode-coop`
Runtime scope: `Assets/Scripts/Runtime/Netcode` / `StealEveryGem.Netcode`

This lane implements a four-player server-authoritative online co-op prototype on Unity Netcode for GameObjects (NGO). The transport boundary is thin; gameplay ordering, validation, compression, snapshots, ownership, and consistency checks are engine-independent C# systems that can be tested without NGO or Steam.

## Implemented systems

- **Authority model:** one authority (`CoopAuthorityCore`) owns vault extraction facts, bag/wallet mirrors, purchases, machine commands, player admission, action ordering, action dedupe, rate limiting, sequencing, and automation ownership. Remote clients submit versioned commands; they never mutate authoritative economy/ledger state locally.
- **Shared wallet / individual bags:** `FoundationCoopSimulationGateway` maps fixed player slots 0-3 to individual `IInventoryService` bags while economy operations use the foundation shared wallet. Roster/state replication carries per-player bag compositions and the shared wallet mirror.
- **Compressed extraction events:** `CompressedExcavationBatchCodec` structurally compresses contiguous exact extraction events using actor tables, varints/zig-zag values, tick deltas, millimeter radii, and a 15-bit gem mask. Individual gems are never networked. CRC-32 rejects corruption.
- **Client command path:** `CoopClientCommandCodec` covers extraction, tool select, fence bag, purchase, machine command, and automation claim/release. The session shell binds each remote command to the stable player key admitted on the same NGO connection.
- **Late join / reconnect snapshots:** `CoopSnapshotPackageBuilder` creates independently compressed/SHA-256-hashed blocks for metadata, roster, team economy, inventory, economy service, machine service, automation ownership, chamber summaries, and ledger chunk groups. `CoopSnapshotReassembler` validates fragments/hashes, `CoopSnapshotApplier` validates the entire package before restoring foundation state, and bitmap acks drive deterministic retransmission.
- **Event continuity across snapshot sync:** clients hold post-snapshot extraction events while fragments are transferring, restore the point-in-time snapshot first, then replay the buffered ordered events through `CoopReplicationClient` and continue digest validation.
- **Interest management:** `CoopInterestManager` assigns critical/high/medium/low/background priorities from fixed player zones with hysteresis. This controls timeliness/bandwidth order only; co-op has no hidden-information access control.
- **Phantom/drone ownership:** `AutomationOwnershipRegistry` assigns logical `Phantom` and `TransportDrone` units to stable player keys with authority epochs, deterministic leases, disconnect parking, reconnect restoration, and expiry. Machine commands and automation extraction for those units require live ownership.
- **Session shell:** `CoopSessionShell` plus `CoopNetcodeTransportAdapter` implement direct UDP host/server/client, hello/admission, snapshot transfer, sync completion, command ingress, event broadcast, checkpoints, and lightweight state updates through NGO named messages.
- **Loopback validation:** `CoopLoopbackHarness` runs authority, command codec, compressed event replication, checkpoint validation, and snapshot fragmentation/reassembly/apply in-process without Unity transport.
- **Platform constraints:** `ICoopPlatformServices` exposes exact capability states. Direct UDP and loopback work; Steam/UGS auth, lobby, invites, rich presence, relay, and host-migration services are explicitly unavailable when their packages/integrations are absent. Nothing fakes those features.

## Scene/composition integration

1. Create a co-op scene object with `NetworkManager`, `UnityTransport`, `CoopNetcodeTransportAdapter`, and `CoopSessionShell`. `RequireComponent` normally ensures the adapter/manager pair; assign the adapter reference in the shell inspector when possible.
2. Register foundation gameplay services before use: `IGemLedger`, `IInventoryService`, `IEconomyService`, and optionally `IMachineAutomationService`. `CoopNetcodeBootstrapModule` registers `ICoopSimulationGateway` as a `FoundationCoopSimulationGateway` adapter when the lane services exist. Central integration may instead construct gateways explicitly if server/client worlds need separate service instances.
3. Before starting a session call:

   ```csharp
   shell.Configure(serverGateway, clientGateway, platformServices, saveJsonSerializer, eventProjection);
   ```

   `serverGateway` is used by host/server authority. `clientGateway` is the local mirror restored by snapshots. `eventProjection` is owned by presentation/world lanes and must not mutate authoritative state.
4. Drive exactly one monotonic deterministic simulation tick through `shell.TickAuthority(serverTick)` from the fixed game clock. Do not pass wall-clock time and do not let Unity/NGO choose gameplay ordering.
5. Start one of:
   - `shell.HostDirect(runEpoch, runSeed, port)`
   - `shell.StartDedicatedServer(runEpoch, runSeed, port)`
   - `shell.ConnectDirect(address, port)`
6. Player/world movement lanes must call `shell.SetAuthorityPlayerZone(stableKey, zone)` on the authority when a player changes zone. This is the input to interest ordering.
7. Player input should call `shell.TryCreateExcavationCommand(...)` then `shell.SubmitCommand(...)`. Non-extraction commands can be constructed as `CoopClientCommand` and submitted through the same method. Progression/player lanes should register `ICoopToolOwnershipProvider`; without it the authority fail-closes every tool except `BareHands`.
8. Automation lanes must claim units before use with `ClaimAutomation`, release with `ReleaseAutomation`, and submit extraction through `CoopAuthorityCore.SubmitAutomationExcavation` on the authority. Player-mobile phantom/drone unit ids currently use `ChamberId.None` and indexes `0..5` by default.
9. Presentation lanes implement `ICoopEventProjection`:
   - `ApplyExcavationEvent` for exact compressed extraction facts/visual burst generation.
   - `ApplyCheckpoint` for consistency diagnostics/repair requests.
   - `ApplySnapshot` for late-join world/roster reconstruction.
10. UI lanes consume `CoopSessionShell.StateUpdated` for roster, individual bags, shared wallet mirror, and automation ownership. The update object is reused; copy any values that must persist.

## Protocol inventory

Named NGO messages are versioned and CRC-protected where applicable:

- `seg.coop.hello.v1` / `seg.coop.hello-result.v1`
- `seg.coop.client-command.v1`
- `seg.coop.command-response.v1`
- `seg.coop.excavation-batch.v1`
- `seg.coop.snapshot-manifest.v1`
- `seg.coop.snapshot-fragment.v1`
- `seg.coop.snapshot-ack.v1`
- `seg.coop.sync-complete.v1`
- `seg.coop.checkpoint.v1`
- `seg.coop.state-update.v1`

Stable identity is `CoopPlayerKey` (3-64 chars; letters/digits/`-`/`_`/`.`). Transport client ids, object ids, slots, and generated entity ids are not persistent identity. Slots are only fixed co-op bag/presentation indexes.

## Steam/UGS availability constraints

`Packages/manifest.json` in this branch does not include Steamworks.NET/Facepunch, Unity Authentication, Unity Lobby, Unity Relay, or Unity Multiplayer Services. Therefore this lane intentionally provides only:

- configured local stable development keys;
- direct UDP host/join;
- local loopback validation.

Unavailable until central integration adds those packages/providers:

- Steam auth tickets and platform-backed stable identity;
- Steam friend invites, lobbies, rich presence, achievements, and leaderboards;
- Unity Authentication/Lobby/Relay join codes and NAT traversal;
- service-managed host migration election/transfer.

`ConfiguredLocalCoopPlatformServices` is appropriate for LAN/development only. It is local trust, not authentication; do not use it for untrusted internet sessions.

## Foundation contract gaps central integration must resolve

These are integration requirements, not silently patched-over behavior:

1. **Atomic extraction/deposit is missing.** Foundation contracts do not provide one atomic transaction spanning ledger extraction and bag deposit. `FoundationCoopSimulationGateway` preflights exact free capacity and throws if downstream implementations violate the invariant, but a first-class transaction/rollback contract is still needed.
2. **Atomic fence/sale is missing.** Bag emptying and wallet credit are separate operations. The adapter compensates by restoring removed gems when sale fails and throws if restoration itself fails; economy/inventory should provide a transaction boundary.
3. **No ledger patch API for continuous client mirrors.** Clients restore exact ledger snapshots and receive exact extraction facts, but `IGemLedger` has no authoritative subtract/patch method to apply later extraction events into the client mirror. Until that exists, the server remains the only continuously exact ledger authority; client ledger state is a point-in-time mirror and client visuals use event facts/state updates.
4. **No per-chunk revision/hash metadata.** Foundation ledger snapshots do not expose per-chunk revisions/hashes or active/completed/unopened vault lifecycle state. Snapshot chunks are independently hashed by this lane, but checkpoint-targeted repair cannot compare foundation chunk revisions without a contract extension.
5. **Machine runtime delta replication is incomplete.** Late-join snapshots include `MachineAutomationSnapshot`, and ownership/state mirrors replicate. There is no incremental machine-state delta stream because foundation `MachineStateSnapshot` lacks detailed payload/open state and `MachineCommandType` lacks upgrade semantics. Machines lane integration should define exact delta events or expand the contract.
6. **Remote command responses are intentionally shallow.** `seg.coop.command-response.v1` carries kind/acceptance/failure/state revision (plus extraction action id) for UX acknowledgement; detailed persistent effects still reconstruct from extraction events, state updates, or snapshots rather than response history.
7. **Host migration is designed for but not implemented.** Run/authority epochs, stable keys, leases, and compressed snapshot packages are migration-compatible. Actual election/upload/restore requires Unity Authentication/Lobby/Relay/Multiplayer Services packages that are absent, so this lane does not fake migration.
8. **Checkpoint repair is detection-only.** Digest mismatch/local-behind states are reported to `ICoopEventProjection`; no targeted chunk repair request message exists yet because of the ledger metadata gap above.

## Validation performed in this lane

- License-free static compile of core/data/netcode runtime plus EditMode tests succeeded with Unity Mono Roslyn and Unity 7000 module references: exit 0.
- External managed harness result: 10/10 tests passed:
  1. compressed batch exact roundtrip and corruption rejection;
  2. out-of-order replay-window dedupe;
  3. stable-key reconnect adoption without slot/bag duplication;
  4. phantom/drone ownership park/reconnect/expiry;
  5. loopback extraction, compressed event replication, and checkpoint digest match;
  6. snapshot fragmentation/reassembly/ack/apply with exact ledger state;
  7. post-snapshot event hold-and-replay ordering;
  8. critical/interested snapshot block send ordering;
  9. command-response roundtrip and corruption rejection;
  10. fail-closed tool ownership validation and provider-approved tool selection.
- Unity batch compile was not runnable in this VM because the editor has no valid license/entitlement (`compile` exits 198 before compilation). NGO/UTP compile here used a temporary API-surface stub outside the repo, so a licensed Unity Editor compile and real multi-process NGO soak remain required.
- External Mono execution cannot validate native Unity behavior. Real PlayMode/Editor tests should run when a licensed editor is available.

## Operational notes and known limits

- Snapshot fragments default to 768 payload bytes and are sent reliable-fragmented-sequenced. `CoopNetworkConfig` exposes tick rates, rate limits, event budget, journal capacity, snapshot budgets, lease length, and interest hysteresis.
- Event/state encoding uses reusable buffers in steady-state broadcast paths. Snapshot construction intentionally allocates because join/reconnect is infrequent.
- The session shell does not use `Time.time`, `UnityEngine.Random`, or unseeded GUIDs for simulation state. Presentation seeds are derived from run seed plus event sequence.
- The event stream is reliable sequenced. The journal is bounded at 4096 events by default; a client missing events older than the retained journal requires resnapshot/resync.
- Snapshot transfer retransmission is conservative and tick-based, not yet adaptive to measured RTT/loss. A licensed network-emulator soak should tune `SnapshotFragmentsPerTick`, retransmit cadence, and compressed budgets. UTP maps the reliable named-message deliveries used here onto the same reliable pipeline, so large join transfers can head-of-line-delay extraction batches; cap in-flight fragments conservatively until a separate transport lane/pipeline is integrated.
- No reference-game art, audio, video, logos, or text assets are included in this lane.
