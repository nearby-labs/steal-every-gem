using System;
using System.Collections.Generic;
using System.Globalization;

namespace StealEveryGem.Testing.SpikeQA
{
    public static class ReferenceHeistVerbs
    {
        public const string Collect = "collect";
        public const string FenceBag = "fence-bag";
        public const string BuyTool = "buy-tool";
        public const string EquipTool = "equip-tool";
        public const string UpgradeBag = "upgrade-bag";
        public const string CrackGeode = "crack-geode";
        public const string Wait = "wait";
    }

    /// <summary>
    /// Executable reference fixture for the QA lane. It models conservation, layered progression, bag logistics,
    /// fencing, tool/bag purchases, carats, geodes, and deterministic golden-fistful bonuses at target scale.
    /// Production gameplay systems should replace this fixture through the IDeterministicSimulation contract.
    /// </summary>
    public sealed class ReferenceHeistSimulation : IDeterministicSimulation
    {
        private const long MicroGemsPerGem = 1_000_000L;
        private const int GoldenFistfulDenominator = 400;
        private const int GoldenFistfulBonus = 18;

        private readonly ReferenceHeistConfig _config;
        private readonly long[] _layerRemaining;
        private readonly long[] _bagGems;
        private readonly long[] _fencedGems;
        private readonly DeterministicRng _rng;

        private long _tick;
        private int _activeLayerIndex;
        private long _moneyCents;
        private long _carats;
        private long _caratProgressGems;
        private int _bagTier;
        private int _equippedToolIndex;
        private int _ownedToolMask;
        private long _collectionCarryMicroGems;
        private long _collectionRateRemainderMicroGems;
        private int _geodesCracked;
        private int _goldenFistfulCount;
        private long _bagCount;

        public ReferenceHeistSimulation(ReferenceHeistConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _layerRemaining = new long[15];
            _bagGems = new long[15];
            _fencedGems = new long[15];
            for (int i = 0; i < 15; i++)
            {
                _layerRemaining[i] = config.LayerGemQuotas[i];
            }

            _rng = new DeterministicRng(config.Seed);
            _ownedToolMask = 1;
            _equippedToolIndex = 0;
        }

        public ReferenceHeistConfig Config
        {
            get { return _config; }
        }

        public long CurrentTick
        {
            get { return _tick; }
        }

        public double FixedDeltaTime
        {
            get { return 1.0 / _config.TicksPerSecond; }
        }

        public void Step(IReadOnlyList<SimulationCommand> commandsForCurrentTick)
        {
            if (commandsForCurrentTick == null)
            {
                throw new ArgumentNullException(nameof(commandsForCurrentTick));
            }

            for (int i = 0; i < commandsForCurrentTick.Count; i++)
            {
                SimulationCommand command = commandsForCurrentTick[i];
                if (command.Tick != _tick)
                {
                    throw new InvalidOperationException("Command tick does not match the simulation tick.");
                }

                ExecuteCommand(command);
            }

            _tick = checked(_tick + 1L);
        }

        public string CaptureStateHash()
        {
            return ChecksumUtility.Sha256Hex(SerializeState());
        }

        public string SerializeState()
        {
            return ReferenceHeistStateSerializer.Serialize(CaptureSnapshot(), _config);
        }

        public void RestoreState(string serializedState)
        {
            ReferenceHeistSnapshot snapshot = ReferenceHeistStateSerializer.Parse(serializedState, _config);
            RestoreSnapshot(snapshot);
        }

        public ReferenceHeistSnapshot CaptureSnapshot()
        {
            return new ReferenceHeistSnapshot(
                _tick,
                _activeLayerIndex,
                _moneyCents,
                _carats,
                _caratProgressGems,
                _bagTier,
                _equippedToolIndex,
                _ownedToolMask,
                _collectionCarryMicroGems,
                _collectionRateRemainderMicroGems,
                _geodesCracked,
                _goldenFistfulCount,
                _rng.CaptureState(),
                _layerRemaining,
                _bagGems,
                _fencedGems);
        }

