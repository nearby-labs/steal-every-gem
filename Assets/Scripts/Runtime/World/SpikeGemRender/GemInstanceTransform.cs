using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public readonly struct GemInstanceTransform
    {
        public GemInstanceTransform(Vector3 position, Quaternion rotation, Vector3 scale, int layerIndex, int cellIndex, int slotIndex)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
            LayerIndex = layerIndex;
            CellIndex = cellIndex;
            SlotIndex = slotIndex;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public Vector3 Scale { get; }
        public int LayerIndex { get; }
        public int CellIndex { get; }
        public int SlotIndex { get; }
    }
}
