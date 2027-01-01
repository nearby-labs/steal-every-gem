# Massive Gem Representation — Production Brief

## 1. Verdict

Do **not** represent a vault as millions of persistent gem entities, rigid bodies, particles, or baked triangles. Treat each deposit as an **exact-count granular mass** whose hidden interior is data, not geometry, and whose visible surface is synthesized every frame in layers:

1. **Authoritative state:** chunked integer heightfield/volume columns storing gem counts by material type.
2. **Bulk/far rendering:** procedural aggregate surface meshes displaced and shaded from that data.
3. **Near rendering:** only the exposed top/side “shell” becomes procedural instanced gem geometry, compacted on GPU and drawn with indexed indirect instancing.
4. **Rare/showcase gems:** sparse explicit objects with real meshes/colliders, outside the mass representation until collected.
5. **Airborne/collected gems:** short-lived pooled objects or VFX particles, then converted back into exact count/state transitions.

This is the only architecture here that scales to the verified reference counts while preserving exact inventory/economy numbers and allowing digging.

## 2. Verified reference constraints

- Steam app 5601470 states vault scale milestones of **1,000,000**, **10,000,000**, and **100,000,000** gems and a total of **111,000,000**.
- Steam lists only **Windows 10 64-bit** as the minimum OS requirement and does not list GPU requirements; therefore we must define our own minimum GPU rather than infer one from the reference.
- The reference visual language is not physically exact gem simulation: densely packed stylized low-poly crystals form continuous fill surfaces, with visibly different size classes/colors and sparse larger/lode objects.
- Unity 7 direction is URP-centric. The official Unity multi-draw-indirect sample is conceptually valuable but targets Unity 6000.7-era packages and currently uses true MDI only on Vulkan/UGK, with a fallback path; it must not become a hard dependency.

## 3. Authoritative data model

### 3.1 Column grid

Use a vault-local regular Cartesian column grid.

Recommended initial constants, to be tuned by art direction:

- lateral pitch `p = 0.05 m` (valid range roughly 0.04–0.07 m),
- vertical quantum `q = 0.025 m`,
- chunk size `32 × 32` columns = 1024 columns/chunk = 1.6 m × 1.6 m at 5 cm pitch,
- fixed timestep for mass settling initially 10 Hz, quality-scaled 5–15 Hz.

Each column stores integer gem counts per material class plus cached volume height and flags. A compact MVP layout is:

```text
heightQuanta: uint16       // cached sum of type counts * vertical volume cost
typeCounts: uint8[5 or 8]  // exact inventory-bearing mass in this column
flags: uint8               // nonzero, wet/settled/boundary/debug bits
padding/alignment as required
```

Use `uint2`/manual packing or a 12/16-byte stride depending on the final type count and graphics API constraints. Do not expose this exact packing outside the mass-storage module; serialize through a versioned abstraction.

Height is volume height above the pit floor, not necessarily a physical gem count. Each gem type has a `verticalVolumeCost[type]` in quanta:

```text
heightQuanta(column) = sum(typeCounts[t] * verticalVolumeCost[t])
```

Large crystals therefore remove/produce more height per gem than pea-like gems. Their visual meshes may overlap neighboring columns; that is acceptable for this stylized densely packed look. Exact physical volume consistency is less important than exact inventory count and a convincing surface.

### 3.2 Type ordering and mixed columns

For MVP, use deterministic canonical stratification: type order inside a column is derived from material rank plus a stable hash, not stored per individual gem. Adjacent columns can differ strongly through low-frequency lode noise, producing rich spatial color variation without arbitrary per-column ordering metadata.

This is a deliberate approximation. It preserves exact type counts and economy, but not historical ordering of every indistinguishable gem. If art/gameplay later requires visibly interleaved mixed columns, upgrade the column representation to fixed-size run-length layers, for example up to four `(type,count)` runs per column, while merging hidden runs when the run budget overflows.

### 3.3 Memory scale

Memory depends on surface area and pitch, not directly on gem count. At 8 bytes/column, approximate storage per copy is:

| design example | columns | one copy |
|---|---:|---:|
| 20 m × 12 m vault at 5 cm | 96,000 | 0.77 MB |
| 50 m × 30 m strongroom at 5 cm | 600,000 | 4.8 MB |
| 80 m × 50 m hoard at 5 cm | 1,600,000 | 12.8 MB |

These dimensions are design examples, not verified reference dimensions. Even with CPU state, GPU-visible state, and transient double buffering, the largest example remains tens of megabytes rather than gigabytes. If the stride becomes 16 bytes, double these numbers. This is vastly better than even 16 bytes per individual gem: 100M gems × 16 B would be 1.6 GB before mesh, render, physics, or gameplay overhead.

