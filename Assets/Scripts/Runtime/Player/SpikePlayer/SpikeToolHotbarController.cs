using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Owns acquired tool slots, selection changes, first-person viewmodel equipping,
    /// and click/hold use input for the player-feel spike.
    /// </summary>
    public sealed class SpikeToolHotbarController : MonoBehaviour
    {
        [Serializable]
        public sealed class CatalogEntry
        {
            public string ToolId;
            public SpikeToolDefinition Definition;
            public bool InitiallyAvailable;
        }

        [SerializeField] private SpikeToolSocketSet socketSet;
        [SerializeField] private ViewmodelMotionTuning motionTuning = new ViewmodelMotionTuning();
        [SerializeField] private List<CatalogEntry> catalog = new List<CatalogEntry>();

        private readonly Dictionary<string, SpikeToolDefinition> _definitionsById = new Dictionary<string, SpikeToolDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SpikeToolDefinition> _ownedRuntimeDefinitions = new List<SpikeToolDefinition>();
        private readonly ViewmodelMotionState _motion = new ViewmodelMotionState();
        private SpikeToolViewSocket _activeSocket;
        private bool _initialized;
        private bool _isUsingTool;
        private float _holdPulseTimer;

        public PlayerHotbarState State { get; } = new PlayerHotbarState();
        public SpikeToolDefinition ActiveDefinition { get; private set; }
        public GameObject ActiveViewModel { get; private set; }
        public bool IsUsingTool => _isUsingTool;
        public ViewmodelMotionSample LastMotionSample { get; private set; }

        public event Action<SpikeToolDefinition> ToolEquipped;
        public event Action<SpikeToolDefinition> ToolUnequipped;
        public event Action<SpikeToolDefinition> ToolUsePulsed;
        public event Action<SpikeToolDefinition> ToolUseStarted;
        public event Action<SpikeToolDefinition, float> ToolUseHeld;
        public event Action<SpikeToolDefinition> ToolUseStopped;

        private void Awake()
        {
            if (socketSet == null)
            {
                socketSet = GetComponentInChildren<SpikeToolSocketSet>(true);
            }
        }

        private void OnDestroy()
        {
            State.SelectionChanged -= HandleSelectionChanged;
            for (int i = 0; i < _ownedRuntimeDefinitions.Count; i++)
            {
                if (_ownedRuntimeDefinitions[i] != null)
                {
                    DestroyUnityObject(_ownedRuntimeDefinitions[i]);
                }
            }

            _ownedRuntimeDefinitions.Clear();
        }

        public void Configure(SpikeToolSocketSet sockets)
        {
            socketSet = sockets;
            EnsureInitialized();
            AttachActiveViewModel();
        }

        public bool GrantTool(string toolId, bool select = false)
        {
            EnsureInitialized();
            SpikeToolDefinition definition;
            if (!_definitionsById.TryGetValue(toolId, out definition) || definition == null)
            {
                Debug.LogWarning($"No spike tool definition is registered for '{toolId}'.", this);
                return false;
            }

            return State.AddTool(definition.ToolId, select);
        }

        public bool RevokeTool(string toolId)
        {
            EnsureInitialized();
            return State.RemoveTool(toolId);
        }

        public void Tick(in PlayerInputFrame input, Vector2 appliedLookDegrees, float deltaTime, bool useInputAllowed = true)
        {
            EnsureInitialized();

            if (input.HotbarSelect > 0)
            {
                State.SelectOneBasedSlot(input.HotbarSelect);
            }

            if (input.HotbarDelta != 0)
            {
                State.Cycle(input.HotbarDelta);
            }

            _motion.AddLookInput(appliedLookDegrees);
            UpdateUseInput(input, deltaTime, useInputAllowed);
            LastMotionSample = _motion.Update(motionTuning, deltaTime);
            if (_activeSocket != null)
            {
                _activeSocket.ApplyMotion(LastMotionSample);
            }
        }

        private void UpdateUseInput(in PlayerInputFrame input, float deltaTime, bool useInputAllowed)
        {
            SpikeToolDefinition definition = ActiveDefinition;
            if (definition == null)
            {
                _isUsingTool = false;
                return;
            }

            if (!useInputAllowed)
            {
                if (_isUsingTool)
                {
                    StopUse(definition);
                }

                return;
            }

            if (!definition.HoldToUse)
            {
                if (input.InteractPressed)
                {
                    _motion.AddUseKick(motionTuning, 1f);
                    ToolUsePulsed?.Invoke(definition);
                }

                return;
            }

            if (!_isUsingTool && input.InteractPressed)
            {
                _isUsingTool = true;
                _holdPulseTimer = 0f;
                _motion.AddUseKick(motionTuning, 1f);
                ToolUseStarted?.Invoke(definition);
            }

            if (_isUsingTool)
            {
                if (input.InteractHeld)
                {
                    ToolUseHeld?.Invoke(definition, deltaTime);
                    _holdPulseTimer += deltaTime;
                    if (_holdPulseTimer >= motionTuning.HoldPulseInterval)
                    {
                        _holdPulseTimer = 0f;
                        _motion.AddUseKick(motionTuning, motionTuning.HoldPulseStrength);
                    }
                }
                else
                {
                    StopUse(definition);
                }
            }
        }

        private void StopUse(SpikeToolDefinition definition)
        {
            _isUsingTool = false;
            _holdPulseTimer = 0f;
            ToolUseStopped?.Invoke(definition);
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            BuildCatalogIfNeeded();
            _definitionsById.Clear();
            for (int i = 0; i < catalog.Count; i++)
            {
                CatalogEntry entry = catalog[i];
                if (entry == null || entry.Definition == null || string.IsNullOrWhiteSpace(entry.Definition.ToolId))
                {
                    continue;
                }

                string id = entry.Definition.ToolId;
                if (_definitionsById.ContainsKey(id))
                {
                    Debug.LogWarning($"Duplicate spike tool id '{id}' ignored.", this);
                    continue;
                }

                _definitionsById.Add(id, entry.Definition);
            }

            State.SelectionChanged += HandleSelectionChanged;
            bool grantedAny = false;
            for (int i = 0; i < catalog.Count; i++)
            {
                CatalogEntry entry = catalog[i];
                if (entry != null && entry.InitiallyAvailable && entry.Definition != null)
                {
                    grantedAny |= State.AddTool(entry.Definition.ToolId);
                }
            }

            if (!grantedAny && _definitionsById.ContainsKey(SpikeToolIds.Hands))
            {
                State.AddTool(SpikeToolIds.Hands);
            }
        }

        private void BuildCatalogIfNeeded()
        {
            if (catalog.Count != 0)
            {
                return;
            }

            AddRuntimeEntry(SpikeToolIds.Hands, "Bare Hands", "GRAB", false, SpikeToolSocketRole.Centered, true);
            AddRuntimeEntry(SpikeToolIds.Bucket, "Bucket", "SCOOP", false, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.Suitcase, "Suitcase", "PACK", false, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.GemVac, "Gem Vac", "VACUUM", true, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.BackpackVac, "Backpack Vac", "VACUUM", true, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.CargoNet, "Cargo Net", "THROW", false, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.NetLauncher, "Net Launcher", "FIRE", false, SpikeToolSocketRole.RightHand, false);
            AddRuntimeEntry(SpikeToolIds.TubeLance, "Tube Lance", "SUCK", true, SpikeToolSocketRole.Centered, false);
            AddRuntimeEntry(SpikeToolIds.LaserPointer, "Swarm Pointer", "POINT", true, SpikeToolSocketRole.RightHand, false);
        }

        private void AddRuntimeEntry(string id, string displayName, string useVerb, bool holdToUse, SpikeToolSocketRole role, bool initiallyAvailable)
        {
            SpikeToolDefinition definition = SpikeToolDefinition.CreateRuntime(id, displayName, useVerb, holdToUse, role);
            _ownedRuntimeDefinitions.Add(definition);
            catalog.Add(new CatalogEntry
            {
                ToolId = id,
                Definition = definition,
                InitiallyAvailable = initiallyAvailable
            });
        }

        private void HandleSelectionChanged(int index, string toolId)
        {
            if (string.IsNullOrEmpty(toolId))
            {
                UnequipActiveTool();
                return;
            }

            SpikeToolDefinition definition;
            if (!_definitionsById.TryGetValue(toolId, out definition) || definition == null)
            {
                UnequipActiveTool();
                return;
            }

            Equip(definition);
        }

        private void Equip(SpikeToolDefinition definition)
        {
            if (ActiveDefinition == definition && ActiveViewModel != null)
            {
                return;
            }

            if (_isUsingTool && ActiveDefinition != null)
            {
                StopUse(ActiveDefinition);
            }

            if (ActiveDefinition != null)
            {
                ToolUnequipped?.Invoke(ActiveDefinition);
            }

            ClearActiveViewModel();
            ActiveDefinition = definition;
            ActiveViewModel = definition.ViewModelPrefab != null
                ? Instantiate(definition.ViewModelPrefab)
                : SpikeToolViewmodelFactory.CreateViewmodel(definition.ToolId);
            ActiveViewModel.name = "ViewmodelInstance_" + definition.ToolId;
            AttachActiveViewModel();
            _motion.BeginEquip();
            ToolEquipped?.Invoke(definition);
        }

        private void UnequipActiveTool()
        {
            if (_isUsingTool && ActiveDefinition != null)
            {
                StopUse(ActiveDefinition);
            }

            if (ActiveDefinition != null)
            {
                ToolUnequipped?.Invoke(ActiveDefinition);
            }

            ActiveDefinition = null;
            ClearActiveViewModel();
        }

        private void AttachActiveViewModel()
        {
            if (ActiveViewModel == null || ActiveDefinition == null)
            {
                return;
            }

            _activeSocket = socketSet != null ? socketSet.GetSocket(ActiveDefinition.SocketRole) : null;
            if (_activeSocket != null)
            {
                _activeSocket.Attach(ActiveViewModel);
            }
            else
            {
                ActiveViewModel.transform.SetParent(transform, false);
                ActiveViewModel.transform.localPosition = Vector3.zero;
                ActiveViewModel.transform.localRotation = Quaternion.identity;
            }
        }

        private void ClearActiveViewModel()
        {
            if (ActiveViewModel == null)
            {
                return;
            }

            ActiveViewModel.SetActive(false);
            DestroyUnityObject(ActiveViewModel);
            ActiveViewModel = null;
            _activeSocket = null;
        }

        private static void DestroyUnityObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
