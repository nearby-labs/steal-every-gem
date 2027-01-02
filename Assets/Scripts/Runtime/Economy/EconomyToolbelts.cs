#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    [Serializable]
    public sealed class EconomyToolbeltServiceSaveState
    {
        public PlayerToolbeltSnapshot[] Toolbelts = Array.Empty<PlayerToolbeltSnapshot>();
    }

    /// <summary>Personal carried-tool ownership state. Economy owns purchases/unlocks; player lane owns input and feel.</summary>
    public sealed class EconomyPlayerToolbelt : IPlayerToolbelt
    {
        private const int MaxToolValue = (int)ToolId.LaserPointer;

        private readonly bool[] _unlocked = new bool[MaxToolValue + 1];
        private readonly IEventBus? _events;
        private ToolId _activeTool = ToolId.BareHands;

        public EconomyPlayerToolbelt(int playerIndex, IEventBus? events = null)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index cannot be negative.");
            }

            PlayerIndex = playerIndex;
            _events = events;
            _unlocked[(int)ToolId.BareHands] = true;
        }

        public int PlayerIndex { get; }

        public ToolId ActiveTool => _activeTool;

        public bool IsToolUnlocked(ToolId tool)
        {
            ValidateTool(tool);
            return _unlocked[(int)tool];
        }

        public bool TrySelectTool(ToolId tool)
        {
            ValidateTool(tool);
            if (!_unlocked[(int)tool])
            {
                return false;
            }

            if (_activeTool == tool)
            {
                return true;
            }

            ToolId previous = _activeTool;
            _activeTool = tool;
            if (_events != null)
            {
                _events.Publish(new ActiveToolChangedEvent(PlayerIndex, previous, tool));
            }

            return true;
        }

        public void UnlockTool(ToolId tool)
        {
            ValidateTool(tool);
            if (_unlocked[(int)tool])
            {
                return;
            }

            _unlocked[(int)tool] = true;
            if (_events != null)
            {
                _events.Publish(new ToolUnlockedEvent(PlayerIndex, tool));
            }
        }

        public PlayerToolbeltSnapshot CaptureState()
        {
            int count = 0;
            for (int i = 1; i < _unlocked.Length; i++)
            {
                if (_unlocked[i])
                {
                    count++;
                }
            }

            var unlocked = new ToolId[count];
            int write = 0;
            for (int i = 1; i < _unlocked.Length; i++)
            {
                if (_unlocked[i])
                {
                    unlocked[write++] = (ToolId)i;
                }
            }

            return new PlayerToolbeltSnapshot
            {
                PlayerIndex = PlayerIndex,
                ActiveTool = _activeTool,
                UnlockedTools = unlocked
            };
        }

        public void RestoreState(PlayerToolbeltSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.PlayerIndex != PlayerIndex)
            {
                throw new InvalidOperationException($"Toolbelt snapshot player {snapshot.PlayerIndex} cannot restore player {PlayerIndex}.");
            }

            ValidateSnapshot(snapshot);
            Array.Clear(_unlocked, 0, _unlocked.Length);
            _unlocked[(int)ToolId.BareHands] = true;
            ToolId[] tools = snapshot.UnlockedTools ?? Array.Empty<ToolId>();
            for (int i = 0; i < tools.Length; i++)
            {
                _unlocked[(int)tools[i]] = true;
            }

            _activeTool = snapshot.ActiveTool;
        }

        private static void ValidateSnapshot(PlayerToolbeltSnapshot snapshot)
        {
            var seen = new HashSet<ToolId>();
            ToolId[] tools = snapshot.UnlockedTools ?? Array.Empty<ToolId>();
            for (int i = 0; i < tools.Length; i++)
            {
                ValidateTool(tools[i]);
                if (!seen.Add(tools[i]))
                {
                    throw new InvalidOperationException($"Duplicate unlocked tool {tools[i]} in toolbelt snapshot.");
                }
            }

            ValidateTool(snapshot.ActiveTool);
            bool activeUnlocked = snapshot.ActiveTool == ToolId.BareHands;
            for (int i = 0; i < tools.Length; i++)
            {
                if (tools[i] == snapshot.ActiveTool)
                {
                    activeUnlocked = true;
                    break;
                }
            }

            if (!activeUnlocked)
            {
                throw new InvalidOperationException($"Active tool {snapshot.ActiveTool} is not unlocked in the toolbelt snapshot.");
            }
        }

        private static void ValidateTool(ToolId tool)
        {
            if (!Enum.IsDefined(typeof(ToolId), tool) || tool == ToolId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(tool), "Tool must be a defined carried tool.");
            }
        }
    }

    /// <summary>Deterministic per-player toolbelt collection and save section.</summary>
    public sealed class EconomyToolbeltService : ISaveSectionSource
    {
        private readonly Dictionary<int, EconomyPlayerToolbelt> _toolbelts = new Dictionary<int, EconomyPlayerToolbelt>();
        private readonly IEventBus? _events;
        private readonly int _maxPlayers;

        public EconomyToolbeltService(int maxPlayers, IEventBus? events = null)
        {
            if (maxPlayers <= 0 || maxPlayers > GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlayers), "Toolbelt player count must be within the four-player constraint.");
            }

            _maxPlayers = maxPlayers;
            _events = events;
        }

        public string SaveSectionKey => "economy.toolbelts";

        public int SaveSectionVersion => 1;

        public IReadOnlyList<int> PlayerIndices
        {
            get
            {
                var result = new List<int>(_toolbelts.Keys);
                result.Sort();
                return result;
            }
        }

        public bool TryGetToolbelt(int playerIndex, out IPlayerToolbelt toolbelt)
        {
            EconomyPlayerToolbelt? concrete;
            if (_toolbelts.TryGetValue(playerIndex, out concrete))
            {
                toolbelt = concrete;
                return true;
            }

            toolbelt = null!;
            return false;
        }

        public IPlayerToolbelt GetOrCreateToolbelt(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            EconomyPlayerToolbelt? existing;
            if (_toolbelts.TryGetValue(playerIndex, out existing))
            {
                return existing;
            }

            var created = new EconomyPlayerToolbelt(playerIndex, _events);
            _toolbelts.Add(playerIndex, created);
            return created;
        }

        public EconomyToolbeltServiceSaveState CaptureSaveState()
        {
            IReadOnlyList<int> indices = PlayerIndices;
            var snapshots = new PlayerToolbeltSnapshot[indices.Count];
            for (int i = 0; i < indices.Count; i++)
            {
                snapshots[i] = _toolbelts[indices[i]].CaptureState();
            }

            return new EconomyToolbeltServiceSaveState
            {
                Toolbelts = snapshots
            };
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(CaptureSaveState());
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new InvalidOperationException($"Unsupported toolbelt save version {version}; a migration must be registered first.");
            }

            EconomyToolbeltServiceSaveState state = serializer.Deserialize<EconomyToolbeltServiceSaveState>(json);
            PlayerToolbeltSnapshot[] snapshots = state.Toolbelts ?? Array.Empty<PlayerToolbeltSnapshot>();
            var ordered = new List<PlayerToolbeltSnapshot>(snapshots);
            ordered.Sort((left, right) => left.PlayerIndex.CompareTo(right.PlayerIndex));
            var seen = new HashSet<int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                ValidatePlayerIndex(ordered[i].PlayerIndex);
                if (!seen.Add(ordered[i].PlayerIndex))
                {
                    throw new InvalidOperationException($"Duplicate toolbelt snapshot for player {ordered[i].PlayerIndex}.");
                }
            }

            _toolbelts.Clear();
            for (int i = 0; i < ordered.Count; i++)
            {
                var belt = new EconomyPlayerToolbelt(ordered[i].PlayerIndex, _events);
                belt.RestoreState(ordered[i]);
                _toolbelts.Add(ordered[i].PlayerIndex, belt);
            }

            if (_events != null)
            {
                _events.Publish(new EconomyStateRestoredEvent(SaveSectionKey));
            }
        }

        private void ValidatePlayerIndex(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _maxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), $"Player index must be within 0..{_maxPlayers - 1}.");
            }
        }
    }
}
