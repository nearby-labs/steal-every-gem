#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Testing.Commands;
using StealEveryGem.Testing.Invariants;
using StealEveryGem.Testing.Snapshots;

namespace StealEveryGem.Testing.FastForward
{
    /// <summary>
    /// Headless deterministic fast-forward driver for a dedicated GameRuntime instance. The runner seeds the root
    /// random stream, forces time scale to one, executes stable time-scheduled commands before the fixed step whose
    /// end reaches their timestamp, validates invariants at completion, and emits a canonical state digest.
    /// It deliberately does not restore simulation state; callers that need isolation should construct a fresh
    /// runtime per replay or restore a save snapshot explicitly.
    /// </summary>
    public sealed class FastForwardSimulation : IFastForwardSimulation
    {
        private readonly GameRuntime _runtime;
        private readonly SimulationCommandDispatcher _dispatcher;
        private readonly SimulationStateSnapshotter _snapshotter;
        private readonly SimulationInvariantValidator _invariantValidator;

        public FastForwardSimulation(
            GameRuntime runtime,
            SimulationCommandDispatcher dispatcher,
            SimulationStateSnapshotter snapshotter,
            SimulationInvariantValidator invariantValidator)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _snapshotter = snapshotter ?? throw new ArgumentNullException(nameof(snapshotter));
            _invariantValidator = invariantValidator ?? throw new ArgumentNullException(nameof(invariantValidator));
        }

        public FastForwardResult Run(FastForwardRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!_runtime.IsStarted)
            {
                throw new InvalidOperationException("Fast-forward requires an initialized and started GameRuntime.");
            }

            long startTicks = _runtime.Clock.TickIndex;
            long startFixedSteps = _runtime.Clock.FixedStepIndex;
            double startTime = _runtime.Clock.ScaledTime;
            double endTime = startTime + request.DurationSeconds;
            long gemsExcavated = 0L;
            long gemsFenced = 0L;
            long saleCents = 0L;
            bool firstSale = false;
            bool firstPurchase = false;
            bool chamberEmptied = false;
            ChamberId furthestChamber = GetInitialFurthestChamber();
            FastForwardTerminationReason termination = FastForwardTerminationReason.CompletedDuration;
            string errorMessage = string.Empty;
            string digest = string.Empty;

            var subscriptions = new List<EventSubscription>(8)
            {
                _runtime.EventBus.Subscribe<GemsExcavatedEvent>(evt =>
                {
                    if (evt.Result != null)
                    {
                        gemsExcavated = checked(gemsExcavated + evt.Result.ExtractedTotal);
                    }
                }),
                _runtime.EventBus.Subscribe<GemsFencedEvent>(evt =>
                {
                    if (evt.Result != null && evt.Result.Completed && evt.Result.Quote != null)
                    {
                        firstSale = true;
                        gemsFenced = checked(gemsFenced + evt.Result.Quote.TotalGemCount);
                        saleCents = checked(saleCents + evt.Result.Quote.TotalCents);
                    }
                }),
                _runtime.EventBus.Subscribe<PurchaseCompletedEvent>(evt =>
                {
                    if (evt.Result != null && evt.Result.Completed)
                    {
                        firstPurchase = true;
                    }
                }),
                _runtime.EventBus.Subscribe<ChamberEmptiedEvent>(_ => chamberEmptied = true),
                _runtime.EventBus.Subscribe<HatchOpenedEvent>(evt =>
                {
                    if ((int)evt.DestinationChamber > (int)furthestChamber)
                    {
                        furthestChamber = evt.DestinationChamber;
                    }
                }),
                _runtime.EventBus.Subscribe<ChamberUnlockedEvent>(evt =>
                {
                    if ((int)evt.Chamber > (int)furthestChamber)
                    {
                        furthestChamber = evt.Chamber;
                    }
                })
            };

