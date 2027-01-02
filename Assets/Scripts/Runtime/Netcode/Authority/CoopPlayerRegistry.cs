#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public sealed class CoopPlayerRunState
    {
        public CoopPlayerRunState(CoopPlayerKey key, int slot, string displayName)
        {
            Key = key;
            Slot = slot;
            DisplayName = displayName ?? string.Empty;
            ActiveTool = ToolId.BareHands;
            Zone = CoopZone.Lobby;
            BagCapacity = 30L;
        }

        public CoopPlayerKey Key { get; }

        public int Slot { get; }

        public string DisplayName { get; set; }

        public bool Connected { get; set; }

        public bool SyncComplete { get; set; }

        public ToolId ActiveTool { get; set; }

        public CoopZone Zone { get; set; }

        public long ConnectedAtTick { get; set; }

        public long DisconnectedAtTick { get; set; }

        public ulong LastAppliedActionId { get; set; }

        public long BagCapacity { get; set; }

        public CoopGemComposition BagContents { get; set; }

        internal ActionDedupeWindow DedupeWindow;

        internal ActionRateLimiter RateLimiter;

        public CoopPlayerSnapshot Capture()
        {
            return new CoopPlayerSnapshot
            {
                Key = Key,
                Slot = Slot,
                DisplayName = DisplayName,
                Connected = Connected,
                SyncComplete = SyncComplete,
                ActiveTool = ActiveTool,
                Zone = Zone,
                LastAppliedActionId = LastAppliedActionId,
                BagCapacity = BagCapacity,
                BagContents = BagContents
            };
        }
    }

    public struct CoopPlayerSnapshot
    {
        public CoopPlayerKey Key;
        public int Slot;
        public string DisplayName;
        public bool Connected;
        public bool SyncComplete;
        public ToolId ActiveTool;
        public CoopZone Zone;
        public ulong LastAppliedActionId;
        public long BagCapacity;
        public CoopGemComposition BagContents;
    }

    /// <summary>
    /// Fixed-size deterministic player roster. Slots are stable within a run; reconnects adopt the existing
    /// stable-key entry and retain bag contents instead of spawning duplicates.
    /// </summary>
    public sealed class CoopPlayerRegistry
    {
        private readonly CoopPlayerRunState?[] _players;

        public CoopPlayerRegistry(int maxPlayers = CoopNetworkConstants.MaxPlayers)
        {
            if (maxPlayers != CoopNetworkConstants.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlayers), "Target structure supports exactly four co-op thieves.");
            }

            _players = new CoopPlayerRunState?[maxPlayers];
        }

        public int MaxPlayers => _players.Length;

        public int RegisteredCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _players.Length; i++)
                {
                    if (_players[i] != null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int ConnectedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _players.Length; i++)
                {
                    if (_players[i] != null && _players[i]!.Connected)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool TryConnect(in CoopHello hello, long serverTick, bool allowLateJoin, out CoopPlayerRunState? player, out CoopJoinRejectReason rejectReason)
        {
            player = null;
            rejectReason = CoopJoinRejectReason.None;
            if (!hello.PlayerKey.IsValid)
            {
                rejectReason = CoopJoinRejectReason.InvalidIdentity;
                return false;
            }

            for (int i = 0; i < _players.Length; i++)
            {
                CoopPlayerRunState? existing = _players[i];
                if (existing == null || existing.Key != hello.PlayerKey)
                {
                    continue;
                }

                if (existing.Connected)
                {
                    rejectReason = CoopJoinRejectReason.DuplicateStableKey;
                    return false;
                }

                existing.Connected = true;
                existing.SyncComplete = false;
                existing.DisplayName = hello.DisplayName ?? string.Empty;
                existing.ConnectedAtTick = serverTick;
                // Keep the replay/dedupe window across reconnect adoption; roster snapshots carry LastAppliedActionId
                // back to the client so action ids continue monotonically instead of restarting at one.
                existing.RateLimiter.Reset();
                player = existing;
                return true;
            }

            if (!allowLateJoin && RegisteredCount > 0)
            {
                rejectReason = CoopJoinRejectReason.LateJoinDisabled;
                return false;
            }

            int freeSlot = -1;
            for (int i = 0; i < _players.Length; i++)
            {
                if (_players[i] == null)
                {
                    freeSlot = i;
                    break;
                }
            }

            if (freeSlot < 0)
            {
                rejectReason = CoopJoinRejectReason.SessionFull;
                return false;
            }

            var created = new CoopPlayerRunState(hello.PlayerKey, freeSlot, hello.DisplayName)
            {
                Connected = true,
                SyncComplete = false,
                ConnectedAtTick = serverTick
            };
            _players[freeSlot] = created;
            player = created;
            return true;
        }

        public bool TryGet(CoopPlayerKey key, out CoopPlayerRunState? player)
        {
            for (int i = 0; i < _players.Length; i++)
            {
                if (_players[i] != null && _players[i]!.Key == key)
                {
                    player = _players[i];
                    return true;
                }
            }

            player = null;
            return false;
        }

        public bool TryGetBySlot(int slot, out CoopPlayerRunState? player)
        {
            if (slot < 0 || slot >= _players.Length)
            {
                player = null;
                return false;
            }

            player = _players[slot];
            return player != null;
        }

        public bool MarkDisconnected(CoopPlayerKey key, long serverTick)
        {
            if (!TryGet(key, out CoopPlayerRunState? player) || player == null)
            {
                return false;
            }

            player.Connected = false;
            player.SyncComplete = false;
            player.DisconnectedAtTick = serverTick;
            return true;
        }

        public int CopySnapshots(CoopPlayerSnapshot[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int count = 0;
            for (int i = 0; i < _players.Length && count < destination.Length; i++)
            {
                if (_players[i] != null)
                {
                    destination[count++] = _players[i]!.Capture();
                }
            }

            return count;
        }

        public void ForEach(Action<CoopPlayerRunState> callback)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            for (int i = 0; i < _players.Length; i++)
            {
                if (_players[i] != null)
                {
                    callback(_players[i]!);
                }
            }
        }
    }
}
