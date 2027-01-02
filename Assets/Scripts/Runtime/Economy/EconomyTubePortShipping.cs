#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    public sealed class TubePortWithdrawalResult
    {
        private static readonly GemStack[] EmptyContents = Array.Empty<GemStack>();

        public TubePortWithdrawalResult(int playerIndex, MachineInstanceId port, GemStack[]? contents, SaleQuote quote, bool completed, string failureReason)
        {
            PlayerIndex = playerIndex;
            Port = port;
            Contents = contents != null ? (GemStack[])contents.Clone() : EmptyContents;
            Quote = quote ?? throw new ArgumentNullException(nameof(quote));
            Completed = completed;
            FailureReason = failureReason ?? string.Empty;
        }

        public int PlayerIndex { get; }
        public MachineInstanceId Port { get; }
        public GemStack[] Contents { get; }
        public SaleQuote Quote { get; }
        public bool Completed { get; }
        public string FailureReason { get; }
    }

    /// <summary>
    /// Composition-preserving logistics hook for tube ports. Machine/presentation code decides when a port is spatially
    /// usable and when visual transit finishes; this service owns exact inventory withdrawal and central sale completion.
    /// </summary>
    public interface ITubePortBagShippingService
    {
        TubePortWithdrawalResult WithdrawBagForShipment(int playerIndex, MachineInstanceId port);

        TubePortWithdrawalResult WithdrawFullBagForAutomaticShipment(int playerIndex, MachineInstanceId port);

        SaleResult CompleteShipment(int playerIndex, MachineInstanceId port, IReadOnlyList<GemStack> contents);

        SaleResult ShipBagImmediately(int playerIndex, MachineInstanceId port);

        SaleResult ShipFullBagAutomatically(int playerIndex, MachineInstanceId port);
    }

    public sealed class EconomyTubePortShippingService : ITubePortBagShippingService
    {
        private readonly IEconomyRuntimeService _economy;
        private readonly EconomyInventoryService _inventory;
        private readonly IEventBus? _events;
        private readonly IServiceResolver? _services;

        public EconomyTubePortShippingService(
            IEconomyRuntimeService economy,
            EconomyInventoryService inventory,
            IEventBus? events = null,
            IServiceResolver? services = null)
        {
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _events = events;
            _services = services;
        }

        public TubePortWithdrawalResult WithdrawBagForShipment(int playerIndex, MachineInstanceId port)
        {
            return WithdrawBag(playerIndex, port, false);
        }

        public TubePortWithdrawalResult WithdrawFullBagForAutomaticShipment(int playerIndex, MachineInstanceId port)
        {
            return WithdrawBag(playerIndex, port, true);
        }

        public SaleResult CompleteShipment(int playerIndex, MachineInstanceId port, IReadOnlyList<GemStack> contents)
        {
            string failure = ValidatePort(playerIndex, port);
            if (failure.Length != 0)
            {
                return new SaleResult(playerIndex, _economy.QuoteGemSale(contents), false, failure);
            }

            SaleResult result = _economy.FenceRemovedGems(playerIndex, contents);
            if (result.Completed && _events != null)
            {
                _events.Publish(new TubePortBagShippedEvent(playerIndex, port, result, result.Quote.TotalGemCount));
            }

            return result;
        }

        public SaleResult ShipBagImmediately(int playerIndex, MachineInstanceId port)
        {
            return ShipWithdrawal(playerIndex, port, WithdrawBagForShipment(playerIndex, port));
        }

        public SaleResult ShipFullBagAutomatically(int playerIndex, MachineInstanceId port)
        {
            return ShipWithdrawal(playerIndex, port, WithdrawFullBagForAutomaticShipment(playerIndex, port));
        }

        private TubePortWithdrawalResult WithdrawBag(int playerIndex, MachineInstanceId port, bool automaticFullBag)
        {
            string failure = ValidatePort(playerIndex, port);
            if (failure.Length != 0)
            {
                return new TubePortWithdrawalResult(playerIndex, port, Array.Empty<GemStack>(), EmptyQuote(), false, failure);
            }

            if (automaticFullBag && !_economy.IsFeatureUnlocked(EconomyTargetIds.BagTubeFeature))
            {
                return new TubePortWithdrawalResult(playerIndex, port, Array.Empty<GemStack>(), EmptyQuote(), false, "Bag Tube automation is locked.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag))
            {
                return new TubePortWithdrawalResult(playerIndex, port, Array.Empty<GemStack>(), EmptyQuote(), false, "The player has no inventory bag.");
            }

            GemStack[] contents = CopyContents(bag.Contents);
            SaleQuote quote = _economy.QuoteGemSale(contents);
            if (quote.TotalGemCount <= 0L)
            {
                return new TubePortWithdrawalResult(playerIndex, port, Array.Empty<GemStack>(), quote, false, "The bag is empty.");
            }

            if (automaticFullBag && !bag.IsFull)
            {
                return new TubePortWithdrawalResult(playerIndex, port, Array.Empty<GemStack>(), quote, false, "Bag Tube automation requires a full bag.");
            }

            GemStack[] withdrawn = bag.Empty(BagChangeReason.MachineTransfer);
            return new TubePortWithdrawalResult(playerIndex, port, withdrawn, quote, true, string.Empty);
        }

        private SaleResult ShipWithdrawal(int playerIndex, MachineInstanceId port, TubePortWithdrawalResult withdrawal)
        {
            if (!withdrawal.Completed)
            {
                return new SaleResult(playerIndex, withdrawal.Quote, false, withdrawal.FailureReason);
            }

            SaleResult result = CompleteShipment(playerIndex, port, withdrawal.Contents);
            if (!result.Completed)
            {
                IInventoryBag bag;
                if (_inventory.TryGetBag(playerIndex, out bag))
                {
                    for (int i = 0; i < withdrawal.Contents.Length; i++)
                    {
                        bag.Add(withdrawal.Contents[i], BagChangeReason.Restore);
                    }
                }
            }

            return result;
        }

        private string ValidatePort(int playerIndex, MachineInstanceId port)
        {
            if (playerIndex < 0 || playerIndex >= _economy.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index is outside the configured co-op range.");
            }

            if (port.Kind != MachineKind.TubePort)
            {
                return "Target machine is not a tube port.";
            }

            if (port.Chamber != ChamberId.Strongroom || port.Index < 0 || port.Index >= EconomyCatalog.TubePortCount)
            {
                return "Tube port instance is outside the configured strongroom port set.";
            }

            if (!_economy.IsMachineEntitled(port))
            {
                return "Tube port is locked.";
            }

            IMachineAutomationService machines;
            if (_services != null && _services.TryResolve<IMachineAutomationService>(out machines))
            {
                MachineStateSnapshot state;
                if (machines.TryGetState(port, out state) &&
                    (state.OperationalState == MachineOperationalState.Locked ||
                     state.OperationalState == MachineOperationalState.Broken ||
                     state.OperationalState == MachineOperationalState.Disabled))
                {
                    return "Tube port is not operational.";
                }
            }

            return string.Empty;
        }

        private static GemStack[] CopyContents(IReadOnlyList<GemStack> contents)
        {
            var copy = new GemStack[contents.Count];
            for (int i = 0; i < contents.Count; i++)
            {
                copy[i] = contents[i];
            }

            return copy;
        }

        private static SaleQuote EmptyQuote()
        {
            return new SaleQuote(Array.Empty<SaleLine>(), 0L);
        }
    }
}
