using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct SpikeInteractionContext
    {
        public SpikePlayerController Player;
        public Transform RayOrigin;
        public Collider Collider;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;

        public SpikeInteractionContext(
            SpikePlayerController player,
            Transform rayOrigin,
            Collider collider,
            Vector3 point,
            Vector3 normal,
            float distance)
        {
            Player = player;
            RayOrigin = rayOrigin;
            Collider = collider;
            Point = point;
            Normal = normal;
            Distance = distance;
        }
    }
}
