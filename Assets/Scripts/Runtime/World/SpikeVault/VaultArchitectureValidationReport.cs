using System.Text;

namespace StealEveryGem.World.SpikeVault
{
    public sealed class VaultArchitectureValidationReport
    {
        internal VaultArchitectureValidationReport(
            int generatedChildCount,
            int meshCount,
            int missingMeshCount,
            int anchorCount,
            int vertexCount,
            int triangleCount,
            bool hasHatchAnchor,
            bool hasRopeAnchors,
            bool hasBalconySignageAnchor,
            bool hasLayerSignageAnchor,
            bool hasTeleportAnchor,
            bool hasInvalidMesh)
        {
            GeneratedChildCount = generatedChildCount;
            MeshCount = meshCount;
            MissingMeshCount = missingMeshCount;
            AnchorCount = anchorCount;
            VertexCount = vertexCount;
            TriangleCount = triangleCount;
            HasHatchAnchor = hasHatchAnchor;
            HasRopeAnchors = hasRopeAnchors;
            HasBalconySignageAnchor = hasBalconySignageAnchor;
            HasLayerSignageAnchor = hasLayerSignageAnchor;
            HasTeleportAnchor = hasTeleportAnchor;
            HasInvalidMesh = hasInvalidMesh;
        }

        public int GeneratedChildCount { get; }
        public int MeshCount { get; }
        public int MissingMeshCount { get; }
        public int AnchorCount { get; }
        public int VertexCount { get; }
        public int TriangleCount { get; }
        public bool HasHatchAnchor { get; }
        public bool HasRopeAnchors { get; }
        public bool HasBalconySignageAnchor { get; }
        public bool HasLayerSignageAnchor { get; }
        public bool HasTeleportAnchor { get; }
        public bool HasInvalidMesh { get; }

        public bool IsValid =>
            GeneratedChildCount > 0 &&
            MeshCount >= 12 &&
            MissingMeshCount == 0 &&
            !HasInvalidMesh &&
            HasHatchAnchor &&
            HasRopeAnchors &&
            HasBalconySignageAnchor &&
            HasLayerSignageAnchor &&
            HasTeleportAnchor;

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.Append("Vault architecture validation: ");
            builder.Append(IsValid ? "PASS" : "FAIL");
            builder.Append(" | children ").Append(GeneratedChildCount);
            builder.Append(" | meshes ").Append(MeshCount);
            builder.Append(" | vertices ").Append(VertexCount);
            builder.Append(" | triangles ").Append(TriangleCount);
            builder.Append(" | anchors ").Append(AnchorCount);
            builder.Append(" | missing meshes ").Append(MissingMeshCount);
            builder.Append(" | invalid mesh ").Append(HasInvalidMesh);
            builder.Append(" | hatch ").Append(HasHatchAnchor);
            builder.Append(" | rope ").Append(HasRopeAnchors);
            builder.Append(" | balcony signage ").Append(HasBalconySignageAnchor);
            builder.Append(" | layer signage ").Append(HasLayerSignageAnchor);
            builder.Append(" | teleport ").Append(HasTeleportAnchor);
            return builder.ToString();
        }
    }
}