            try
            {
                _runtime.Random.SetState(request.Seed);
                _runtime.Clock.SetTimeScale(1.0);
                var queue = new ScheduledSimulationCommandQueue(request.Commands);

                if (!ExecuteDueCommands(queue, 0.0, startTime, request.Seed, ref termination, ref errorMessage))
                {
                    // The failure state has already been captured in termination/errorMessage.
                }

                while (termination == FastForwardTerminationReason.CompletedDuration)
                {
                    double elapsedBeforeTick = _runtime.Clock.ScaledTime - startTime;
                    if (elapsedBeforeTick >= request.DurationSeconds)
                    {
                        break;
                    }

                    if (_runtime.Clock.FixedStepIndex - startFixedSteps >= request.MaxSteps ||
                        _runtime.Clock.TickIndex - startTicks >= request.MaxSteps)
                    {
                        termination = FastForwardTerminationReason.MaxStepsReached;
                        break;
                    }

                    double horizon = Math.Min(elapsedBeforeTick + request.FixedDeltaTime, request.DurationSeconds);
                    if (!ExecuteDueCommands(queue, horizon, startTime, request.Seed, ref termination, ref errorMessage))
                    {
                        break;
                    }

                    _runtime.Tick(request.FixedDeltaTime);

                    if (HasStopCondition(request.StopConditions, firstSale, firstPurchase, chamberEmptied))
                    {
                        termination = FastForwardTerminationReason.StopConditionReached;
                        break;
                    }

                    if (_runtime.Clock.ScaledTime >= endTime)
                    {
                        break;
                    }
                }

                if (termination != FastForwardTerminationReason.Error)
                {
                    InvariantValidationReport invariantReport = _invariantValidator.Validate();
                    if (!invariantReport.Passed)
                    {
                        termination = FastForwardTerminationReason.ValidationFailed;
                        errorMessage = invariantReport.FirstViolation;
                    }
                }

                digest = _snapshotter.CaptureDigest(_runtime.Services);
            }
            catch (Exception ex)
            {
                termination = FastForwardTerminationReason.Error;
                errorMessage = ex.GetType().Name + ": " + ex.Message;
                if (string.IsNullOrEmpty(digest))
                {
                    digest = TryCaptureDigest();
                }
            }
            finally
            {
                for (int i = 0; i < subscriptions.Count; i++)
                {
                    subscriptions[i].Dispose();
                }
            }

            long dollarCents = ResolveDollarCents(saleCents);
            var result = new FastForwardResult(
                termination,
                Math.Max(0.0, _runtime.Clock.ScaledTime - startTime),
                _runtime.Clock.TickIndex - startTicks,
                _runtime.Clock.FixedStepIndex - startFixedSteps,
                gemsExcavated,
                gemsFenced,
                dollarCents,
                furthestChamber,
                digest,
                errorMessage);

            try
            {
                _runtime.EventBus.Publish(new FastForwardCompletedEvent(result));
            }
            catch (Exception ex)
            {
                return new FastForwardResult(
                    FastForwardTerminationReason.Error,
                    result.ElapsedSeconds,
                    result.TicksAdvanced,
                    result.FixedStepsAdvanced,
                    result.GemsExcavated,
                    result.GemsFenced,
                    result.DollarCents,
                    result.FurthestChamber,
                    result.DeterministicDigest,
                    "FastForwardCompletedEvent subscriber failed: " + ex.Message);
            }

            return result;
        }

        private bool ExecuteDueCommands(
            ScheduledSimulationCommandQueue queue,
            double horizonTime,
            double runStartTime,
            ulong seed,
            ref FastForwardTerminationReason termination,
            ref string errorMessage)
        {
            ScheduledSimulationCommand command;
            while (queue.TryPeekDue(horizonTime, out command))
            {
                queue.DequeueDue(horizonTime);
                var context = new SimulationCommandContext(
                    _runtime.Services,
                    _runtime.EventBus,
                    _runtime.Clock,
                    _runtime.Random,
                    _runtime.Services.Resolve<ISaveJsonSerializer>(),
                    seed,
                    _runtime.Clock.ScaledTime - runStartTime);
                SimulationCommandResult result = _dispatcher.Execute(command, context);
                if (result.IsError)
                {
                    termination = FastForwardTerminationReason.Error;
                    errorMessage = "Command '" + command.Verb + "' at t=" + command.AtTime + " failed: " + result.Message;
                    return false;
                }
            }

            return true;
        }

        private static bool HasStopCondition(
            FastForwardStopConditions conditions,
            bool firstSale,
            bool firstPurchase,
            bool chamberEmptied)
        {
            if ((conditions & FastForwardStopConditions.FirstGemSale) != 0 && firstSale)
            {
                return true;
            }

            if ((conditions & FastForwardStopConditions.FirstPurchase) != 0 && firstPurchase)
            {
                return true;
            }

            return (conditions & FastForwardStopConditions.ChamberEmptied) != 0 && chamberEmptied;
        }

        private ChamberId GetInitialFurthestChamber()
        {
            IReadOnlyList<IProgressionService> progressionServices = _runtime.Services.ResolveAll<IProgressionService>();
            if (progressionServices.Count == 0)
            {
                return ChamberId.Vault;
            }

            ProgressionSnapshot snapshot = progressionServices[0].CaptureState();
            return snapshot == null || snapshot.CurrentChamber == ChamberId.None ? ChamberId.Vault : snapshot.CurrentChamber;
        }

        private long ResolveDollarCents(long saleCents)
        {
            IReadOnlyList<IWallet> wallets = _runtime.Services.ResolveAll<IWallet>();
            if (wallets.Count == 0)
            {
                IReadOnlyList<IEconomyService> economies = _runtime.Services.ResolveAll<IEconomyService>();
                if (economies.Count == 0 || economies[0].SharedWallet == null)
                {
                    return saleCents;
                }

                return economies[0].SharedWallet.GetBalance(CurrencyKind.Dollars);
            }

            return wallets[0].GetBalance(CurrencyKind.Dollars);
        }

        private string TryCaptureDigest()
        {
            try
            {
                return _snapshotter.CaptureDigest(_runtime.Services);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
