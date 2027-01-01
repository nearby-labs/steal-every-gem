#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    /// <summary>
    /// Deterministic campaign timing, contribution accounting, and leaderboard-ready run facts. This service records;
    /// it never judges or mutates gameplay.
    /// </summary>
    public sealed class HeistStatisticsService : IHeistStatisticsService, IStatefulSimulation<HeistStatisticsSaveDto>, IInitializableService, ITickableService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>();
        private readonly Dictionary<ChamberId, ChamberStatisticsSaveState> _chambers = new Dictionary<ChamberId, ChamberStatisticsSaveState>();
        private readonly Dictionary<int, PlayerContributionSaveState> _players = new Dictionary<int, PlayerContributionSaveState>();

        public HeistStatisticsService(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            Reset();
        }

        public double ActiveRunSeconds { get; private set; }

        public long RunStartedTick { get; private set; }

        public int ActivePlayerCount { get; private set; }

        public int MaxActivePlayerCount { get; private set; }

        public long TotalGemsExcavated { get; private set; }

        public long TotalGemsFenced { get; private set; }

        public long TotalDollarCentsGross { get; private set; }

        public long TotalCaratMilliUnitsEarned { get; private set; }

        public long TotalCaratMilliUnitsSpent { get; private set; }

        public long TotalGeodesCracked { get; private set; }

        public int RareGemsCollected { get; private set; }

        public int CriticalGrabs { get; private set; }

        public int RemoteSnatches { get; private set; }

        public ulong RunSeed { get; private set; }

        public string GameVersion { get; private set; } = string.Empty;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (RunSeed == 0UL)
            {
                RunSeed = context.Random.State;
            }

            RunStartedTick = context.Clock.TickIndex;
            _subscriptions.Add(_eventBus.Subscribe<GemsExcavatedEvent>(OnGemsExcavated));
            _subscriptions.Add(_eventBus.Subscribe<GemsFencedEvent>(OnGemsFenced));
            _subscriptions.Add(_eventBus.Subscribe<ChamberProgressionCompletedEvent>(OnChamberCompleted));
            _subscriptions.Add(_eventBus.Subscribe<HatchDescentPerformedEvent>(OnHatchDescended));
            _subscriptions.Add(_eventBus.Subscribe<PlayerCrewPresenceChangedEvent>(OnPlayerPresence));
            _subscriptions.Add(_eventBus.Subscribe<GeodeCrackedEvent>(OnGeodeCracked));
            _subscriptions.Add(_eventBus.Subscribe<RareGemCollectedEvent>(OnRareGemCollected));
            _subscriptions.Add(_eventBus.Subscribe<CaratAwardedEvent>(OnCaratAwarded));
            _subscriptions.Add(_eventBus.Subscribe<CaratSpentEvent>(OnCaratSpent));
            _subscriptions.Add(_eventBus.Subscribe<CriticalGrabPerformedEvent>(OnCriticalGrab));
            _subscriptions.Add(_eventBus.Subscribe<RemoteSnatchPerformedEvent>(OnRemoteSnatch));
        }

        public void Tick(GameTick tick)
        {
            ActiveRunSeconds += tick.DeltaTime;
        }

        public void ConfigureRunMetadata(ulong seed, string gameVersion)
        {
            if (seed != 0UL)
            {
                RunSeed = seed;
            }

            GameVersion = gameVersion ?? string.Empty;
        }

        public double GetChamberTimerSeconds(ChamberId chamber)
        {
            if (!_chambers.TryGetValue(chamber, out ChamberStatisticsSaveState? state) || state.EnteredAtSeconds < 0.0)
            {
                return 0.0;
            }

            double end = state.CompletedAtSeconds >= 0.0 ? state.CompletedAtSeconds : ActiveRunSeconds;
            return Math.Max(0.0, end - state.EnteredAtSeconds);
        }

        public LeaderboardRunSnapshot BuildLeaderboardSnapshot(LeaderboardCategory category)
        {
            ChamberId chamber = category switch
            {
                LeaderboardCategory.VaultClear => ChamberId.Vault,
                LeaderboardCategory.StrongroomClear => ChamberId.Strongroom,
                LeaderboardCategory.HoardClear => ChamberId.Hoard,
                LeaderboardCategory.FullRun => ChamberId.Hoard,
                _ => ChamberId.None
            };

            ChamberStatisticsSaveState? state = null;
            bool hasState = chamber != ChamberId.None && _chambers.TryGetValue(chamber, out state);
            bool eligible = hasState
                && state != null
                && state.CompletedAtSeconds >= 0.0
                && state.CompletionTick >= 0L;

            double completionTime = eligible ? Math.Max(0.0, state!.CompletedAtSeconds) : 0.0;
            long completionTick = eligible ? state!.CompletionTick : -1L;
            int contributionMask = CalculateContributionMask();
            string receipt = BuildReceiptHash(category, eligible, completionTime, completionTick, contributionMask);
            return new LeaderboardRunSnapshot(
                category,
                eligible,
                Math.Max(1, MaxActivePlayerCount),
                completionTime,
                completionTick,
                RunSeed,
                GameVersion,
                TotalGemsExcavated,
                TotalGemsFenced,
                TotalDollarCentsGross,
                contributionMask,
                receipt);
        }

        public HeistStatisticsSaveDto CaptureState()
        {
            return new HeistStatisticsSaveDto
            {
                ActiveRunSeconds = ActiveRunSeconds,
                RunStartedTick = RunStartedTick,
                ActivePlayerCount = ActivePlayerCount,
                MaxActivePlayerCount = MaxActivePlayerCount,
                TotalGemsExcavated = TotalGemsExcavated,
                TotalGemsFenced = TotalGemsFenced,
                TotalDollarCentsGross = TotalDollarCentsGross,
                TotalCaratMilliUnitsEarned = TotalCaratMilliUnitsEarned,
                TotalCaratMilliUnitsSpent = TotalCaratMilliUnitsSpent,
                TotalGeodesCracked = TotalGeodesCracked,
                RareGemsCollected = RareGemsCollected,
                CriticalGrabs = CriticalGrabs,
                RemoteSnatches = RemoteSnatches,
                RunSeed = RunSeed.ToString(CultureInfo.InvariantCulture),
                GameVersion = GameVersion,
                Chambers = CaptureChambers(),
                Players = CapturePlayers()
            };
        }

        public void RestoreState(HeistStatisticsSaveDto snapshot)
        {
            Reset();
            if (snapshot == null)
            {
                return;
            }

            ActiveRunSeconds = Math.Max(0.0, snapshot.ActiveRunSeconds);
            RunStartedTick = snapshot.RunStartedTick;
            ActivePlayerCount = Math.Max(1, snapshot.ActivePlayerCount);
            MaxActivePlayerCount = Math.Max(ActivePlayerCount, snapshot.MaxActivePlayerCount);
            TotalGemsExcavated = Math.Max(0L, snapshot.TotalGemsExcavated);
            TotalGemsFenced = Math.Max(0L, snapshot.TotalGemsFenced);
            TotalDollarCentsGross = Math.Max(0L, snapshot.TotalDollarCentsGross);
            TotalCaratMilliUnitsEarned = Math.Max(0L, snapshot.TotalCaratMilliUnitsEarned);
            TotalCaratMilliUnitsSpent = Math.Max(0L, snapshot.TotalCaratMilliUnitsSpent);
            TotalGeodesCracked = Math.Max(0L, snapshot.TotalGeodesCracked);
            RareGemsCollected = Math.Max(0, snapshot.RareGemsCollected);
            CriticalGrabs = Math.Max(0, snapshot.CriticalGrabs);
            RemoteSnatches = Math.Max(0, snapshot.RemoteSnatches);
            if (ulong.TryParse(snapshot.RunSeed, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong seed))
            {
                RunSeed = seed;
            }

            GameVersion = snapshot.GameVersion ?? string.Empty;
            if (snapshot.Chambers != null)
            {
                for (int i = 0; i < snapshot.Chambers.Length; i++)
                {
                    ChamberStatisticsSaveState chamber = snapshot.Chambers[i];
                    if (chamber != null && chamber.Chamber != ChamberId.None)
                    {
                        _chambers[chamber.Chamber] = chamber;
                    }
                }
            }

            if (snapshot.Players != null)
            {
                for (int i = 0; i < snapshot.Players.Length; i++)
                {
                    PlayerContributionSaveState player = snapshot.Players[i];
                    if (player != null && player.PlayerIndex >= 0)
                    {
                        _players[player.PlayerIndex] = player;
                    }
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        private void Reset()
        {
            ActiveRunSeconds = 0.0;
            RunStartedTick = 0L;
            ActivePlayerCount = 1;
            MaxActivePlayerCount = 1;
            TotalGemsExcavated = 0L;
            TotalGemsFenced = 0L;
            TotalDollarCentsGross = 0L;
            TotalCaratMilliUnitsEarned = 0L;
            TotalCaratMilliUnitsSpent = 0L;
            TotalGeodesCracked = 0L;
            RareGemsCollected = 0;
            CriticalGrabs = 0;
            RemoteSnatches = 0;
            RunSeed = 0UL;
            GameVersion = string.Empty;
            _chambers.Clear();
            _players.Clear();
            _chambers[ChamberId.Vault] = new ChamberStatisticsSaveState { Chamber = ChamberId.Vault, EnteredAtSeconds = 0.0 };
            _chambers[ChamberId.Strongroom] = new ChamberStatisticsSaveState { Chamber = ChamberId.Strongroom };
            _chambers[ChamberId.Hoard] = new ChamberStatisticsSaveState { Chamber = ChamberId.Hoard };
            _players[0] = new PlayerContributionSaveState { PlayerIndex = 0, IsActive = true, LastActiveAtSeconds = 0.0 };
        }

        private void OnGemsExcavated(GemsExcavatedEvent e)
        {
            long count = Math.Max(0L, e.Result.ExtractedTotal);
            TotalGemsExcavated = checked(TotalGemsExcavated + count);
            ChamberStatisticsSaveState chamber = GetOrCreateChamber(e.Request.Center.Chamber);
            chamber.GemsExcavated = checked(chamber.GemsExcavated + count);
            PlayerContributionSaveState player = GetOrCreatePlayer(e.Request.PlayerIndex);
            player.GemsExcavated = checked(player.GemsExcavated + count);
            player.LastActiveAtSeconds = ActiveRunSeconds;
        }

        private void OnGemsFenced(GemsFencedEvent e)
        {
            if (e.Result == null || !e.Result.Completed || e.Result.Quote == null)
            {
                return;
            }

            long count = Math.Max(0L, e.Result.Quote.TotalGemCount);
            long cents = Math.Max(0L, e.Result.Quote.TotalCents);
            TotalGemsFenced = checked(TotalGemsFenced + count);
            TotalDollarCentsGross = checked(TotalDollarCentsGross + cents);
            PlayerContributionSaveState player = GetOrCreatePlayer(e.Result.PlayerIndex);
            player.GemsFenced = checked(player.GemsFenced + count);
            player.LastActiveAtSeconds = ActiveRunSeconds;
        }

        private void OnChamberCompleted(ChamberProgressionCompletedEvent e)
        {
            ChamberStatisticsSaveState chamber = GetOrCreateChamber(e.Chamber);
            chamber.CompletedAtSeconds = Math.Max(0.0, ActiveRunSeconds);
            chamber.CompletionTick = e.CompletionTick;
        }

        private void OnHatchDescended(HatchDescentPerformedEvent e)
        {
            ChamberStatisticsSaveState chamber = GetOrCreateChamber(e.DestinationChamber);
            if (chamber.EnteredAtSeconds < 0.0)
            {
                chamber.EnteredAtSeconds = ActiveRunSeconds;
            }
        }

        private void OnPlayerPresence(PlayerCrewPresenceChangedEvent e)
        {
            PlayerContributionSaveState player = GetOrCreatePlayer(e.PlayerIndex);
            player.IsActive = e.IsActive;
            player.LastActiveAtSeconds = ActiveRunSeconds;
            ActivePlayerCount = Math.Max(1, e.ActivePlayerCount);
            MaxActivePlayerCount = Math.Max(MaxActivePlayerCount, ActivePlayerCount);
        }

        private void OnGeodeCracked(GeodeCrackedEvent e)
        {
            TotalGeodesCracked = Math.Max(TotalGeodesCracked + 1L, e.TotalGeodesCracked);
        }

        private void OnRareGemCollected(RareGemCollectedEvent e)
        {
            RareGemsCollected = Math.Min(Content.ProgressionContentCatalog.ExpectedRareGemCount, RareGemsCollected + 1);
        }

        private void OnCaratAwarded(CaratAwardedEvent e)
        {
            TotalCaratMilliUnitsEarned = checked(TotalCaratMilliUnitsEarned + Math.Max(0L, e.CaratMilliUnits));
        }

        private void OnCaratSpent(CaratSpentEvent e)
        {
            TotalCaratMilliUnitsSpent = checked(TotalCaratMilliUnitsSpent + Math.Max(0L, e.CaratMilliUnits));
        }

        private void OnCriticalGrab(CriticalGrabPerformedEvent e)
        {
            CriticalGrabs = checked(CriticalGrabs + 1);
        }

        private void OnRemoteSnatch(RemoteSnatchPerformedEvent e)
        {
            RemoteSnatches = checked(RemoteSnatches + 1);
        }

        private ChamberStatisticsSaveState GetOrCreateChamber(ChamberId chamber)
        {
            if (!_chambers.TryGetValue(chamber, out ChamberStatisticsSaveState? state))
            {
                state = new ChamberStatisticsSaveState { Chamber = chamber };
                _chambers.Add(chamber, state);
            }

            return state;
        }

        private PlayerContributionSaveState GetOrCreatePlayer(int playerIndex)
        {
            if (playerIndex < 0)
            {
                playerIndex = 0;
            }

            if (!_players.TryGetValue(playerIndex, out PlayerContributionSaveState? state))
            {
                state = new PlayerContributionSaveState { PlayerIndex = playerIndex, IsActive = true, LastActiveAtSeconds = ActiveRunSeconds };
                _players.Add(playerIndex, state);
            }

            return state;
        }

        private int CalculateContributionMask()
        {
            int mask = 0;
            foreach (KeyValuePair<int, PlayerContributionSaveState> pair in _players)
            {
                if (pair.Key >= 0 && pair.Key < 31 && (pair.Value.GemsExcavated > 0L || pair.Value.GemsFenced > 0L))
                {
                    mask |= 1 << pair.Key;
                }
            }

            return mask == 0 ? 1 : mask;
        }

        private string BuildReceiptHash(LeaderboardCategory category, bool eligible, double timeSeconds, long completionTick, int contributionMask)
        {
            string canonical = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2:F6}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
                category,
                eligible,
                timeSeconds,
                completionTick,
                RunSeed,
                GameVersion,
                TotalGemsExcavated,
                TotalGemsFenced,
                TotalDollarCentsGross,
                contributionMask);
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private ChamberStatisticsSaveState[] CaptureChambers()
        {
            var keys = new List<ChamberId>(_chambers.Keys);
            keys.Sort();
            var result = new ChamberStatisticsSaveState[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                result[i] = _chambers[keys[i]];
            }

            return result;
        }

        private PlayerContributionSaveState[] CapturePlayers()
        {
            var keys = new List<int>(_players.Keys);
            keys.Sort();
            var result = new PlayerContributionSaveState[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                result[i] = _players[keys[i]];
            }

            return result;
        }

    }
}