### 3.4 Exact accounting

Maintain:

- global counts by type,
- per-chunk counts by type for UI queries and network deltas,
- per-column counts by type,
- transaction log entries for collection/digging operations when networking or replays need them.

Every transfer is an integer pop/push. A collection destroys mass from the world and adds inventory; an avalanche moves mass without changing world totals. Automated property tests must assert conservation except across explicitly recorded collection/spawn transactions.

## 4. Granular physics approximation

Use a heightfield cellular-automaton / shallow-granular relaxation model, not rigid bodies.

### MVP rules

- Fixed-tick CPU simulation using Burst jobs.
- Active-wavefront scheduling: dirty columns activate their chunk and immediate neighbors; sleeping chunks cost almost nothing.
- 4-neighbor relaxation initially; upgrade to 8 neighbors if diagonal artifacts are visible.
- If neighbor height difference exceeds a type-dependent talus threshold, move a small integer number of top gems downslope.
- Limit transferred volume per column per tick to avoid oscillation and tunneling.
- Use deterministic ordering/randomization per tick so piles do not directionally bias.
- Stop chunks when transferred volume/energy falls below a threshold.
- Walls/bounds clamp or absorb transfers.

Because one column represents many gems but the grid is only hundreds of thousands to millions of columns, CPU simulation is practical. A full-field pass over even 1.6M packed columns is only tens of megabytes of memory traffic; wavefront activation should make the normal cost much lower. Do not make GPU simulation authoritative in MVP. GPU avalanche simulation is an optimization option only after CPU profiling proves a need.

### Interaction model

- Player/vehicle collision uses a dynamic aggregate collision surface derived from the heightfield, not individual gems.
- Hand pickup raycasts procedural shell instances approximately using oriented bounds reconstructed from deterministic instance data.
- Vacuum/net/scoop operations query affected columns and pop exact integer gems.
- Loose airborne gems are pooled lightweight visual/physics objects. On settling, either collect them or merge their counts back into the mass field; never let their count grow unbounded.
- Rare/showcase gems use normal rigid bodies or scripted motion while loose.

### Hard design boundary

A heightfield cannot represent caves, overhangs, vertical shafts, or multiple separated surfaces in the same x/z column. Do not promise those for MVP. If they become essential, use a hybrid sparse-voxel region only around player-made excavations; do not replace the global heightfield.

## 5. Rendering architecture

### 5.1 Layered visual representation

**Interior and far field — aggregate surface**
- Render static regular-grid patch meshes per chunk or cluster.
- Vertex shader/compute displacement reads the column height buffer; no CPU mesh rebuild for ordinary digging.
- Use lower-resolution meshes with distance: near 1 vertex/column, mid 1 per 2×2 columns, far 1 per 4×4 or coarser.
- Use skirts or crack filling at LOD boundaries.
- Procedurally shade microcrystalline color variation, glitter, normals, roughness, and type/lode patterns from stable hashes and column data.
- This layer is always present, including beneath instanced shell gems, so holes never reveal voids.

**Near field — exposed shell instances**
- Shell means the top gem plus a small number of gems exposed down steep height discontinuities.
- Emit instances procedurally from column state; position, orientation, scale, color, and shape variation derive from stable hashes.
- Cap shell depth per column, initially 1–4 gems depending on slope and quality tier.
- Typical close-detail radius 6–10 m. Beyond that the aggregate surface takes over.
- Use screen-size/LOD transitions and ordered-dither crossfade to avoid popping.

**Sparse hero/lode gems**
- Explicit mesh objects for large rare gems, quest items, tagged objects, and anything needing precise independent collision.
- Register them separately in gameplay/serialization; do not double-count them in mass columns.

**Transient motion**
- Vacuum streams, scoop spray, bouncing spills, and collection bursts use pooled meshes or VFX particles with strict caps.
- These are visual proxies for transactions, not persistent inventory objects.

### 5.2 GPU-driven shell pipeline

Implement a URP `ScriptableRendererFeature` / render pass with this flow once per camera or per shared prepass when possible:

1. CPU determines chunks intersecting camera frustum and shell-detail radius. This is cheap because there are only hundreds/thousands of chunks.
2. CPU writes a small visible-chunk metadata buffer; it does not iterate individual gems.
3. Compute shader scans columns in those chunks, reads heights/neighbors/type counts, emits only visible shell gems into append buffers.
4. Compute shader atomically increments per-draw instance counters.
5. A finalize compute pass writes indexed indirect argument records.
6. Draw a small number of shape/material/LOD combinations using indexed instanced indirect drawing.
7. Vertex shader reconstructs world transform and variation from compact instance records.

