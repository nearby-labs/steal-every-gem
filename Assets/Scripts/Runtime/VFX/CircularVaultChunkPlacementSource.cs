#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Canonical circular-vault visualization mapping used until the world lane supplies its authoritative spatial adapter.
    /// It maps integer ledger chunk grids onto elliptical chamber fills with deterministic square-to-disc warping.
    /// </summary>
    public sealed class CircularVaultChunkPlacementSource : IGemVisualChunkPlacementSource
    {
        private readonly Vector3 _vaultCenter;
        private readonly Vector3 _strongroomCenter;
        private readonly Vector3 _hoardCenter;
        private readonly float _vaultRadius;
        private readonly float _strongroomRadius;
        private readonly float _hoardRadius;
        private readonly float _excavationDepth;

        public CircularVaultChunkPlacementSource()
            : this(
                new Vector3(0.0f, 0.0f, 0.0f),
                new Vector3(0.0f, -18.0f, 0.0f),
                new Vector3(0.0f, -44.0f, 0.0f),
                11.5f,
                18.0f,
                29.0f,
                2.4f)
        {
        }

        public CircularVaultChunkPlacementSource(
            Vector3 vaultCenter,
            Vector3 strongroomCenter,
            Vector3 hoardCenter,
            float vaultRadius,
            float strongroomRadius,
            float hoardRadius,
            float excavationDepth)
        {
            if (vaultRadius <= 0.0f || strongroomRadius <= 0.0f || hoardRadius <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(vaultRadius), "Chamber radii must be positive.");
            }

            _vaultCenter = vaultCenter;
            _strongroomCenter = strongroomCenter;
            _hoardCenter = hoardCenter;
            _vaultRadius = vaultRadius;
            _strongroomRadius = strongroomRadius;
            _hoardRadius = hoardRadius;
            _excavationDepth = Mathf.Max(0.0f, excavationDepth);
        }

        public GemVisualChamberFrame GetFrame(GemVisualChunkFieldContext context)
        {
            Vector3 center = GetCenter(context.Chamber);
            float radius = GetRadius(context.Chamber);
            return new GemVisualChamberFrame(center, radius, radius * 0.86f, center.y, _excavationDepth);
        }

        public GemVisualChunkPlacement GetPlacement(GemVisualChunkFieldContext context, GemChunkCoordinate coordinate)
        {
            GemVisualChamberFrame frame = GetFrame(context);
            int width = Math.Max(1, context.Maximum.X - context.Minimum.X + 1);
            int depth = Math.Max(1, context.Maximum.Z - context.Minimum.Z + 1);
            int height = Math.Max(1, context.Maximum.Y - context.Minimum.Y + 1);

            float u = ((coordinate.X - context.Minimum.X + 0.5f) / width) * 2.0f - 1.0f;
            float v = ((coordinate.Z - context.Minimum.Z + 0.5f) / depth) * 2.0f - 1.0f;
            SquareToDisc(u, v, out float discX, out float discZ);

            float x = frame.Center.x + discX * frame.RadiusX;
            float z = frame.Center.z + discZ * frame.RadiusZ;
            float normalizedY = height == 1 ? 0.0f : (coordinate.Y - context.Minimum.Y) / (float)(height - 1);
            float surfaceY = frame.SurfaceY - normalizedY * frame.ExcavationDepth * 0.28f;

            float sizeX = frame.RadiusX * 2.0f / width;
            float sizeZ = frame.RadiusZ * 2.0f / depth;
            return new GemVisualChunkPlacement(
                new Vector3(x, frame.Center.y, z),
                new Vector3(sizeX, frame.ExcavationDepth, sizeZ),
                surfaceY);
        }

        public static void SquareToDisc(float x, float y, out float discX, out float discZ)
        {
            discX = x * Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - y * y * 0.5f));
            discZ = y * Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - x * x * 0.5f));
        }

        private Vector3 GetCenter(ChamberId chamber)
        {
            return chamber switch
            {
                ChamberId.Vault => _vaultCenter,
                ChamberId.Strongroom => _strongroomCenter,
                ChamberId.Hoard => _hoardCenter,
                _ => Vector3.zero
            };
        }

        private float GetRadius(ChamberId chamber)
        {
            return chamber switch
            {
                ChamberId.Vault => _vaultRadius,
                ChamberId.Strongroom => _strongroomRadius,
                ChamberId.Hoard => _hoardRadius,
                _ => _vaultRadius
            };
        }
    }
}
