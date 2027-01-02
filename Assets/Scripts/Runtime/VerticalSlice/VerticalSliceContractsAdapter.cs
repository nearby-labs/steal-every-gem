#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Exact 1-to-1 identifier mapping between PlayableCore, foundation Data catalogs, and SpikePlayer hotbar ids.
    /// </summary>
    public static class VerticalSliceIdMap
    {
        public static DataToolId ToDataToolId(PlayableToolId tool)
        {
            int index = (int)tool;
            if (index < 0 || index >= EconomyCatalog.ToolCount)
            {
                return DataToolId.None;
            }

            return (DataToolId)(index + 1);
        }

        public static bool TryToPlayableToolId(DataToolId tool, out PlayableToolId playableTool)
        {
            int index = (int)tool - 1;
            if (index < 0 || index >= EconomyCatalog.ToolCount)
            {
                playableTool = PlayableToolId.BareHands;
                return false;
            }

            playableTool = (PlayableToolId)index;
            return true;
        }

        public static string ToSpikeToolId(PlayableToolId tool)
        {
            int index = (int)tool;
            if (index < 0 || index >= SpikeToolIds.All.Length)
            {
                return SpikeToolIds.Hands;
            }

            return SpikeToolIds.All[index];
        }

        public static bool TryParseSpikeToolId(string? spikeToolId, out PlayableToolId playableTool)
        {
            if (!string.IsNullOrEmpty(spikeToolId))
            {
                for (int i = 0; i < SpikeToolIds.All.Length; i++)
                {
                    if (string.Equals(spikeToolId, SpikeToolIds.All[i], StringComparison.OrdinalIgnoreCase))
                    {
                        playableTool = (PlayableToolId)i;
                        return true;
                    }
                }
            }

            playableTool = PlayableToolId.BareHands;
            return false;
        }

        public static DataChamberId ToDataChamberId(PlayableChamberId chamber)
        {
            return (DataChamberId)((int)chamber + 1);
        }

        public static DataGemId ToDataGemId(GemTypeId gem)
        {
            return (DataGemId)((int)gem + 1);
        }
    }

    /// <summary>
    /// Adapts PlayableCore.PlayerEconomy tool ownership/selection to the Core IPlayerToolbelt contract
    /// and emits ActiveToolChangedEvent on IEventBus whenever the equipped tool changes.
    /// </summary>
    public sealed class VerticalSliceToolbeltAdapter : IPlayerToolbelt
    {
        private readonly IEventBus _eventBus;
        private GameSimulation _simulation;

        public VerticalSliceToolbeltAdapter(GameSimulation simulation, IEventBus eventBus)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public int PlayerIndex => 0;

        public DataToolId ActiveTool => VerticalSliceIdMap.ToDataToolId(_simulation.Economy.EquippedTool);

        public PlayableToolId ActivePlayableTool => _simulation.Economy.EquippedTool;

        public void AttachSimulation(GameSimulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        public bool IsToolUnlocked(DataToolId tool)
        {
            return VerticalSliceIdMap.TryToPlayableToolId(tool, out PlayableToolId playableTool)
                && _simulation.Economy.OwnsTool(playableTool);
        }

        public bool TrySelectTool(DataToolId tool)
        {
            if (!VerticalSliceIdMap.TryToPlayableToolId(tool, out PlayableToolId playableTool))
            {
                return false;
            }

            DataToolId previous = ActiveTool;
            if (!_simulation.Economy.TryEquip(playableTool))
            {
                return false;
            }

            DataToolId current = ActiveTool;
            if (previous != current)
            {
                _eventBus.Publish(new ActiveToolChangedEvent(PlayerIndex, previous, current));
            }

            return true;
        }

        public bool TrySelectSpikeTool(string? spikeToolId)
        {
            if (!VerticalSliceIdMap.TryParseSpikeToolId(spikeToolId, out PlayableToolId playableTool))
            {
                return false;
            }

            return TrySelectTool(VerticalSliceIdMap.ToDataToolId(playableTool));
        }

        public void UnlockTool(DataToolId tool)
        {
            if (!VerticalSliceIdMap.TryToPlayableToolId(tool, out PlayableToolId playableTool))
            {
                return;
            }

            if (_simulation.Economy.OwnsTool(playableTool))
            {
                return;
            }

            _simulation.Economy.TryPurchaseTool(playableTool);
        }

        public PlayerToolbeltSnapshot CaptureState()
        {
            var unlocked = new List<DataToolId>(EconomyCatalog.ToolCount);
            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                var tool = (PlayableToolId)i;
                if (_simulation.Economy.OwnsTool(tool))
                {
                    unlocked.Add(VerticalSliceIdMap.ToDataToolId(tool));
                }
            }

            return new PlayerToolbeltSnapshot
            {
                PlayerIndex = PlayerIndex,
                ActiveTool = ActiveTool,
                UnlockedTools = unlocked.ToArray()
            };
        }

        public void RestoreState(PlayerToolbeltSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            TrySelectTool(snapshot.ActiveTool);
        }
    }

    /// <summary>
    /// Bridges SpikeToolHotbarController's player tool-use and equip events into deterministic vertical-slice
    /// extraction input, keeping mouse/gamepad input and viewmodel kick animations unified.
    /// </summary>
    public sealed class VerticalSliceToolUseBridge : IDisposable
    {
        private readonly VerticalSliceToolbeltAdapter _toolbelt;
        private readonly Func<bool> _isInputAllowed;
        private SpikeToolHotbarController? _hotbar;
        private bool _pendingClickBurst;
        private bool _holdActive;

        public VerticalSliceToolUseBridge(VerticalSliceToolbeltAdapter toolbelt, Func<bool>? isInputAllowed = null)
        {
            _toolbelt = toolbelt ?? throw new ArgumentNullException(nameof(toolbelt));
            _isInputAllowed = isInputAllowed ?? (() => true);
        }

        public bool HasPendingClickBurst => _pendingClickBurst && _isInputAllowed();

        public bool IsHoldActive
        {
            get
            {
                if (!_isInputAllowed())
                {
                    _holdActive = false;
                    _pendingClickBurst = false;
                    return false;
                }

                return _holdActive;
            }
        }

        public string LastEquippedToolId { get; private set; } = string.Empty;

        public int ClickPulseCount { get; private set; }

        public void Bind(SpikeToolHotbarController hotbar)
        {
            if (hotbar == null)
            {
                throw new ArgumentNullException(nameof(hotbar));
            }

            Unbind();
            _hotbar = hotbar;
            _hotbar.ToolEquipped += HandleToolEquipped;
            _hotbar.ToolUnequipped += HandleToolUnequipped;
            _hotbar.ToolUsePulsed += HandleToolUsePulsed;
            _hotbar.ToolUseStarted += HandleToolUseStarted;
            _hotbar.ToolUseHeld += HandleToolUseHeld;
            _hotbar.ToolUseStopped += HandleToolUseStopped;

            if (_hotbar.ActiveDefinition != null)
            {
                OnToolEquipped(_hotbar.ActiveDefinition.ToolId);
            }
            else if (!string.IsNullOrEmpty(_hotbar.State.SelectedToolId))
            {
                OnToolEquipped(_hotbar.State.SelectedToolId);
            }
        }

        public void Unbind()
        {
            if (_hotbar == null)
            {
                return;
            }

            _hotbar.ToolEquipped -= HandleToolEquipped;
            _hotbar.ToolUnequipped -= HandleToolUnequipped;
            _hotbar.ToolUsePulsed -= HandleToolUsePulsed;
            _hotbar.ToolUseStarted -= HandleToolUseStarted;
            _hotbar.ToolUseHeld -= HandleToolUseHeld;
            _hotbar.ToolUseStopped -= HandleToolUseStopped;
            _hotbar = null;
            ResetUseState();
        }

        public void Dispose()
        {
            Unbind();
        }

        public bool ConsumeClickBurst()
        {
            if (!_pendingClickBurst)
            {
                return false;
            }

            _pendingClickBurst = false;
            return _isInputAllowed();
        }

        public void ResetUseState()
        {
            _pendingClickBurst = false;
            _holdActive = false;
        }

        public void OnToolEquipped(string toolId)
        {
            LastEquippedToolId = toolId ?? string.Empty;
            _pendingClickBurst = false;
            _holdActive = false;
            _toolbelt.TrySelectSpikeTool(toolId);
        }

        public void OnToolUsePulsed(string toolId)
        {
            if (!_isInputAllowed())
            {
                ResetUseState();
                return;
            }

            if (!TryResolveActiveTool(toolId, ToolUseMode.Click))
            {
                return;
            }

            _pendingClickBurst = true;
            ClickPulseCount++;
        }

        public void OnToolUseStarted(string toolId)
        {
            if (!_isInputAllowed())
            {
                ResetUseState();
                return;
            }

            if (!TryResolveActiveTool(toolId, ToolUseMode.Hold))
            {
                _holdActive = false;
                return;
            }

            _holdActive = true;
        }

        public void OnToolUseHeld(string toolId)
        {
            if (!_isInputAllowed() || !TryResolveActiveTool(toolId, ToolUseMode.Hold))
            {
                _holdActive = false;
                return;
            }

            _holdActive = true;
        }

        public void OnToolUseStopped(string toolId)
        {
            _holdActive = false;
        }

        private bool TryResolveActiveTool(string? toolId, ToolUseMode expectedMode)
        {
            if (!VerticalSliceIdMap.TryParseSpikeToolId(toolId, out PlayableToolId playableTool))
            {
                return false;
            }

            if (playableTool != _toolbelt.ActivePlayableTool)
            {
                return false;
            }

            return EconomyCatalog.GetTool(playableTool).UseMode == expectedMode;
        }

        private void HandleToolEquipped(SpikeToolDefinition definition)
        {
            if (definition != null)
            {
                OnToolEquipped(definition.ToolId);
            }
        }

        private void HandleToolUnequipped(SpikeToolDefinition definition)
        {
            ResetUseState();
        }

        private void HandleToolUsePulsed(SpikeToolDefinition definition)
        {
            if (definition != null)
            {
                OnToolUsePulsed(definition.ToolId);
            }
        }

        private void HandleToolUseStarted(SpikeToolDefinition definition)
        {
            if (definition != null)
            {
                OnToolUseStarted(definition.ToolId);
            }
        }

        private void HandleToolUseHeld(SpikeToolDefinition definition, float deltaTime)
        {
            if (definition != null)
            {
                OnToolUseHeld(definition.ToolId);
            }
        }

        private void HandleToolUseStopped(SpikeToolDefinition definition)
        {
            if (definition != null)
            {
                OnToolUseStopped(definition.ToolId);
            }
        }
    }
}