Use global compaction rather than one indirect draw per chunk. Since there are only a handful of shape/LOD combinations, MDI is optional. The official Unity MDI sample demonstrates the important pieces—compute culling/LOD, atomic append, indirect args, count-buffer path, fallback path, unsafe/native RenderGraph integration—but the production design should not require true multi-draw-indirect.

A compact first instance record can be 16 bytes:

```text
float3 vaultLocalOrWorldPosition; // 12 bytes
uint packedTypeShapeSeedFlags;    // 4 bytes
```

At 250k live shell instances this is only 4 MB per append buffer before indirect args and alignment. Optimize to quantized records later only if profiling justifies it.

### 5.3 LOD and polygon budget

Suggested starting budgets, all subject to hardware validation:

| tier | shell instances | gem triangle mix | intent |
|---|---:|---:|---|
| Low | 25k–75k | mostly 20–60 tris | integrated/old discrete GPU |
| Medium | 100k–250k | 40–100 tris | mainstream 1080p |
| High | 250k–500k cap | close 100–250 tris, mid much lower | high-end/cinematic |

Do not multiply the cap by the highest triangle count: use distance-dependent LOD. LOD0 should be limited to the immediate interaction radius; LOD1/impostor-like simplification covers most shell instances. The aggregate shader carries far detail.

The Unity sample’s measured scene is evidence that GPU culling/LOD can remove most work, but its exact percentage results are for grassland rendering, not gems; treat them as directional only.

### 5.4 URP integration risks

Use `BeforeRenderingOpaques` or `AfterRenderingPrePasses` for opaque gem geometry after validation. The official sample warns that the shadow map is not reliably bound in its custom indirect pass and samples only the main light without shadows. This is a critical production spike:

- test direct-light shadow sampling in Unity 7 URP custom indirect passes,
- test depth prepass interaction and correct occlusion against environment/player geometry,
- test shadow-caster generation for instanced indirect shell gems,
- if full shadow integration is unavailable, use a deliberate stylized approximation: aggregate self-shadowing/AO plus blob/contact shadows and limited caster radius.

Check `SystemInfo.supportsComputeShaders`, `SystemInfo.supportsIndirectArgumentsBuffer`, graphics-device type, and maximum buffer sizes at startup. Indirect-draw APIs have no automatic fallback when unsupported. Define and enforce a minimum GPU/feature tier; optionally provide a CPU-emitted reduced-instance fallback rather than a fully different game.

## 6. Digging and collection update path

Canonical operation flow:

```text
tool input
  → raycast/heightfield/collision query
  → build integer mass transaction
  → apply to authoritative column data
  → update exact inventory/economy totals
  → mark affected columns/chunks dirty
  → activate avalanche wavefront
  → refresh dependent collision/render metadata
  → GPU reads updated state next frame
```

Tool-specific recommendations:

- **Vacuum:** continuous integer gems-per-second budget with fractional carry. Process nearby columns in deterministic weighted order so edge erosion looks organic.
- **Net/scoop:** swept-volume query converted to integer gem pops through per-type volume costs. Use a remainder accumulator so repeated sweeps neither gain nor lose mass statistically.
- **Hand/magpie pickup:** reconstruct only nearby procedural shell instances and raycast their oriented approximation bounds; hero gems use real colliders.
- **Laser/marker/drone:** operate on sparse explicit targets or set gameplay metadata; do not mutate mass state except through explicit collection transactions.

## 7. Save/load and networking

Save versioned compressed chunk data, omitting chunks identical to deterministic initial generation where practical. Raw hoard-scale column data is only tens of megabytes before compression and should shrink substantially because large regions become empty, flat, or unchanged. Validate real compression ratios rather than promising a number.

For co-op, align with the networking subagent's server-authoritative design:

- host/server owns authoritative integer mass state,
- clients send tool intents, not direct column edits,
- never replicate individual gems; replicate ordered deterministic extraction/transfer events plus compact baseline chunk fragments for late join/reconnect/resync,
- compress chunk snapshots and prioritize nearby/active chunks,
- use exact integer transaction IDs for conservation auditing,
- maintain the invariant `generated = remaining + loose/machine buffers + player bags + fenced`,
- design packetization around the verified Netcode constraints in the shared phase notes: RPCs must fit one packet, fixed-list RPC payloads cap at 1024 elements, transport MTU is roughly 1400 bytes, and host-migration snapshots have a hard 10 MiB limit.

## 8. Performance validation plan

Build synthetic validation scenes before integrating the rest of the game:

1. flat full hoard,
2. deep vertical excavation,
3. steep avalanche slope,
4. mixed-size/lode field,
5. heavy vacuum plus continuous avalanche,
6. balcony/far view and close-up first-person sweep.

Required telemetry:

- CPU mass simulation ms average/spike,
- render CPU submit ms,
- GPU aggregate pass ms,
- GPU shell compute ms,
- GPU shell raster ms,
- visible chunks/columns,
- emitted shell instances by LOD,
- triangle count,
- indirect draw count,
- heightfield/GPU buffer memory,
- dirty/active chunk count,
- avalanche energy and settling latency,
- exact count conservation.

Initial engineering budgets for mainstream 1080p/60, not verified hardware facts:

- mass simulation under 1 ms average and under 2 ms spike on a modern 6-core CPU,
- shell compute plus indirect submission under 1 ms CPU-side,
- gem GPU work under roughly 4 ms on high tier, scaling down by quality,
- fewer than 50 gem-related draws in normal play,
- mass/heightfield persistent memory under 64 MB for the largest designed hoard,
- shell instance buffers under 32 MB,
- zero count drift in automated soak tests.

Use Unity Profiler, FrameTimingManager, RenderDoc/PIX or vendor tools on real GPUs. This research VM has no GPU, so no runtime performance claim has been validated here.

## 9. MVP-to-final implementation path

### Phase 0 — rendering feasibility spike

- In Unity 7/URP, create a custom RenderGraph/unsafe pass that dispatches compute, appends instances, writes indirect args, and draws indexed instanced meshes.
- Validate lighting, depth, shadows, shadows casters, opaque ordering, and GPU feature detection.
- Use one static test volume and one gem mesh. Do not build gameplay first.
- Decision gate: if shadows/lighting cannot reach acceptable quality, choose the stylized lighting approximation before investing in content.

### Phase 1 — authoritative mass MVP

- Implement column/chunk storage, exact counts, deterministic initial generation, serialization, and conservation tests.
- Implement fixed-tick avalanche wavefront and heightfield collision queries.
- Visualize with debug colors/aggregate mesh only.

### Phase 2 — convincing digging MVP

- Add aggregate displacement/shading and near shell instancing.
- Implement vacuum and hand pickup transactions.
- Add stable procedural variation and LOD crossfade.
- Validate 1M/10M/100M-count scenarios using generated test vaults.

### Phase 3 — production quality

- Add material-specific gem mesh sets, talus angles, visual scale/volume costs, lode generation, mixed colors, sparkles, normal detail, contact shadowing, and hero/lode objects.
- Add pooled loose-gem motion and VFX collection streams.
- Optimize memory packing, chunk cluster LOD, occlusion/Hi-Z culling if needed, and network replication.
- Build automated performance scenes and hardware-tier quality presets.

### Phase 4 — final polish/integration

- Tune art-directed density and scale against the reference experience without copying assets.
- Use Bloodshot only for offline/procedural cinematic or pre-rendered marketing/visual assets; do not use it as the realtime mass-gem renderer.
- Optimize for loading, save migration, multiplayer determinism, accessibility/quality scaling, and capture performance.

## 10. Explicitly rejected approaches

- **One GameObject/entity/rigid body per gem:** memory, CPU, physics, and draw overhead impossible at 100M.
- **Persistent particle per gem:** particles are transient visual primitives, not an exact authoritative economy representation.
- **Bake the entire pile into static meshes:** impossible to update locally for digging and wasteful for hidden interior geometry.
- **Render all surface gems as individual triangles at all distances:** microtriangle raster cost and memory bandwidth explode; aggregate shading is visually superior at distance.
- **GPU-only authoritative simulation in MVP:** complicates exact accounting, networking, save/load, debugging, and gameplay transactions.
- **Hard dependency on Unity MDI sample/UGK/Vulkan:** useful reference implementation, but platform support and Unity 7 migration risk are unacceptable as a core dependency.

## 11. Primary technical sources

- Steam app 5601470 page/API and locally saved API response `/home/ubuntu/steam5601470.json`.
- Steam media/contact sheets under `/home/ubuntu/research/steam_media/`.
- Unity MDI sample: https://github.com/Unity-Technologies/mdi-sample; local research clone `/home/ubuntu/repos/unity-mdi-sample-research`.
- Unity 7000 URP injection-point documentation: https://docs.unity.com/en-us/engine/7000.0/manual/render-pipelines/universal-render-pipeline/customizing-urp/inject-a-render-pass/custom-pass-injection-points
- Unity 7000 `SystemInfo.supportsIndirectArgumentsBuffer`, `SystemInfo.maxGraphicsBufferSize`, and `GraphicsBuffer.Target` scripting documentation.