        public void RestoreSnapshot(ReferenceHeistSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            IReadOnlyList<InvariantViolation> violations = ReferenceHeistInvariantValidator.Validate(snapshot, _config);
            if (violations.Count != 0)
            {
                throw new FormatException("Cannot restore an invalid heist snapshot. First violation: " + violations[0]);
            }

            _tick = snapshot.Tick;
            _activeLayerIndex = snapshot.ActiveLayerIndex;
            _moneyCents = snapshot.MoneyCents;
            _carats = snapshot.Carats;
            _caratProgressGems = snapshot.CaratProgressGems;
            _bagTier = snapshot.BagTier;
            _equippedToolIndex = snapshot.EquippedToolIndex;
            _ownedToolMask = snapshot.OwnedToolMask;
            _collectionCarryMicroGems = snapshot.CollectionCarryMicroGems;
            _collectionRateRemainderMicroGems = snapshot.CollectionRateRemainderMicroGems;
            _geodesCracked = snapshot.GeodesCracked;
            _goldenFistfulCount = snapshot.GoldenFistfulCount;
            _rng.RestoreState(snapshot.CopyRngState());
            Copy(snapshot.CopyLayerRemaining(), _layerRemaining);
            Copy(snapshot.CopyBagGems(), _bagGems);
            Copy(snapshot.CopyFencedGems(), _fencedGems);
            _bagCount = Sum(_bagGems);
        }

        private void ExecuteCommand(SimulationCommand command)
        {
            if (double.IsNaN(command.NumericPayload) || double.IsInfinity(command.NumericPayload))
            {
                throw new InvalidOperationException(
                    "Command " + command.Verb + " at tick " + command.Tick.ToString(CultureInfo.InvariantCulture)
                    + " has a non-finite numeric payload.");
            }

            switch (command.Verb)
            {
                case ReferenceHeistVerbs.Collect:
                    ExecuteCollect(command.NumericPayload);
                    break;
                case ReferenceHeistVerbs.FenceBag:
                    ExecuteFenceBag();
                    break;
                case ReferenceHeistVerbs.BuyTool:
                    ExecuteBuyTool(command.NumericPayload);
                    break;
                case ReferenceHeistVerbs.EquipTool:
                    ExecuteEquipTool(command.NumericPayload);
                    break;
                case ReferenceHeistVerbs.UpgradeBag:
                    ExecuteUpgradeBag();
                    break;
                case ReferenceHeistVerbs.CrackGeode:
                    ExecuteCrackGeode();
                    break;
                case ReferenceHeistVerbs.Wait:
                    break;
                default:
                    throw new InvalidOperationException("Unknown reference heist command verb '" + command.Verb + "'.");
            }
        }

        private void ExecuteCollect(double numericPayload)
        {
            decimal intensity = numericPayload <= 0.0 ? 1m : (decimal)numericPayload;
            ToolBalanceDefinition tool = _config.Balance.Tools[_equippedToolIndex];
            decimal preciseMicroGemRate = tool.CollectionRateGemsPerSecond * intensity * MicroGemsPerGem;
            long microGemRatePerSecond = checked((long)decimal.Floor(preciseMicroGemRate));
            long rateUnits = checked(_collectionRateRemainderMicroGems + microGemRatePerSecond);
            long wholeMicroGemsThisTick = rateUnits / _config.TicksPerSecond;
            _collectionRateRemainderMicroGems = rateUnits % _config.TicksPerSecond;
            long totalMicroGems = checked(_collectionCarryMicroGems + wholeMicroGemsThisTick);
            long baseWholeGems = totalMicroGems / MicroGemsPerGem;
            _collectionCarryMicroGems = totalMicroGems % MicroGemsPerGem;

            CollectUpTo(baseWholeGems);
            bool goldenFistfulRoll = _rng.NextInt(0, GoldenFistfulDenominator) == 0;
            if (goldenFistfulRoll)
            {
                long bonusCollected = CollectUpTo(GoldenFistfulBonus);
                if (bonusCollected > 0L)
                {
                    _goldenFistfulCount = checked(_goldenFistfulCount + 1);
                }
            }
        }

        private long CollectUpTo(long requested)
        {
            if (requested <= 0L || _bagCount >= CurrentBagCapacity())
            {
                return 0L;
            }

            long remainingRequest = Math.Min(requested, CurrentBagCapacity() - _bagCount);
            long collected = 0L;
            while (remainingRequest > 0L && _activeLayerIndex < 15)
            {
                if (_layerRemaining[_activeLayerIndex] == 0L)
                {
                    _activeLayerIndex++;
                    continue;
                }

                long take = Math.Min(remainingRequest, _layerRemaining[_activeLayerIndex]);
                _layerRemaining[_activeLayerIndex] -= take;
                _bagGems[_activeLayerIndex] = checked(_bagGems[_activeLayerIndex] + take);
                _bagCount = checked(_bagCount + take);
                collected = checked(collected + take);
                remainingRequest -= take;

                if (_layerRemaining[_activeLayerIndex] == 0L)
                {
                    _activeLayerIndex++;
                }
            }

            return collected;
        }

