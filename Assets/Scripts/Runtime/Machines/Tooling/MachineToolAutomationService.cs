#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Machines.Automation;

namespace StealEveryGem.Machines.Tooling
{
    /// <summary>
    /// Deterministic high-tier tool automation. The player lane supplies tool activation and chunk targets; this
    /// service owns cargo-net/net-launcher haul state, tube-lance routing, and laser-swarm extraction.
    /// </summary>
    public sealed partial class MachineToolAutomationService :
        IMachineToolAutomationService,
        ISaveSectionSource,
        IInitializableService,
        IFixedTickableService,
        IShutdownService
    {
        private const double CargoNetOutboundSeconds = 0.65;
        private const double NetLauncherOutboundSeconds = 0.35;
        private const double NetLauncherHaulSeconds = 0.65;
        private const long NetLauncherBaseBurstGemCount = 1450L;
        private const double CargoNetCooldownSeconds = 1.5;
        private const double ContinuousBatchSeconds = 0.25;
        private const double LaserSaleBatchSeconds = 1.0;

        private readonly ToolCatalog _toolCatalog;
        private readonly PlayerAutomationState[] _players;
        private readonly double[] _toolRateMultipliers;
        private readonly EventSubscription[] _subscriptions = new EventSubscription[1];

        private IEventBus? _events;
        private IGameClock? _clock;
        private IGemLedger? _ledger;
        private IInventoryService? _inventory;
        private IEconomyService? _economy;
        private IMachineAutomationService? _machines;
        private ITubePortLogistics? _tubePorts;
        private int _swarmTier = 1;
        private bool _dependenciesInitialized;

        public MachineToolAutomationService(GameCatalogSet catalogs)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _toolCatalog = catalogs.Tools;
            _players = new PlayerAutomationState[GameplayConstraints.MaxPlayers];
            for (int i = 0; i < _players.Length; i++)
            {
                _players[i] = new PlayerAutomationState();
            }

            _toolRateMultipliers = new double[16];
            for (int i = 0; i < _toolRateMultipliers.Length; i++)
            {
                _toolRateMultipliers[i] = 1.0;
            }
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            _clock = context.Clock;
            if (context.Services.TryResolve(out IGemLedger ledger))
            {
                _ledger = ledger;
            }
            if (context.Services.TryResolve(out IInventoryService inventory))
            {
                _inventory = inventory;
            }
            if (context.Services.TryResolve(out IEconomyService economy))
            {
                _economy = economy;
            }
            if (context.Services.TryResolve(out IMachineAutomationService machines))
            {
                _machines = machines;
            }
            if (context.Services.TryResolve(out ITubePortLogistics tubePorts))
            {
                _tubePorts = tubePorts;
            }
            _subscriptions[0] = context.Events.Subscribe<ActiveToolChangedEvent>(OnActiveToolChanged);
            _dependenciesInitialized = true;
        }

        public void FixedTick(FixedSimulationStep step)
        {
            if (!_dependenciesInitialized)
            {
                return;
            }

            for (int playerIndex = 0; playerIndex < _players.Length; playerIndex++)
            {
                PlayerAutomationState player = _players[playerIndex];
                ProcessNetTool(playerIndex, player.CargoNet, ToolId.CargoNet, step.DeltaTime);
                ProcessNetTool(playerIndex, player.NetLauncher, ToolId.NetLauncher, step.DeltaTime);
                ProcessTubeLance(playerIndex, player.TubeLance, step.DeltaTime);
                ProcessLaserSwarm(playerIndex, player.Laser, step.DeltaTime);
            }
        }

        public void Shutdown()
        {
            for (int i = 0; i < _subscriptions.Length; i++)
            {
                _subscriptions[i].Dispose();
            }
        }

        public void SetPlayerActiveTool(int playerIndex, ToolId tool)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerAutomationState player = _players[playerIndex];
            ToolId previous = player.ActiveTool;
            player.ActiveTool = tool;
            if (previous == tool)
            {
                return;
            }

