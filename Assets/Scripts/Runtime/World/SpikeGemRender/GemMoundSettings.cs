using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>Shape and mesh budget of the continuous gem crust that sits under the instanced gems.</summary>
    [Serializable]
    public struct GemMoundSettings
    {
        public bool Enabled;
        public float SemiWidth;
        public float SemiDepth;
        public float ShapeExponent;
        /// <summary>Mesh quads along each density cell edge.</summary>
        public int Subdivisions;
        /// <summary>How far the crust lies below the gem surface, so gems sit in it instead of on it.</summary>
        public float CrustOffset;
        /// <summary>Extra drop at the pit wall, which keeps the crust below the brass rim.</summary>
        public float RimDrop;

        public static GemMoundSettings CreateForPit(float semiWidth, float semiDepth, float shapeExponent, bool softwareRenderer)
        {
            return new GemMoundSettings
            {
                Enabled = true,
                SemiWidth = semiWidth,
                SemiDepth = semiDepth,
                ShapeExponent = shapeExponent,
                Subdivisions = softwareRenderer ? 1 : 2,
                CrustOffset = 0.03f,
                RimDrop = 0.16f
            };
        }

        public void Validate()
        {
            if (!Enabled)
            {
                return;
            }

            if (SemiWidth <= 0f || SemiDepth <= 0f || ShapeExponent < 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(SemiWidth), "The mound needs a positive pit outline.");
            }

            if (Subdivisions < 1 || Subdivisions > 4)
            {
                throw new ArgumentOutOfRangeException(nameof(Subdivisions), "Mound subdivisions must be between 1 and 4.");
            }
        }
    }
}
