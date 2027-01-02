using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    public enum VaultAnchorRole
    {
        Hatch = 0,
        RopeDescentTop = 1,
        RopeDescentBottom = 2,
        BalconySignage = 3,
        LayerSignage = 4,
        TeleportPad = 5,
        FenceStation = 6,
        BlackMarketWall = 7,
        FacetsBoard = 8,
        PitAccess = 9
    }

    public sealed class VaultArchitectureAnchor : MonoBehaviour
    {
        [SerializeField] private VaultAnchorRole role;
        [SerializeField] private string displayLabel;
        [SerializeField] private string integrationHint;

        public VaultAnchorRole Role => role;
        public string DisplayLabel => displayLabel;
        public string IntegrationHint => integrationHint;

        internal void Configure(VaultAnchorRole anchorRole, string label, string hint)
        {
            role = anchorRole;
            displayLabel = label;
            integrationHint = hint;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = GetGizmoColor(role);
            Gizmos.DrawWireSphere(transform.position, 0.16f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 0.55f);
        }

        private static Color GetGizmoColor(VaultAnchorRole anchorRole)
        {
            switch (anchorRole)
            {
                case VaultAnchorRole.Hatch:
                case VaultAnchorRole.RopeDescentTop:
                case VaultAnchorRole.RopeDescentBottom:
                    return new Color(1f, 0.35f, 0.1f, 1f);
                case VaultAnchorRole.BalconySignage:
                case VaultAnchorRole.LayerSignage:
                    return new Color(1f, 0.78f, 0.15f, 1f);
                case VaultAnchorRole.TeleportPad:
                    return new Color(0.2f, 0.85f, 1f, 1f);
                default:
                    return new Color(0.35f, 1f, 0.45f, 1f);
            }
        }
    }
}
