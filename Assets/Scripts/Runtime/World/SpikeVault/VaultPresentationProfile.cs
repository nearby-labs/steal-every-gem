using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    /// <summary>World positions of the interactive stations that the presentation layer dresses.</summary>
    public readonly struct VaultStationLayout
    {
        public VaultStationLayout(Vector3 fence, Vector3 market, Vector3 facets)
        {
            Fence = fence;
            Market = market;
            Facets = facets;
        }

        public Vector3 Fence { get; }
        public Vector3 Market { get; }
        public Vector3 Facets { get; }
    }

    /// <summary>Rendering budget for the vault presentation. CPU rasterizers get fewer lights, no shadows and fewer motes.</summary>
    public readonly struct VaultPresentationProfile
    {
        public static readonly VaultPresentationProfile Hardware = new VaultPresentationProfile(true, true, 40, 1f);
        public static readonly VaultPresentationProfile Software = new VaultPresentationProfile(false, false, 14, 1.3f);

        private VaultPresentationProfile(bool castShadows, bool pendantLights, int maxSparkleMotes, float ambientScale)
        {
            CastShadows = castShadows;
            PendantLights = pendantLights;
            MaxSparkleMotes = maxSparkleMotes;
            AmbientScale = ambientScale;
        }

        public bool CastShadows { get; }
        public bool PendantLights { get; }
        public int MaxSparkleMotes { get; }

        /// <summary>Compensates for disabled pendant lights so corners and signs stay readable.</summary>
        public float AmbientScale { get; }
    }
}
