using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    [CreateAssetMenu(
        fileName = "VaultPrototypeDefinition",
        menuName = "Steal Every Gem/Spike Vault/Prototype Definition",
        order = 100)]
    public sealed class VaultPrototypeDefinition : ScriptableObject
    {
        [Header("Lobby Footprint")]
        [Min(12f)] public float lobbyWidth = 30f;
        [Min(10f)] public float lobbyDepth = 24f;
        [Min(3f)] public float wallHeight = 6.2f;
        [Min(0.08f)] public float wallThickness = 0.22f;
        [Min(0.4f)] public float checkerTileSize = 1.2f;

        [Header("Pit")]
        public VaultPitPlan pitPlan = VaultPitPlan.Elliptical;
        [Min(3f)] public float pitSemiWidth = 8.6f;
        [Min(2f)] public float pitSemiDepth = 5.4f;
        [Min(2f)] public float pitDepth = 7.5f;
        [Range(32, 192)] public int radialSegments = 128;
        [Range(2, 12)] public int floorTransitionRings = 6;
        [Min(0.08f)] public float pitRimWidth = 0.42f;
        [Min(0.02f)] public float pitRimHeight = 0.055f;

        [Header("Rails")]
        [Min(0.35f)] public float railHeight = 1.05f;
        [Min(0.05f)] public float railOutset = 0.48f;
        [Min(0.015f)] public float upperRailRadius = 0.052f;
        [Min(0.01f)] public float lowerRailRadius = 0.032f;
        [Range(6, 40)] public int railPostCount = 20;

        [Header("Carpet")]
        [Min(0.8f)] public float carpetWidth = 3.25f;
        [Min(0.03f)] public float carpetRaise = 0.028f;
        [Min(0.3f)] public float carpetPitGap = 0.38f;

        [Header("Skylight")]
        [Min(2f)] public float skylightHeight = 8.6f;
        [Min(0.5f)] public float skylightTopRadius = 2.0f;
        [Min(0.8f)] public float skylightBottomRadius = 4.1f;
        public Vector2 skylightOffset = new Vector2(-0.8f, -1.2f);

        [Header("Balcony And Signage")]
        [Min(4f)] public float balconyWidth = 12.5f;
        [Min(0.8f)] public float balconyDepth = 1.7f;
        [Min(2f)] public float balconyHeight = 4.15f;
        [Min(0.5f)] public float signageWidth = 2.6f;
        [Min(0.3f)] public float signageHeight = 0.85f;

        [Header("Banners")]
        [Min(0.5f)] public float bannerWidth = 1.18f;
        [Min(1f)] public float bannerHeight = 3.1f;
        [Min(0f)] public float bannerWaveAmplitude = 0.035f;

        [Header("Hatch And Rope")]
        public Vector2 hatchOffset = new Vector2(1.3f, 0.15f);
        [Min(0.8f)] public float hatchWidth = 2.45f;
        [Min(0.8f)] public float hatchDepth = 1.85f;
        [Min(0.04f)] public float hatchThickness = 0.13f;
        public Vector2 ropeAnchorOffset = new Vector2(9.35f, -1.6f);

        [Header("Procedural Texture Overrides")]
        public Texture2D checkerTexture;
        public Texture2D wallTileTexture;
        public Texture2D carpetTexture;
        public Texture2D bannerWeaveTexture;

        [Header("Material Overrides")]
        public Material lobbyCheckerMaterial;
        public Material wallTileMaterial;
        public Material brassMaterial;
        public Material blackMetalMaterial;
        public Material carpetMaterial;
        public Material carpetAccentMaterial;
        public Material bannerRedMaterial;
        public Material bannerPurpleMaterial;
        public Material bannerGreenMaterial;
        public Material ropeMaterial;
        public Material skylightMaterial;
        public Material hatchMaterial;
        public Material pitFloorMaterial;

        [Header("Fallback Colors")]
        public Color wallBaseColor = new Color(0.018f, 0.105f, 0.078f, 1f);
        public Color brassColor = new Color(0.67f, 0.42f, 0.12f, 1f);
        public Color blackMetalColor = new Color(0.012f, 0.018f, 0.017f, 1f);
        public Color carpetColor = new Color(0.42f, 0.018f, 0.026f, 1f);
        public Color carpetAccentColor = new Color(0.9f, 0.58f, 0.14f, 1f);
        public Color bannerRedColor = new Color(0.48f, 0.025f, 0.04f, 1f);
        public Color bannerPurpleColor = new Color(0.24f, 0.035f, 0.33f, 1f);
        public Color bannerGreenColor = new Color(0.025f, 0.25f, 0.12f, 1f);
        public Color ropeColor = new Color(0.24f, 0.15f, 0.065f, 1f);
        public Color skylightColor = new Color(0.56f, 0.86f, 1f, 0.24f);
        public Color hatchColor = new Color(0.24f, 0.035f, 0.028f, 1f);
        public Color pitFloorColor = new Color(0.025f, 0.032f, 0.03f, 1f);

        public Vector3 GetHatchCenter()
        {
            return new Vector3(hatchOffset.x, -pitDepth + hatchThickness * 0.5f, hatchOffset.y);
        }

        private void OnValidate()
        {
            lobbyWidth = Mathf.Max(12f, lobbyWidth);
            lobbyDepth = Mathf.Max(10f, lobbyDepth);
            wallHeight = Mathf.Max(3f, wallHeight);
            wallThickness = Mathf.Max(0.08f, wallThickness);
            checkerTileSize = Mathf.Max(0.4f, checkerTileSize);
            pitSemiWidth = Mathf.Max(3f, pitSemiWidth);
            pitSemiDepth = Mathf.Max(2f, pitSemiDepth);
            pitDepth = Mathf.Max(2f, pitDepth);
            radialSegments = Mathf.Clamp(radialSegments, 32, 192);
            floorTransitionRings = Mathf.Clamp(floorTransitionRings, 2, 12);
            pitRimWidth = Mathf.Max(0.08f, pitRimWidth);
            pitRimHeight = Mathf.Max(0.02f, pitRimHeight);
            railHeight = Mathf.Max(0.35f, railHeight);
            railOutset = Mathf.Max(0.05f, railOutset);
            upperRailRadius = Mathf.Max(0.015f, upperRailRadius);
            lowerRailRadius = Mathf.Max(0.01f, lowerRailRadius);
            railPostCount = Mathf.Clamp(railPostCount, 6, 40);
            carpetWidth = Mathf.Max(0.8f, carpetWidth);
            carpetRaise = Mathf.Max(0.03f, carpetRaise);
            carpetPitGap = Mathf.Max(0.3f, carpetPitGap);
            skylightHeight = Mathf.Max(2f, skylightHeight);
            skylightTopRadius = Mathf.Max(0.5f, skylightTopRadius);
            skylightBottomRadius = Mathf.Max(0.8f, skylightBottomRadius);
            balconyWidth = Mathf.Max(4f, balconyWidth);
            balconyDepth = Mathf.Max(0.8f, balconyDepth);
            balconyHeight = Mathf.Max(2f, balconyHeight);
            signageWidth = Mathf.Max(0.5f, signageWidth);
            signageHeight = Mathf.Max(0.3f, signageHeight);
            bannerWidth = Mathf.Max(0.5f, bannerWidth);
            bannerHeight = Mathf.Max(1f, bannerHeight);
            bannerWaveAmplitude = Mathf.Max(0f, bannerWaveAmplitude);
            hatchWidth = Mathf.Max(0.8f, hatchWidth);
            hatchDepth = Mathf.Max(0.8f, hatchDepth);
            hatchThickness = Mathf.Max(0.04f, hatchThickness);
        }
    }
}
