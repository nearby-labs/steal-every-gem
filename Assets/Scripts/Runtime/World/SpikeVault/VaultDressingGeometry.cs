using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    /// <summary>
    /// Pure geometry for the vault dressing, merged per surface. Nothing here has a collider, so free-standing pieces
    /// stay on station footprints and wall pieces stay within <see cref="MaxWallProtrusion"/>, inside the player's radius.
    /// </summary>
    internal sealed class VaultDressingGeometry
    {
        public const float MaxWallProtrusion = 0.32f;
        private const float CeilingLift = 0.13f;
        private const float DomeRadius = 4.55f;
        private const float DomeOpeningHalf = 4.75f;

        private static readonly VaultSurface[] JewelCycle =
        {
            VaultSurface.Sapphire,
            VaultSurface.Emerald,
            VaultSurface.Amethyst,
            VaultSurface.Ruby,
            VaultSurface.Topaz
        };

        private readonly SortedDictionary<VaultSurface, ProceduralMeshBuilder> builders =
            new SortedDictionary<VaultSurface, ProceduralMeshBuilder>();

        private VaultDressingGeometry()
        {
        }

        public IEnumerable<VaultSurface> Surfaces => builders.Keys;

        public static VaultDressingGeometry Build(VaultPrototypeDefinition definition, VaultStationLayout stations)
        {
            var geometry = new VaultDressingGeometry();
            geometry.AddPilasters(definition);
            geometry.AddCornice(definition);
            geometry.AddCeiling(definition);
            geometry.AddStainedGlassDome(definition);
            geometry.AddVaultDoor(definition);
            geometry.AddPitInlay(definition);
            geometry.AddFenceStation(stations.Fence);
            geometry.AddMarketStation(stations.Market);
            geometry.AddFacetsStation(stations.Facets);
            return geometry;
        }

        public ProceduralMeshBuilder GetBuilder(VaultSurface surface)
        {
            if (!builders.TryGetValue(surface, out ProceduralMeshBuilder builder))
            {
                builder = new ProceduralMeshBuilder();
                builders.Add(surface, builder);
            }

            return builder;
        }

        private void AddPilasters(VaultPrototypeDefinition definition)
        {
            float halfWidth = definition.lobbyWidth * 0.5f;
            float halfDepth = definition.lobbyDepth * 0.5f;
            float height = definition.wallHeight - 0.2f;
            float underBalcony = definition.balconyHeight - 0.12f;

            Quaternion south = Quaternion.identity;
            Quaternion north = Quaternion.Euler(0f, 180f, 0f);
            Quaternion west = Quaternion.Euler(0f, 90f, 0f);
            Quaternion east = Quaternion.Euler(0f, -90f, 0f);

            int jewel = 0;
            foreach (float x in new[] { -13f, -7.4f, 7.4f, 13f })
            {
                AddPilaster(new LocalFrame(new Vector3(x, 0f, -halfDepth), south), height, jewel++);
            }

            foreach (float x in new[] { -3.6f, 3.6f })
            {
                AddPilaster(new LocalFrame(new Vector3(x, 0f, -halfDepth), south), underBalcony, jewel++);
            }

            foreach (float x in new[] { -13.4f, -8.2f, -4f, 4f, 8.2f, 13.4f })
            {
                AddPilaster(new LocalFrame(new Vector3(x, 0f, halfDepth), north), height, jewel++);
            }

            foreach (float z in new[] { -10.4f, -5.8f, 0.5f, 4.3f, 8.1f })
            {
                AddPilaster(new LocalFrame(new Vector3(-halfWidth, 0f, z), west), height, jewel++);
            }

            foreach (float z in new[] { -10.4f, -6.6f, -2.8f, 0.6f, 10.2f })
            {
                AddPilaster(new LocalFrame(new Vector3(halfWidth, 0f, z), east), height, jewel++);
            }
        }

        /// <summary>Fluted pilaster with a jewelled sconce. Local +Z points into the room.</summary>
        private void AddPilaster(LocalFrame frame, float height, int jewelIndex)
        {
            Box(VaultSurface.DarkSteel, frame, new Vector3(0f, 0.17f, 0.15f), new Vector3(0.78f, 0.34f, 0.30f));
            Box(VaultSurface.Brass, frame, new Vector3(0f, 0.365f, 0.145f), new Vector3(0.70f, 0.05f, 0.28f));
            Box(VaultSurface.Malachite, frame, new Vector3(0f, height * 0.5f, 0.07f), new Vector3(0.58f, height, 0.14f));
            for (int flute = -1; flute <= 1; flute++)
            {
                Box(
                    VaultSurface.DarkSteel,
                    frame,
                    new Vector3(flute * 0.18f, height * 0.5f, 0.16f),
                    new Vector3(0.10f, height - 1.1f, 0.06f));
            }

            for (int step = 0; step < 3; step++)
            {
                Box(
                    step == 1 ? VaultSurface.DarkSteel : VaultSurface.Brass,
                    frame,
                    new Vector3(0f, height - 0.42f + step * 0.14f, 0.12f + step * 0.02f),
                    new Vector3(0.62f + step * 0.09f, 0.12f, 0.24f + step * 0.035f));
            }

            float sconceY = Mathf.Min(3.1f, height - 1.05f);
            Box(VaultSurface.Brass, frame, new Vector3(0f, sconceY, 0.205f), new Vector3(0.24f, 0.62f, 0.03f));
            Box(VaultSurface.LampGlow, frame, new Vector3(-0.155f, sconceY, 0.20f), new Vector3(0.03f, 0.5f, 0.03f));
            Box(VaultSurface.LampGlow, frame, new Vector3(0.155f, sconceY, 0.20f), new Vector3(0.03f, 0.5f, 0.03f));
            Jewel(JewelCycle[jewelIndex % JewelCycle.Length], frame, new Vector3(0f, sconceY, 0.225f), 0.085f, 0.22f, 6);
        }

        private void AddCornice(VaultPrototypeDefinition definition)
        {
            float halfWidth = definition.lobbyWidth * 0.5f;
            float halfDepth = definition.lobbyDepth * 0.5f;
            float top = definition.wallHeight + CeilingLift;
            for (int step = 0; step < 3; step++)
            {
                float depth = 0.12f + step * 0.09f;
                float y = top - 0.30f + step * 0.11f;
                VaultSurface surface = step == 1 ? VaultSurface.Midnight : VaultSurface.Brass;
                foreach (int side in new[] { -1, 1 })
                {
                    Box(surface, LocalFrame.World, new Vector3(0f, y, side * (halfDepth - depth * 0.5f)), new Vector3(definition.lobbyWidth, 0.09f, depth));
                    Box(surface, LocalFrame.World, new Vector3(side * (halfWidth - depth * 0.5f), y, 0f), new Vector3(depth, 0.09f, definition.lobbyDepth));
                }
            }

            foreach (int side in new[] { -1, 1 })
            {
                Box(VaultSurface.DarkSteel, LocalFrame.World, new Vector3(0f, 0.1f, side * (halfDepth - 0.05f)), new Vector3(definition.lobbyWidth, 0.2f, 0.1f));
                Box(VaultSurface.DarkSteel, LocalFrame.World, new Vector3(side * (halfWidth - 0.05f), 0.1f, 0f), new Vector3(0.1f, 0.2f, definition.lobbyDepth));
            }
        }

        private void AddCeiling(VaultPrototypeDefinition definition)
        {
            const int segments = 48;
            float y = definition.wallHeight + CeilingLift;
            float halfWidth = definition.lobbyWidth * 0.5f;
            float halfDepth = definition.lobbyDepth * 0.5f;
            Vector3 center = DomeCenter(definition, y);
            float left = center.x - DomeOpeningHalf;
            float right = center.x + DomeOpeningHalf;
            float back = center.z - DomeOpeningHalf;
            float front = center.z + DomeOpeningHalf;

            CeilingRectangle(-halfWidth, left, -halfDepth, halfDepth, y);
            CeilingRectangle(right, halfWidth, -halfDepth, halfDepth, y);
            CeilingRectangle(left, right, -halfDepth, back, y);
            CeilingRectangle(left, right, front, halfDepth, y);

            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float b = (i + 1) / (float)segments * Mathf.PI * 2f;
                GetBuilder(VaultSurface.Midnight).AddQuad(
                    center + Radial(a) * DomeRadius,
                    center + Radial(b) * DomeRadius,
                    center + VaultPitGeometry.EvaluateRectanglePosition(b, DomeOpeningHalf, DomeOpeningHalf),
                    center + VaultPitGeometry.EvaluateRectanglePosition(a, DomeOpeningHalf, DomeOpeningHalf),
                    Vector3.down);
            }

            const float pitch = 2.3f;
            for (float x = -halfWidth + pitch; x < halfWidth - 1f; x += pitch)
            {
                if (x < left || x > right)
                {
                    Box(VaultSurface.Brass, LocalFrame.World, new Vector3(x, y - 0.025f, 0f), new Vector3(0.06f, 0.05f, definition.lobbyDepth));
                }
            }

            for (float z = -halfDepth + pitch; z < halfDepth - 1f; z += pitch)
            {
                if (z < back || z > front)
                {
                    Box(VaultSurface.Brass, LocalFrame.World, new Vector3(0f, y - 0.025f, z), new Vector3(definition.lobbyWidth, 0.05f, 0.06f));
                }
            }
        }

        private void CeilingRectangle(float minX, float maxX, float minZ, float maxZ, float y)
        {
            GetBuilder(VaultSurface.Midnight).AddQuad(
                new Vector3(minX, y, minZ),
                new Vector3(maxX, y, minZ),
                new Vector3(maxX, y, maxZ),
                new Vector3(minX, y, maxZ),
                Vector3.down);
        }

        private void AddStainedGlassDome(VaultPrototypeDefinition definition)
        {
            const int segments = 24;
            float bottomY = definition.wallHeight + CeilingLift;
            float topY = definition.skylightHeight + 0.22f;
            float topRadius = definition.skylightTopRadius + 0.12f;
            float middleRadius = Mathf.Lerp(DomeRadius, topRadius, 0.42f);
            float middleY = Mathf.Lerp(bottomY, topY, 0.56f);
            VaultSurface[] glass = { VaultSurface.StainedBlue, VaultSurface.StainedViolet, VaultSurface.StainedTeal };
            Vector3 axis = DomeCenter(definition, 0f);

            for (int i = 0; i < segments; i++)
            {
                Vector3 radialA = Radial(i / (float)segments * Mathf.PI * 2f);
                Vector3 radialB = Radial((i + 1) / (float)segments * Mathf.PI * 2f);
                Vector3 bottomA = axis + radialA * DomeRadius + Vector3.up * bottomY;
                Vector3 bottomB = axis + radialB * DomeRadius + Vector3.up * bottomY;
                Vector3 middleA = axis + radialA * middleRadius + Vector3.up * middleY;
                Vector3 middleB = axis + radialB * middleRadius + Vector3.up * middleY;
                Vector3 topA = axis + radialA * topRadius + Vector3.up * topY;
                Vector3 topB = axis + radialB * topRadius + Vector3.up * topY;
                Vector3 inside = axis + Vector3.up * bottomY;

                FacetQuad(glass[i % glass.Length], bottomA, bottomB, middleB, middleA, inside);
                FacetQuad(glass[(i + 1) % glass.Length], middleA, middleB, topB, topA, inside);
                if (i % 2 == 0)
                {
                    GetBuilder(VaultSurface.Brass).AddCylinderBetween(bottomA, middleA, 0.04f, 5, false);
                    GetBuilder(VaultSurface.Brass).AddCylinderBetween(middleA, topA, 0.035f, 5, false);
                }
            }

            GetBuilder(VaultSurface.Brass).AddTube(CirclePath(axis + Vector3.up * bottomY, DomeRadius, 48), 0.085f, 6, true);
            GetBuilder(VaultSurface.Brass).AddTube(CirclePath(axis + Vector3.up * middleY, middleRadius, 36), 0.05f, 5, true);
            Disc(VaultSurface.SkyPane, axis + Vector3.up * topY, Vector3.down, Vector3.right, Vector3.forward, topRadius, segments);
        }

        /// <summary>Round strongroom door on the wall the player faces at spawn.</summary>
        private void AddVaultDoor(VaultPrototypeDefinition definition)
        {
            const float radius = 1.72f;
            var frame = new LocalFrame(new Vector3(0f, 1.96f, -definition.lobbyDepth * 0.5f), Quaternion.identity);

            Box(VaultSurface.Midnight, frame, new Vector3(0f, -0.06f, 0.03f), new Vector3(5.3f, 3.8f, 0.06f));
            foreach (int side in new[] { -1, 1 })
            {
                for (int step = 0; step < 3; step++)
                {
                    Box(
                        step == 1 ? VaultSurface.DarkSteel : VaultSurface.Brass,
                        frame,
                        new Vector3(side * (2.56f - step * 0.17f), -0.3f - step * 0.3f, 0.07f + step * 0.02f),
                        new Vector3(0.13f, 3.3f - step * 0.6f, 0.14f));
                }
            }

            Cylinder(VaultSurface.DarkSteel, frame, 0.04f, 0.13f, radius + 0.16f, 40);
            Ring(VaultSurface.LampGlow, frame, 0.135f, radius + 0.055f, 0.028f, 40);
            Cylinder(VaultSurface.DarkSteel, frame, 0.10f, 0.20f, radius, 40);
            Ring(VaultSurface.Brass, frame, 0.20f, radius - 0.06f, 0.05f, 40);
            Ring(VaultSurface.Brass, frame, 0.205f, 1.12f, 0.035f, 32);
            Cylinder(VaultSurface.Malachite, frame, 0.18f, 0.215f, 1.08f, 32);

            for (int bolt = 0; bolt < 15; bolt++)
            {
                Vector3 direction = RadialXY(bolt / 15f * Mathf.PI * 2f);
                Vector3 position = direction * 1.39f;
                if (bolt % 3 == 0)
                {
                    Jewel(JewelCycle[bolt / 3], frame, position + Vector3.forward * 0.20f, 0.11f, 0.11f, 8, 0.07f);
                }
                else
                {
                    GetBuilder(VaultSurface.Brass).AddCylinderBetween(
                        frame.Point(position + Vector3.forward * 0.19f),
                        frame.Point(position + Vector3.forward * 0.245f),
                        0.075f,
                        8,
                        true);
                }
            }

            const int spokes = 5;
            for (int spoke = 0; spoke < spokes; spoke++)
            {
                Vector3 direction = RadialXY((spoke + 0.25f) / spokes * Mathf.PI * 2f);
                GetBuilder(VaultSurface.Brass).AddCylinderBetween(
                    frame.Point(Vector3.forward * 0.25f),
                    frame.Point(direction * 0.88f + Vector3.forward * 0.25f),
                    0.032f,
                    6,
                    true);
            }

            Ring(VaultSurface.Brass, frame, 0.25f, 0.68f, 0.042f, 28);
            Cylinder(VaultSurface.Brass, frame, 0.21f, 0.285f, 0.24f, 16);
            Jewel(VaultSurface.Sapphire, frame, new Vector3(0f, 0f, 0.27f), 0.17f, 0.17f, 8, 0.045f);

            for (int hinge = -1; hinge <= 1; hinge += 2)
            {
                Box(VaultSurface.Brass, frame, new Vector3(-1.82f, hinge * 0.78f, 0.15f), new Vector3(0.52f, 0.26f, 0.16f));
            }
        }

        private void AddPitInlay(VaultPrototypeDefinition definition)
        {
            FloorBand(VaultSurface.Brass, definition, 1.12f, 1.19f);
            FloorBand(VaultSurface.Malachite, definition, 1.19f, 1.55f);
            FloorBand(VaultSurface.Brass, definition, 1.55f, 1.62f);

            const int diamonds = 48;
            for (int i = 0; i < diamonds; i++)
            {
                float theta = (i + 0.5f) / diamonds * Mathf.PI * 2f;
                Vector3 center = PitPoint(definition, theta, 0.02f, 1.37f);
                Vector3 outward = Radial(theta);
                var tangent = new Vector3(-outward.z, 0f, outward.x);
                GetBuilder(JewelCycle[i % JewelCycle.Length]).AddQuad(
                    center + outward * 0.13f,
                    center + tangent * 0.2f,
                    center - outward * 0.13f,
                    center - tangent * 0.2f,
                    Vector3.up);
            }

            GetBuilder(VaultSurface.LampGlow).AddTube(
                VaultArchitectureMeshFactory.CreatePitLoopPath(definition, -0.16f, -0.05f, 72),
                0.028f,
                5,
                true);

            int posts = definition.railPostCount;
            for (int i = 0; i < posts; i++)
            {
                Vector3 finial = PitPoint(definition, i / (float)posts * Mathf.PI * 2f, definition.railHeight + 0.11f, definition.railOutset);
                FreeJewel(JewelCycle[i % JewelCycle.Length], finial, 0.06f, 0.09f, 6);
            }
        }

        private void AddFenceStation(Vector3 position)
        {
            var frame = new LocalFrame(position, Quaternion.Euler(0f, -8f, 0f));
            Box(VaultSurface.DarkSteel, frame, new Vector3(0f, 0.04f, 0f), new Vector3(2.66f, 0.14f, 1.42f));
            Box(VaultSurface.Brass, frame, new Vector3(0f, 0.13f, 0f), new Vector3(2.52f, 0.05f, 1.30f));
            Box(VaultSurface.Brass, frame, new Vector3(0f, 1.455f, 0f), new Vector3(2.44f, 0.06f, 1.26f));

            foreach (int side in new[] { -1, 1 })
            {
                Box(VaultSurface.DarkSteel, frame, new Vector3(side * 1.25f, 0.78f, 0f), new Vector3(0.16f, 1.5f, 0.84f));
                Box(VaultSurface.Brass, frame, new Vector3(side * 1.25f, 1.55f, 0f), new Vector3(0.20f, 0.06f, 0.90f));
                Box(VaultSurface.Emerald, frame, new Vector3(side * 1.25f, 0.85f, -0.43f), new Vector3(0.06f, 1.1f, 0.03f));
            }

            for (int louver = 0; louver < 4; louver++)
            {
                Box(VaultSurface.Brass, frame, new Vector3(0.45f, 0.30f + louver * 0.12f, -0.60f), new Vector3(1.05f, 0.04f, 0.04f));
            }

            // Payout tray with its spill of coins.
            Box(VaultSurface.DarkSteel, frame, new Vector3(-0.55f, 0.48f, -0.67f), new Vector3(0.78f, 0.06f, 0.22f));
            Box(VaultSurface.Brass, frame, new Vector3(-0.55f, 0.53f, -0.79f), new Vector3(0.82f, 0.12f, 0.03f));
            for (int coin = 0; coin < 9; coin++)
            {
                Vector3 basePoint = new Vector3(-0.84f + coin % 5 * 0.145f, 0.51f + coin / 5 * 0.02f, -0.645f - coin % 2 * 0.07f);
                GetBuilder(VaultSurface.Topaz).AddCylinderBetween(frame.Point(basePoint), frame.Point(basePoint + Vector3.up * (0.02f + coin % 3 * 0.016f)), 0.06f, 8, true);
            }

            // Hopper rising above and behind the sign gives the machine its silhouette.
            Quaternion lean = Quaternion.Euler(18f, 0f, 0f);
            Vector3 tubeCenter = new Vector3(0.72f, 1.78f, 0.1f);
            var hopper = new LocalFrame(position + tubeCenter + lean * Vector3.up * 0.86f, lean);
            Frustum(VaultSurface.Brass, hopper, 0f, 0.42f, 0.22f, 0.56f, 12);
            Frustum(VaultSurface.DarkSteel, hopper, 0.41f, 0.02f, 0.54f, 0.20f, 12);
            GetBuilder(VaultSurface.Brass).AddTube(hopper.Circle(0.42f, 0.56f, 20), 0.035f, 6, true);
            for (int gem = 0; gem < 7; gem++)
            {
                float angle = gem / 7f * Mathf.PI * 2f;
                float distance = gem == 0 ? 0f : 0.3f;
                FreeJewel(
                    JewelCycle[gem % JewelCycle.Length],
                    hopper.Point(new Vector3(Mathf.Cos(angle) * distance, 0.46f + (gem == 0 ? 0.12f : 0f), Mathf.Sin(angle) * distance)),
                    0.13f,
                    0.15f,
                    6);
            }
        }

        private void AddMarketStation(Vector3 position)
        {
            var frame = new LocalFrame(position, Quaternion.identity);
            const float halfLength = 2.62f;

            Box(VaultSurface.Midnight, frame, new Vector3(0.66f, 1.72f, 0f), new Vector3(0.08f, 3.3f, 5.3f));
            for (int slat = 0; slat < 9; slat++)
            {
                float z = -2.4f + slat * 0.6f;
                Box(VaultSurface.Brass, frame, new Vector3(0.61f, 1.72f, z), new Vector3(0.03f, 3.2f, 0.035f));
            }

            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = position + new Vector3(-0.7f, 0f, side * halfLength);
                GetBuilder(VaultSurface.Brass).AddCylinderBetween(foot, foot + Vector3.up * 3.55f, 0.07f, 8, true);
                Box(VaultSurface.DarkSteel, frame, new Vector3(-0.7f, 0.12f, side * halfLength), new Vector3(0.3f, 0.3f, 0.3f));
                FreeJewel(VaultSurface.Ruby, foot + Vector3.up * 3.78f, 0.13f, 0.2f, 6);
            }

            // Striped awning, kept above the sign's sight line from the lobby floor.
            const int stripes = 11;
            float stripeWidth = halfLength * 2f / stripes;
            for (int stripe = 0; stripe < stripes; stripe++)
            {
                float z0 = -halfLength + stripe * stripeWidth;
                float z1 = z0 + stripeWidth;
                VaultSurface surface = stripe % 2 == 0 ? VaultSurface.Ruby : VaultSurface.Midnight;
                Vector3 backA = position + new Vector3(0.62f, 4.05f, z0);
                Vector3 backB = position + new Vector3(0.62f, 4.05f, z1);
                Vector3 frontA = position + new Vector3(-1.55f, 3.52f, z0);
                Vector3 frontB = position + new Vector3(-1.55f, 3.52f, z1);
                Vector3 slopeNormal = Vector3.Cross(backB - backA, frontA - backA).normalized;
                slopeNormal = slopeNormal.y < 0f ? -slopeNormal : slopeNormal;
                GetBuilder(surface).AddQuad(backA, backB, frontB, frontA, slopeNormal);
                GetBuilder(surface).AddQuad(backA, backB, frontB, frontA, -slopeNormal);

                Vector3 tip = (frontA + frontB) * 0.5f + Vector3.down * 0.17f;
                Triangle(surface, frontA, frontB, tip, Vector3.left);
            }

            GetBuilder(VaultSurface.Brass).AddCylinderBetween(
                position + new Vector3(-1.55f, 3.53f, -halfLength),
                position + new Vector3(-1.55f, 3.53f, halfLength),
                0.035f,
                6,
                true);

            // Counter face: brass rails framing a row of set rubies.
            Box(VaultSurface.Brass, frame, new Vector3(-0.7f, 1.115f, 0f), new Vector3(1.2f, 0.05f, 4.9f));
            foreach (float y in new[] { 0.2f, 0.88f })
            {
                Box(VaultSurface.Brass, frame, new Vector3(-1.265f, y, 0f), new Vector3(0.03f, 0.05f, 4.8f));
            }

            var face = new LocalFrame(position + new Vector3(-1.25f, 0.54f, 0f), Quaternion.Euler(0f, -90f, 0f));
            for (int i = 0; i < 7; i++)
            {
                Jewel(i % 2 == 0 ? VaultSurface.Ruby : VaultSurface.Amethyst, face, new Vector3(-2.1f + i * 0.7f, 0f, 0f), 0.14f, 0.2f, 6, 0.06f);
            }
        }

        private void AddFacetsStation(Vector3 position)
        {
            var frame = new LocalFrame(position, Quaternion.identity);
            Box(VaultSurface.Brass, frame, new Vector3(0.85f, 0.975f, 0f), new Vector3(1.25f, 0.05f, 4.4f));
            Box(VaultSurface.DarkSteel, frame, new Vector3(0.85f, 0.06f, 0f), new Vector3(1.22f, 0.12f, 4.36f));
            Box(VaultSurface.Brass, frame, new Vector3(1.435f, 0.16f, 0f), new Vector3(0.03f, 0.04f, 4.3f));

            var face = new LocalFrame(position + new Vector3(1.425f, 0.54f, 0f), Quaternion.Euler(0f, 90f, 0f));
            for (int i = 0; i < 5; i++)
            {
                Jewel(VaultSurface.Sapphire, face, new Vector3(-1.6f + i * 0.8f, 0f, 0f), 0.16f, 0.24f, 4, 0.06f);
            }

            for (int board = 0; board < 3; board++)
            {
                float z = -1.35f + board * 1.35f;
                foreach (int side in new[] { -1, 1 })
                {
                    Box(VaultSurface.Brass, frame, new Vector3(0.25f, 1.28f, z + side * 0.56f), new Vector3(0.14f, 0.98f, 0.05f));
                    Box(VaultSurface.Brass, frame, new Vector3(0.25f, 1.28f + side * 0.465f, z), new Vector3(0.14f, 0.05f, 1.1f));
                }

                var boardFace = new LocalFrame(position + new Vector3(0.31f, 1.28f, z), Quaternion.Euler(0f, 90f, 0f));
                for (int cut = 0; cut < 7; cut++)
                {
                    Vector3 offset = cut == 0 ? Vector3.zero : RadialXY(cut / 6f * Mathf.PI * 2f) * 0.29f;
                    Jewel(JewelCycle[(board + cut) % JewelCycle.Length], boardFace, offset, cut == 0 ? 0.13f : 0.075f, cut == 0 ? 0.13f : 0.075f, 6, 0.05f);
                }
            }

            // Sunburst and master-cut sapphire crown the sign from behind.
            var wall = new LocalFrame(new Vector3(position.x - 0.72f, position.y + 2.95f, position.z), Quaternion.Euler(0f, 90f, 0f));
            const int rays = 13;
            for (int ray = 0; ray < rays; ray++)
            {
                Vector3 direction = RadialXY(ray / (float)(rays - 1) * Mathf.PI);
                float length = ray % 2 == 0 ? 1.75f : 1.3f;
                GetBuilder(ray % 2 == 0 ? VaultSurface.Brass : VaultSurface.DarkSteel).AddCylinderBetween(
                    wall.Point(direction * 0.5f),
                    wall.Point(direction * length),
                    0.035f,
                    5,
                    true);
                if (ray % 2 == 0)
                {
                    Jewel(VaultSurface.Sapphire, wall, direction * (length + 0.09f), 0.07f, 0.07f, 4, 0.06f);
                }
            }

            Vector3 crown = position + new Vector3(0.3f, 3.16f, 0f);
            FreeJewel(VaultSurface.Sapphire, crown, 0.44f, 0.5f, 8);
            GetBuilder(VaultSurface.Brass).AddTube(CirclePath(crown, 0.47f, 20), 0.03f, 6, true);
            GetBuilder(VaultSurface.Brass).AddCylinderBetween(
                new Vector3(position.x - 0.78f, crown.y, crown.z),
                crown + Vector3.left * 0.46f,
                0.045f,
                6,
                true);
        }

        private void Box(VaultSurface surface, LocalFrame frame, Vector3 center, Vector3 size)
        {
            GetBuilder(surface).AddBox(frame.Point(center), size, frame.Rotation);
        }

        private void Cylinder(VaultSurface surface, LocalFrame frame, float startZ, float endZ, float radius, int sides)
        {
            GetBuilder(surface).AddCylinderBetween(frame.Point(Vector3.forward * startZ), frame.Point(Vector3.forward * endZ), radius, sides, true);
        }

        private void Ring(VaultSurface surface, LocalFrame frame, float z, float radius, float tubeRadius, int points)
        {
            var path = new List<Vector3>(points);
            for (int i = 0; i < points; i++)
            {
                path.Add(frame.Point(RadialXY(i / (float)points * Mathf.PI * 2f) * radius + Vector3.forward * z));
            }

            GetBuilder(surface).AddTube(path, tubeRadius, 6, true);
        }

        /// <summary>Half gem set into a surface, with its table facing local +Z.</summary>
        private void Jewel(VaultSurface surface, LocalFrame frame, Vector3 center, float halfWidth, float halfHeight, int sides, float depth = 0.07f)
        {
            Vector3 inside = frame.Point(center - Vector3.forward * depth);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = RadialXY((i + 0.5f) / sides * Mathf.PI * 2f);
                Vector3 b = RadialXY((i + 1.5f) / sides * Mathf.PI * 2f);
                var girdle = new Vector3(halfWidth, halfHeight, 0f);
                Vector3 outerA = frame.Point(center + Vector3.Scale(a, girdle));
                Vector3 outerB = frame.Point(center + Vector3.Scale(b, girdle));
                Vector3 tableA = frame.Point(center + Vector3.Scale(a, girdle) * 0.55f + Vector3.forward * depth);
                Vector3 tableB = frame.Point(center + Vector3.Scale(b, girdle) * 0.55f + Vector3.forward * depth);
                FacetQuadOutward(surface, outerA, outerB, tableB, tableA, inside);
                Triangle(surface, frame.Point(center + Vector3.forward * depth), tableA, tableB, frame.Rotation * Vector3.forward);
            }
        }

        /// <summary>Free-standing brilliant with its table facing up.</summary>
        private void FreeJewel(VaultSurface surface, Vector3 center, float radius, float halfHeight, int sides)
        {
            Vector3 culet = center + Vector3.down * halfHeight;
            Vector3 table = center + Vector3.up * (halfHeight * 0.6f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Radial(i / (float)sides * Mathf.PI * 2f);
                Vector3 b = Radial((i + 1) / (float)sides * Mathf.PI * 2f);
                Vector3 girdleA = center + a * radius;
                Vector3 girdleB = center + b * radius;
                Vector3 tableA = table + a * (radius * 0.58f);
                Vector3 tableB = table + b * (radius * 0.58f);
                FacetQuadOutward(surface, girdleA, girdleB, tableB, tableA, center);
                Triangle(surface, table, tableA, tableB, Vector3.up);
                Vector3 pavilion = Vector3.Cross(girdleB - girdleA, culet - girdleA).normalized;
                pavilion = Vector3.Dot(pavilion, girdleA - center) < 0f ? -pavilion : pavilion;
                Triangle(surface, girdleA, girdleB, culet, pavilion);
            }
        }

        private void Frustum(VaultSurface surface, LocalFrame frame, float bottomY, float topY, float bottomRadius, float topRadius, int sides)
        {
            bool facesOutward = topY > bottomY;
            Vector3 inside = frame.Point(Vector3.up * ((bottomY + topY) * 0.5f));
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Radial(i / (float)sides * Mathf.PI * 2f);
                Vector3 b = Radial((i + 1) / (float)sides * Mathf.PI * 2f);
                Vector3 bottomA = frame.Point(a * bottomRadius + Vector3.up * bottomY);
                Vector3 bottomB = frame.Point(b * bottomRadius + Vector3.up * bottomY);
                Vector3 topA = frame.Point(a * topRadius + Vector3.up * topY);
                Vector3 topB = frame.Point(b * topRadius + Vector3.up * topY);
                if (facesOutward)
                {
                    FacetQuadOutward(surface, bottomA, bottomB, topB, topA, inside);
                }
                else
                {
                    FacetQuad(surface, bottomA, bottomB, topB, topA, frame.Point(Vector3.up * 4f));
                }
            }
        }

        private void FacetQuadOutward(VaultSurface surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Vector3 center = (a + b + c + d) * 0.25f;
            FacetQuad(surface, a, b, c, d, center + (center - inside));
        }

        /// <summary>Flat quad whose visible side faces <paramref name="viewer"/>.</summary>
        private void FacetQuad(VaultSurface surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 viewer)
        {
            Vector3 normal = Vector3.Cross(c - a, d - b).normalized;
            if (Vector3.Dot(normal, viewer - a) < 0f)
            {
                normal = -normal;
            }

            GetBuilder(surface).AddQuad(a, b, c, d, normal);
        }

        private void Triangle(VaultSurface surface, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            ProceduralMeshBuilder builder = GetBuilder(surface);
            int first = builder.AddVertex(a, normal, new Vector2(0f, 0f));
            int second = builder.AddVertex(b, normal, new Vector2(1f, 0f));
            int third = builder.AddVertex(c, normal, new Vector2(0.5f, 1f));
            builder.AddOrientedTriangle(first, second, third, normal);
        }

        private void Disc(VaultSurface surface, Vector3 center, Vector3 normal, Vector3 axisA, Vector3 axisB, float radius, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                float b = (i + 1) / (float)sides * Mathf.PI * 2f;
                Triangle(
                    surface,
                    center,
                    center + (axisA * Mathf.Cos(a) + axisB * Mathf.Sin(a)) * radius,
                    center + (axisA * Mathf.Cos(b) + axisB * Mathf.Sin(b)) * radius,
                    normal);
            }
        }

        private void FloorBand(VaultSurface surface, VaultPrototypeDefinition definition, float innerOffset, float outerOffset)
        {
            const int segments = 96;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float b = (i + 1) / (float)segments * Mathf.PI * 2f;
                GetBuilder(surface).AddQuad(
                    PitPoint(definition, a, 0.012f, innerOffset),
                    PitPoint(definition, b, 0.012f, innerOffset),
                    PitPoint(definition, b, 0.012f, outerOffset),
                    PitPoint(definition, a, 0.012f, outerOffset),
                    Vector3.up);
            }
        }

        private static Vector3 PitPoint(VaultPrototypeDefinition definition, float theta, float y, float offset)
        {
            return VaultPitGeometry.EvaluatePlanPosition(theta, definition.pitSemiWidth, definition.pitSemiDepth, definition.pitPlan, y, offset);
        }

        private static Vector3 DomeCenter(VaultPrototypeDefinition definition, float y)
        {
            return new Vector3(definition.skylightOffset.x, y, definition.skylightOffset.y);
        }

        private static List<Vector3> CirclePath(Vector3 center, float radius, int points)
        {
            return new LocalFrame(center, Quaternion.identity).Circle(0f, radius, points);
        }

        private static Vector3 Radial(float theta)
        {
            return new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
        }

        private static Vector3 RadialXY(float theta)
        {
            return new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0f);
        }

        private readonly struct LocalFrame
        {
            public static readonly LocalFrame World = new LocalFrame(Vector3.zero, Quaternion.identity);

            private readonly Vector3 origin;

            public LocalFrame(Vector3 origin, Quaternion rotation)
            {
                this.origin = origin;
                Rotation = rotation;
            }

            public Quaternion Rotation { get; }

            public Vector3 Point(Vector3 local)
            {
                return origin + Rotation * local;
            }

            public List<Vector3> Circle(float y, float radius, int points)
            {
                var path = new List<Vector3>(points);
                for (int i = 0; i < points; i++)
                {
                    path.Add(Point(Radial(i / (float)points * Mathf.PI * 2f) * radius + Vector3.up * y));
                }

                return path;
            }
        }
    }
}