        private void ExecuteFenceBag()
        {
            if (_bagCount == 0L)
            {
                return;
            }

            long fencedThisCommand = _bagCount;
            long saleCents = 0L;
            for (int i = 0; i < 15; i++)
            {
                if (_bagGems[i] == 0L)
                {
                    continue;
                }

                saleCents = checked(saleCents + (_bagGems[i] * _config.GemUnitValuesCents[i]));
                _fencedGems[i] = checked(_fencedGems[i] + _bagGems[i]);
                _bagGems[i] = 0L;
            }

            _bagCount = 0L;
            _moneyCents = checked(_moneyCents + saleCents);
            _caratProgressGems = checked(_caratProgressGems + fencedThisCommand);
            while (_caratProgressGems >= _config.Balance.CaratProgressThresholdGems)
            {
                _carats = checked(_carats + 1L);
                _caratProgressGems -= _config.Balance.CaratProgressThresholdGems;
            }
        }

        private void ExecuteBuyTool(double numericPayload)
        {
            int toolIndex = ParseWholeIndex(numericPayload, "tool");
            if (toolIndex < 0 || toolIndex >= _config.Balance.Tools.Count)
            {
                return;
            }

            if ((_ownedToolMask & (1 << toolIndex)) != 0)
            {
                return;
            }

            int nextIndex = FindFirstUnownedToolIndex();
            if (toolIndex != nextIndex)
            {
                return;
            }

            ToolBalanceDefinition tool = _config.Balance.Tools[toolIndex];
            if (_moneyCents < tool.PriceCents)
            {
                return;
            }

            _moneyCents -= tool.PriceCents;
            _ownedToolMask |= 1 << toolIndex;
            _equippedToolIndex = toolIndex;
        }

        private void ExecuteEquipTool(double numericPayload)
        {
            int toolIndex = ParseWholeIndex(numericPayload, "tool");
            if (toolIndex >= 0
                && toolIndex < _config.Balance.Tools.Count
                && (_ownedToolMask & (1 << toolIndex)) != 0)
            {
                _equippedToolIndex = toolIndex;
            }
        }

        private void ExecuteUpgradeBag()
        {
            int nextTier = _bagTier + 1;
            if (nextTier >= _config.Balance.Bags.Count)
            {
                return;
            }

            BagUpgradeDefinition nextBag = _config.Balance.Bags[nextTier];
            if (_moneyCents < nextBag.PriceCents)
            {
                return;
            }

            _moneyCents -= nextBag.PriceCents;
            _bagTier = nextTier;
        }

        private void ExecuteCrackGeode()
        {
            bool inStrongroomOrDeeper = _activeLayerIndex >= 5;
            if (!inStrongroomOrDeeper)
            {
                return;
            }

            _geodesCracked = checked(_geodesCracked + 1);
            _carats = checked(_carats + 1L);
        }

        private int FindFirstUnownedToolIndex()
        {
            for (int i = 0; i < _config.Balance.Tools.Count; i++)
            {
                if ((_ownedToolMask & (1 << i)) == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private long CurrentBagCapacity()
        {
            return _config.Balance.Bags[_bagTier].Capacity;
        }

        private static int ParseWholeIndex(double numericPayload, string name)
        {
            if (double.IsNaN(numericPayload) || double.IsInfinity(numericPayload) || numericPayload % 1.0 != 0.0)
            {
                throw new InvalidOperationException("The " + name + " command payload must be a whole-number index.");
            }

            if (numericPayload < int.MinValue || numericPayload > int.MaxValue)
            {
                return -1;
            }

            return (int)numericPayload;
        }

        private static void Copy<T>(T[] source, T[] destination)
        {
            if (source.Length != destination.Length)
            {
                throw new ArgumentException("Snapshot array shape does not match simulation state.");
            }

            Array.Copy(source, destination, source.Length);
        }

        private static long Sum(long[] values)
        {
            long total = 0L;
            for (int i = 0; i < values.Length; i++)
            {
                total = checked(total + values[i]);
            }

            return total;
        }
    }
}