            if (previous == ToolId.TubeLance && tool != ToolId.TubeLance)
            {
                if (player.TubeLance.IsConnected)
                {
                    player.TubeLance.IsConnected = false;
                    _events?.Publish(new TubeLanceConnectionChangedEvent(playerIndex, player.TubeLance.ConnectedPort, false, CurrentTickIndex));
                }

                player.TubeLance.IsExtractionHeld = false;
            }

            if (previous == ToolId.LaserPointer && tool != ToolId.LaserPointer)
            {
                player.Laser.IsActivelyPainted = false;
            }
        }

        public MachineOperationResult BeginCargoNetThrow(int playerIndex, GemChunkCoordinate target)
        {
            return BeginNetAction(playerIndex, ToolId.CargoNet, target);
        }

        public MachineOperationResult FireNetLauncher(int playerIndex, GemChunkCoordinate target)
        {
            return BeginNetAction(playerIndex, ToolId.NetLauncher, target);
        }

        public MachineOperationResult TryConnectTubeLance(int playerIndex, MachineInstanceId portId, float distanceToPort)
        {
            ValidatePlayerIndex(playerIndex);
            if (_players[playerIndex].ActiveTool != ToolId.TubeLance)
            {
                return MachineOperationResult.Failed("Tube lance is not the active tool.");
            }

            if (float.IsNaN(distanceToPort) || float.IsInfinity(distanceToPort) || distanceToPort < 0.0f)
            {
                return MachineOperationResult.Failed("Distance to tube port must be finite and non-negative.");
            }

            if (_tubePorts == null || !_tubePorts.IsTubePortUsable(portId))
            {
                return MachineOperationResult.Failed("Tube port is not usable.");
            }

            int upgradeLevel = 0;
            if (_machines != null)
            {
                MachineStateSnapshot portState;
                if (_machines.TryGetState(portId, out portState))
                {
                    upgradeLevel = portState.UpgradeLevel;
                }
            }

            float range = MachineAutomationTuning.GetTubeLanceConnectRange(upgradeLevel);
            if (distanceToPort > range)
            {
                return MachineOperationResult.Failed("Tube port is outside hose range.");
            }

            TubeLanceRuntime lance = _players[playerIndex].TubeLance;
            lance.IsConnected = true;
            lance.ConnectedPort = portId;
            _events?.Publish(new TubeLanceConnectionChangedEvent(playerIndex, portId, true, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult DisconnectTubeLance(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            TubeLanceRuntime lance = _players[playerIndex].TubeLance;
            if (!lance.IsConnected)
            {
                return MachineOperationResult.Failed("Tube lance is not connected.");
            }

            MachineInstanceId port = lance.ConnectedPort;
            lance.IsConnected = false;
            _events?.Publish(new TubeLanceConnectionChangedEvent(playerIndex, port, false, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult SetTubeLanceExtractionHeld(int playerIndex, bool isHeld)
        {
            ValidatePlayerIndex(playerIndex);
            if (_players[playerIndex].ActiveTool != ToolId.TubeLance)
            {
                return MachineOperationResult.Failed("Tube lance is not the active tool.");
            }

            _players[playerIndex].TubeLance.IsExtractionHeld = isHeld;
            return MachineOperationResult.Success;
        }

        public MachineOperationResult SetTubeLanceTarget(int playerIndex, GemChunkCoordinate target)
        {
            ValidatePlayerIndex(playerIndex);
            TubeLanceRuntime lance = _players[playerIndex].TubeLance;
            lance.HasTarget = true;
            lance.Target = target;
            return MachineOperationResult.Success;
        }

        public MachineOperationResult PaintLaserTarget(int playerIndex, GemChunkCoordinate target, float radius)
        {
            ValidatePlayerIndex(playerIndex);
            if (_players[playerIndex].ActiveTool != ToolId.LaserPointer)
            {
                return MachineOperationResult.Failed("Laser pointer is not the active tool.");
            }

            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0.0f)
            {
                return MachineOperationResult.Failed("Laser target radius must be finite and non-negative.");
            }

            LaserRuntime laser = _players[playerIndex].Laser;
            laser.HasTarget = true;
            laser.IsActivelyPainted = true;
            laser.Target = target;
            laser.Radius = radius;
            laser.LingerRemainingSeconds = MachineAutomationTuning.LaserLingerSeconds;
            _events?.Publish(new LaserTargetChangedEvent(playerIndex, target, radius, true, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult ClearLaserTarget(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            LaserRuntime laser = _players[playerIndex].Laser;
            if (!laser.HasTarget)
            {
                return MachineOperationResult.Failed("No laser target is active.");
            }

            laser.IsActivelyPainted = false;
            _events?.Publish(new LaserTargetChangedEvent(playerIndex, laser.Target, laser.Radius, false, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public SwarmExpansionQuote GetSwarmExpansionQuote()
        {
            int targetTier = _swarmTier + 1;
            if (targetTier > MachineAutomationTuning.LaserSwarmMaximumTier)
            {
                return new SwarmExpansionQuote(_swarmTier, _swarmTier, GetSwarmDroneCount(), -1L, string.Empty);
            }

            return new SwarmExpansionQuote(
                _swarmTier,
                targetTier,
                GetSwarmDroneCount(targetTier),
                MachineAutomationTuning.SwarmExpansionCostCents[targetTier - 1],
                MachineOfferIds.SwarmExpansion(targetTier));
        }

        public MachineOperationResult ApplyPurchasedSwarmExpansion(int targetTier)
        {
            if (targetTier != _swarmTier + 1 || targetTier > MachineAutomationTuning.LaserSwarmMaximumTier)
            {
                return MachineOperationResult.Failed("Swarm expansions must be applied sequentially; current tier is " + _swarmTier + ".");
            }

            int previous = _swarmTier;
            _swarmTier = targetTier;
            _events?.Publish(new SwarmExpansionChangedEvent(previous, targetTier, GetSwarmDroneCount(), CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryPurchaseSwarmExpansion(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            if (_economy == null)
            {
                return MachineOperationResult.Failed("Economy service is not registered.");
            }

            SwarmExpansionQuote quote = GetSwarmExpansionQuote();
            if (quote.IsAtMaximum)
            {
                return MachineOperationResult.Failed("Laser swarm is already fully expanded.");
            }

            ShopOffer offer;
            if (!_economy.TryGetOffer(quote.OfferId, out offer))
            {
                return MachineOperationResult.Failed("Missing economy offer '" + quote.OfferId + "'.");
            }

            PurchaseResult purchase = _economy.TryPurchase(quote.OfferId, playerIndex);
            if (!purchase.Completed)
            {
                return MachineOperationResult.Failed(string.IsNullOrEmpty(purchase.FailureReason) ? "Purchase failed." : purchase.FailureReason);
            }

            return ApplyPurchasedSwarmExpansion(quote.TargetTier);
        }

        public void SetToolRateMultiplier(ToolId tool, double multiplier)
        {
            if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "Tool rate multiplier must be finite and non-negative.");
            }

            int index = (int)tool;
            if (index >= 0 && index < _toolRateMultipliers.Length)
            {
                _toolRateMultipliers[index] = multiplier;
            }
        }

        public bool TryGetNetToolState(int playerIndex, ToolId tool, out NetToolStateSnapshot snapshot)
        {
            if (!MachineAutomationService.IsValidPlayerIndex(playerIndex) || (tool != ToolId.CargoNet && tool != ToolId.NetLauncher))
            {
                snapshot = null!;
                return false;
            }

            NetRuntime runtime = tool == ToolId.CargoNet ? _players[playerIndex].CargoNet : _players[playerIndex].NetLauncher;
            snapshot = new NetToolStateSnapshot
            {
                Stage = runtime.Stage,
                HasTarget = runtime.HasTarget,
                Target = runtime.Target,
                StageRemainingSeconds = GetNetStageRemaining(runtime, tool),
                CooldownRemainingSeconds = runtime.Stage == NetAutomationStage.Cooldown ? Math.Max(0.0, GetNetCooldownSeconds(tool) - runtime.StageElapsedSeconds) : 0.0,
                CarriedGemCount = runtime.Payload.TotalCount
            };
            return true;
        }

        public bool TryGetTubeLanceState(int playerIndex, out TubeLanceStateSnapshot snapshot)
        {
            if (!MachineAutomationService.IsValidPlayerIndex(playerIndex))
            {
                snapshot = null!;
                return false;
            }

            TubeLanceRuntime runtime = _players[playerIndex].TubeLance;
            snapshot = new TubeLanceStateSnapshot
            {
                IsConnected = runtime.IsConnected,
                ConnectedPort = runtime.ConnectedPort,
                IsExtractionHeld = runtime.IsExtractionHeld,
                NominalGemsPerSecond = GetTubeLanceRate(runtime),
                ConnectRange = GetTubeLanceConnectRange(runtime)
            };
            return true;
        }

        public bool TryGetLaserSwarmState(int playerIndex, out LaserSwarmStateSnapshot snapshot)
        {
            if (!MachineAutomationService.IsValidPlayerIndex(playerIndex))
            {
                snapshot = null!;
                return false;
            }

            LaserRuntime runtime = _players[playerIndex].Laser;
            snapshot = new LaserSwarmStateSnapshot
            {
                HasTarget = runtime.HasTarget,
                IsActivelyPainted = runtime.IsActivelyPainted,
                Target = runtime.Target,
                LingerRemainingSeconds = runtime.LingerRemainingSeconds,
                SwarmTier = _swarmTier,
                DroneCount = GetSwarmDroneCount(),
                NominalGemsPerSecond = GetLaserSwarmRate()
            };
            return true;
        }

        /// <summary>
        /// Exact aggregate payload held inside high-tier tool automation before it reaches a bag, tube port, or sale.
        /// Completed net hauls are intentionally excluded because their composition has already returned to the bag.
        /// </summary>
        public GemStack[] GetTotalQueuedPayloadComposition()
        {
            var total = new GemPayload();
            for (int i = 0; i < _players.Length; i++)
            {
                PlayerAutomationState player = _players[i];
                total.AddRange(player.CargoNet.Payload.Stacks);
                total.AddRange(player.NetLauncher.Payload.Stacks);
                total.AddRange(player.TubeLance.Hopper.Stacks);
                total.AddRange(player.Laser.Hopper.Stacks);
            }

            return total.ToArray();
        }

        private MachineOperationResult BeginNetAction(int playerIndex, ToolId tool, GemChunkCoordinate target)
        {
            ValidatePlayerIndex(playerIndex);
            if (_players[playerIndex].ActiveTool != tool)
            {
                return MachineOperationResult.Failed(tool + " is not the active tool.");
            }

            if (_ledger == null || _inventory == null)
            {
                return MachineOperationResult.Failed("Ledger or inventory service is not registered.");
            }

            NetRuntime runtime = tool == ToolId.CargoNet ? _players[playerIndex].CargoNet : _players[playerIndex].NetLauncher;
            if (runtime.Stage != NetAutomationStage.Idle)
            {
                return MachineOperationResult.Failed(tool + " is still recovering.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag) || bag.FreeCapacity <= 0L)
            {
                return MachineOperationResult.Failed("The player's bag is full.");
            }

            runtime.Stage = NetAutomationStage.Outbound;
            runtime.StageElapsedSeconds = 0.0;
            runtime.HasTarget = true;
            runtime.Target = target;
            runtime.Excavated = false;
            _events?.Publish(new NetThrowStartedEvent(playerIndex, tool, target, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        private void ProcessNetTool(int playerIndex, NetRuntime runtime, ToolId tool, double deltaTime)
        {
            if (runtime.Stage == NetAutomationStage.Idle)
            {
                return;
            }

            runtime.StageElapsedSeconds += deltaTime;
            if (runtime.Stage == NetAutomationStage.Outbound)
            {
                double outboundSeconds = tool == ToolId.CargoNet ? CargoNetOutboundSeconds : NetLauncherOutboundSeconds;
                if (runtime.StageElapsedSeconds >= outboundSeconds)
                {
                    ExcavateNetBurst(playerIndex, runtime, tool);
                    runtime.Stage = NetAutomationStage.Hauling;
                }

                return;
            }

            if (runtime.Stage == NetAutomationStage.Hauling)
            {
                double totalSeconds = GetNetOutboundSeconds(tool) + GetNetHaulSeconds(tool);
                if (runtime.StageElapsedSeconds < totalSeconds)
                {
                    return;
                }

                IInventoryBag bag;
                if (_inventory != null && _inventory.TryGetBag(playerIndex, out bag))
                {
                    FlushPayloadToBag(runtime.Payload, bag);
                }

                if (!runtime.Payload.IsEmpty)
                {
                    return;
                }

                GemStack[] delivered = runtime.LastHaul.ToArray();
                runtime.LastHaul.Clear();
                runtime.Stage = NetAutomationStage.Cooldown;
                runtime.StageElapsedSeconds = 0.0;
                if (delivered.Length > 0)
                {
                    _events?.Publish(new NetHaulCompletedEvent(playerIndex, tool, delivered, CurrentTickIndex));
                }

                return;
            }

            if (runtime.Stage == NetAutomationStage.Cooldown && runtime.StageElapsedSeconds >= GetNetCooldownSeconds(tool))
            {
                runtime.Stage = NetAutomationStage.Idle;
                runtime.StageElapsedSeconds = 0.0;
                runtime.HasTarget = false;
            }
        }

        private void ExcavateNetBurst(int playerIndex, NetRuntime runtime, ToolId tool)
        {
            if (runtime.Excavated || _ledger == null || _inventory == null)
            {
                return;
            }

            runtime.Excavated = true;
            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag))
            {
                return;
            }

            ToolDefinition definition;
            if (!_toolCatalog.TryGet(tool, out definition))
            {
                return;
            }

            long burst = tool == ToolId.CargoNet
                ? definition.BurstGemCount
                : NetLauncherBaseBurstGemCount;
            burst = (long)Math.Ceiling(burst * GetToolRateMultiplier(tool));
            long maximum = Math.Min(burst, bag.FreeCapacity);
            if (maximum <= 0L)
            {
                return;
            }

            GemExcavationResult? result = Excavate(
                runtime.Target,
                definition.EffectiveRadius,
                maximum,
                ExcavationMode.Volume,
                ExcavationSourceKind.PlayerTool,
                playerIndex,
                tool);
            if (result == null || result.ExtractedTotal <= 0L)
            {
                return;
            }

            runtime.Payload.AddRange(result.Extracted);
            runtime.LastHaul.CopyFrom(result.Extracted);
            _events?.Publish(new ToolAutomationProcessedGemsEvent(playerIndex, tool, GemCompositionUtility.CloneNonEmpty(result.Extracted), false, CurrentTickIndex));
        }

        private void ProcessTubeLance(int playerIndex, TubeLanceRuntime runtime, double deltaTime)
        {
            if (!runtime.IsExtractionHeld || _players[playerIndex].ActiveTool != ToolId.TubeLance || _ledger == null)
            {
                return;
            }

            if (runtime.IsConnected && (_tubePorts == null || !_tubePorts.IsTubePortUsable(runtime.ConnectedPort)))
            {
                runtime.IsConnected = false;
                _events?.Publish(new TubeLanceConnectionChangedEvent(playerIndex, runtime.ConnectedPort, false, CurrentTickIndex));
            }

            double rate = GetTubeLanceRate(runtime);
            if (rate <= 0.0)
            {
                return;
            }

            AccumulateContinuousProduction(ref runtime.ExtractionAccumulator, rate, deltaTime);
            runtime.BatchAccumulator += deltaTime;
            if (runtime.BatchAccumulator < ContinuousBatchSeconds)
            {
                return;
            }

            runtime.BatchAccumulator -= ContinuousBatchSeconds;
            long requested = (long)Math.Floor(runtime.ExtractionAccumulator);
            if (requested <= 0L)
            {
                return;
            }

            ToolDefinition definition;
            if (!_toolCatalog.TryGet(ToolId.TubeLance, out definition))
            {
                return;
            }

            long maximum = requested;
            IInventoryBag bag = null!;
            bool bypassesBag = runtime.IsConnected;
            if (!bypassesBag)
            {
                if (_inventory == null || !_inventory.TryGetBag(playerIndex, out bag))
                {
                    return;
                }

                long free = bag.FreeCapacity - runtime.Hopper.TotalCount;
                if (free <= 0L)
                {
                    return;
                }

                maximum = Math.Min(maximum, free);
            }
            else
            {
                long bufferCapacity = Math.Max(1000L, (long)Math.Ceiling(rate * 4.0));
                long bufferFree = bufferCapacity - runtime.Hopper.TotalCount;
                if (bufferFree <= 0L)
                {
                    return;
                }

                maximum = Math.Min(maximum, bufferFree);
            }

            if (!runtime.HasTarget)
            {
                return;
            }

            GemExcavationResult? result = Excavate(
                runtime.Target,
                definition.EffectiveRadius,
                maximum,
                ExcavationMode.Volume,
                ExcavationSourceKind.PlayerTool,
                playerIndex,
                ToolId.TubeLance);
            runtime.ExtractionAccumulator -= maximum;
            if (runtime.ExtractionAccumulator < 0.0)
            {
                runtime.ExtractionAccumulator = 0.0;
            }

            if (result == null || result.ExtractedTotal <= 0L)
            {
                return;
            }

            runtime.Hopper.AddRange(result.Extracted);
            _events?.Publish(new ToolAutomationProcessedGemsEvent(playerIndex, ToolId.TubeLance, GemCompositionUtility.CloneNonEmpty(result.Extracted), bypassesBag, CurrentTickIndex));
            if (bypassesBag)
            {
                FlushTubeLanceHopper(playerIndex, runtime);
            }
            else
            {
                FlushPayloadToBag(runtime.Hopper, bag);
            }
        }

        private void FlushTubeLanceHopper(int playerIndex, TubeLanceRuntime runtime)
        {
            if (runtime.Hopper.IsEmpty || !runtime.IsConnected || _tubePorts == null)
            {
                return;
            }

            GemStack[] payload = runtime.Hopper.ToArray();
            MachineOperationResult result = _tubePorts.TryRoutePayloadToTubePort(runtime.ConnectedPort, playerIndex, payload);
            if (result.Completed)
            {
                runtime.Hopper.Clear();
            }
        }

        private void ProcessLaserSwarm(int playerIndex, LaserRuntime runtime, double deltaTime)
        {
            if (!runtime.IsActivelyPainted && runtime.LingerRemainingSeconds > 0.0)
            {
                runtime.LingerRemainingSeconds = Math.Max(0.0, runtime.LingerRemainingSeconds - deltaTime);
            }

            bool painted = runtime.IsActivelyPainted && _players[playerIndex].ActiveTool == ToolId.LaserPointer;
            bool directed = runtime.HasTarget && (painted || runtime.LingerRemainingSeconds > 0.0);
            if (directed && _ledger != null)
            {
                double rate = GetLaserSwarmRate();
                AccumulateContinuousProduction(ref runtime.ExtractionAccumulator, rate, deltaTime);
                runtime.BatchAccumulator += deltaTime;
                if (runtime.BatchAccumulator >= ContinuousBatchSeconds)
                {
                    runtime.BatchAccumulator -= ContinuousBatchSeconds;
                    long requested = (long)Math.Floor(runtime.ExtractionAccumulator);
                    if (requested > 0L)
                    {
                        long bufferCapacity = Math.Max(1000L, (long)Math.Ceiling(rate * 4.0));
                        long maximum = Math.Min(requested, Math.Max(0L, bufferCapacity - runtime.Hopper.TotalCount));
                        if (maximum > 0L)
                        {
                            GemExcavationResult? result = Excavate(
                                runtime.Target,
                                runtime.Radius,
                                maximum,
                                ExcavationMode.Volume,
                                ExcavationSourceKind.Drone,
                                playerIndex,
                                ToolId.LaserPointer);
                            runtime.ExtractionAccumulator -= maximum;
                            if (runtime.ExtractionAccumulator < 0.0)
                            {
                                runtime.ExtractionAccumulator = 0.0;
                            }

                            if (result != null && result.ExtractedTotal > 0L)
                            {
                                runtime.Hopper.AddRange(result.Extracted);
                                _events?.Publish(new ToolAutomationProcessedGemsEvent(playerIndex, ToolId.LaserPointer, GemCompositionUtility.CloneNonEmpty(result.Extracted), true, CurrentTickIndex));
                            }
                        }
                    }
                }
            }

            runtime.SaleAccumulator += deltaTime;
            if (runtime.SaleAccumulator >= LaserSaleBatchSeconds)
            {
                runtime.SaleAccumulator -= LaserSaleBatchSeconds;
                FlushLaserPayload(playerIndex, runtime);
            }
        }

        private void FlushLaserPayload(int playerIndex, LaserRuntime runtime)
        {
            if (runtime.Hopper.IsEmpty || _economy == null)
            {
                return;
            }

            GemStack[] payload = runtime.Hopper.ToArray();
            SaleResult sale = _economy.FenceGems(playerIndex, payload);
            if (sale.Completed)
            {
                runtime.Hopper.Clear();
            }
        }

        private static void AccumulateContinuousProduction(ref double accumulator, double rate, double deltaTime)
        {
            if (rate <= 0.0 || deltaTime <= 0.0)
            {
                return;
            }

            double cap = Math.Max(1.0, rate * ContinuousBatchSeconds * 2.0);
            if (accumulator >= cap)
            {
                accumulator = cap;
                return;
            }

            accumulator = Math.Min(cap, accumulator + (rate * deltaTime));
        }

        private GemExcavationResult? Excavate(
            GemChunkCoordinate center,
            float radius,
            long maximumCount,
            ExcavationMode mode,
            ExcavationSourceKind sourceKind,
            int playerIndex,
            ToolId tool)
        {
            if (_ledger == null || maximumCount <= 0L)
            {
                return null;
            }

            var request = new GemExcavationRequest(center, radius, maximumCount, mode, sourceKind, playerIndex, tool);
            return _ledger.Excavate(request);
        }

        private void FlushPayloadToBag(GemPayload payload, IInventoryBag bag)
        {
            if (payload.IsEmpty)
            {
                return;
            }

            var remaining = new GemPayload();
            GemStack[] stacks = payload.ToArray();
            for (int i = 0; i < stacks.Length; i++)
            {
                GemTransferResult transfer = bag.Add(stacks[i], BagChangeReason.ExcavationDeposit);
                if (transfer.Rejected > 0L)
                {
                    remaining.Add(new GemStack(stacks[i].Gem, transfer.Rejected));
                }
            }

            payload.Clear();
            remaining.MoveAllTo(payload);
        }

        private double GetTubeLanceRate(TubeLanceRuntime runtime)
        {
            ToolDefinition definition;
            if (!_toolCatalog.TryGet(ToolId.TubeLance, out definition))
            {
                return 0.0;
            }

            double baseRate = definition.NominalBaseGemsPerSecond;
            if (runtime.IsConnected)
            {
                baseRate = Math.Max(baseRate, definition.UpgradedGemsPerSecond);
                int upgradeLevel = 0;
                if (_machines != null)
                {
                    MachineStateSnapshot portState;
                    if (_machines.TryGetState(runtime.ConnectedPort, out portState))
                    {
                        upgradeLevel = portState.UpgradeLevel;
                    }
                }

                baseRate *= 1.0 + (0.06 * upgradeLevel);
            }

            return baseRate * GetToolRateMultiplier(ToolId.TubeLance);
        }

        private float GetTubeLanceConnectRange(TubeLanceRuntime runtime)
        {
            int upgradeLevel = 0;
            if (runtime.IsConnected && _machines != null)
            {
                MachineStateSnapshot portState;
                if (_machines.TryGetState(runtime.ConnectedPort, out portState))
                {
                    upgradeLevel = portState.UpgradeLevel;
                }
            }

            return MachineAutomationTuning.GetTubeLanceConnectRange(upgradeLevel);
        }

        private double GetLaserSwarmRate()
        {
            ToolDefinition definition;
            if (!_toolCatalog.TryGet(ToolId.LaserPointer, out definition))
            {
                return 0.0;
            }

            double countScale = GetSwarmDroneCount() / (double)MachineAutomationTuning.LaserSwarmBaseDroneCount;
            return definition.NominalBaseGemsPerSecond * countScale * GetToolRateMultiplier(ToolId.LaserPointer);
        }

        private int GetSwarmDroneCount()
        {
            return GetSwarmDroneCount(_swarmTier);
        }

        private static int GetSwarmDroneCount(int tier)
        {
            int count = MachineAutomationTuning.LaserSwarmBaseDroneCount;
            for (int i = 1; i < tier; i++)
            {
                count *= 2;
            }

            return count;
        }

        private double GetToolRateMultiplier(ToolId tool)
        {
            int index = (int)tool;
            return index >= 0 && index < _toolRateMultipliers.Length ? _toolRateMultipliers[index] : 1.0;
        }

        private static double GetNetOutboundSeconds(ToolId tool)
        {
            return tool == ToolId.CargoNet ? CargoNetOutboundSeconds : NetLauncherOutboundSeconds;
        }

        private double GetNetHaulSeconds(ToolId tool)
        {
            if (tool == ToolId.NetLauncher)
            {
                return NetLauncherHaulSeconds;
            }

            ToolDefinition definition;
            if (_toolCatalog.TryGet(ToolId.CargoNet, out definition))
            {
                return Math.Max(0.5, definition.InteractionSeconds - CargoNetOutboundSeconds);
            }

            return 4.0;
        }

        private double GetNetCooldownSeconds(ToolId tool)
        {
            if (tool == ToolId.CargoNet)
            {
                return CargoNetCooldownSeconds;
            }

            ToolDefinition definition;
            return _toolCatalog.TryGet(ToolId.NetLauncher, out definition) ? Math.Max(0.25, definition.InteractionSeconds) : 1.0;
        }

        private double GetNetStageRemaining(NetRuntime runtime, ToolId tool)
        {
            if (runtime.Stage == NetAutomationStage.Outbound)
            {
                return Math.Max(0.0, GetNetOutboundSeconds(tool) - runtime.StageElapsedSeconds);
            }

            if (runtime.Stage == NetAutomationStage.Hauling)
            {
                return Math.Max(0.0, GetNetOutboundSeconds(tool) + GetNetHaulSeconds(tool) - runtime.StageElapsedSeconds);
            }

            if (runtime.Stage == NetAutomationStage.Cooldown)
            {
                return Math.Max(0.0, GetNetCooldownSeconds(tool) - runtime.StageElapsedSeconds);
            }

            return 0.0;
        }

        private void OnActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            SetPlayerActiveTool(eventData.PlayerIndex, eventData.ActiveTool);
        }

        private long CurrentTickIndex => _clock != null ? _clock.TickIndex : 0L;

        private static void ValidatePlayerIndex(int playerIndex)
        {
            if (!MachineAutomationService.IsValidPlayerIndex(playerIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }
        }

        private sealed class PlayerAutomationState
        {
            public ToolId ActiveTool = ToolId.BareHands;
            public readonly NetRuntime CargoNet = new NetRuntime();
            public readonly NetRuntime NetLauncher = new NetRuntime();
            public readonly TubeLanceRuntime TubeLance = new TubeLanceRuntime();
            public readonly LaserRuntime Laser = new LaserRuntime();
        }

        private sealed class NetRuntime
        {
            public NetAutomationStage Stage;
            public double StageElapsedSeconds;
            public bool HasTarget;
            public GemChunkCoordinate Target;
            public bool Excavated;
            public readonly GemPayload Payload = new GemPayload();
            public readonly GemPayload LastHaul = new GemPayload();
        }

        private sealed class TubeLanceRuntime
        {
            public bool IsConnected;
            public MachineInstanceId ConnectedPort;
            public bool IsExtractionHeld;
            public bool HasTarget;
            public GemChunkCoordinate Target;
            public double ExtractionAccumulator;
            public double BatchAccumulator;
            public readonly GemPayload Hopper = new GemPayload();
        }

        private sealed class LaserRuntime
        {
            public bool HasTarget;
            public bool IsActivelyPainted;
            public GemChunkCoordinate Target;
            public float Radius;
            public double LingerRemainingSeconds;
            public double ExtractionAccumulator;
            public double BatchAccumulator;
            public double SaleAccumulator;
            public readonly GemPayload Hopper = new GemPayload();
        }
    }
}
