using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Player-facing tool presentation/control definition. Collection rates, prices,
    /// ownership, and progression remain the responsibility of data/economy lanes.
    /// </summary>
    [CreateAssetMenu(fileName = "SpikeTool", menuName = "Steal Every Gem/Player/Spike Tool Definition")]
    public sealed class SpikeToolDefinition : ScriptableObject
    {
        [SerializeField] private string toolId = SpikeToolIds.Hands;
        [SerializeField] private string displayName = "Bare Hands";
        [SerializeField] private string useVerb = "GRAB";
        [SerializeField] private bool holdToUse;
        [SerializeField] private SpikeToolSocketRole socketRole = SpikeToolSocketRole.Centered;
        [SerializeField] private GameObject viewModelPrefab = null;

        public string ToolId => string.IsNullOrWhiteSpace(toolId) ? name : toolId;
        public string DisplayName => displayName;
        public string UseVerb => useVerb;
        public bool HoldToUse => holdToUse;
        public SpikeToolSocketRole SocketRole => socketRole;
        public GameObject ViewModelPrefab => viewModelPrefab;

        public static SpikeToolDefinition CreateRuntime(
            string id,
            string label,
            string verb,
            bool hold,
            SpikeToolSocketRole socket)
        {
            SpikeToolDefinition definition = CreateInstance<SpikeToolDefinition>();
            definition.name = "RuntimeTool_" + id;
            definition.toolId = id;
            definition.displayName = label;
            definition.useVerb = verb;
            definition.holdToUse = hold;
            definition.socketRole = socket;
            definition.hideFlags = HideFlags.HideAndDontSave;
            return definition;
        }
    }
}
