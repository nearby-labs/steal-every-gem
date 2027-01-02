using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    internal struct SpringVector3
    {
        public Vector3 Value;
        public Vector3 Velocity;

        public void AddImpulse(Vector3 impulse)
        {
            Velocity += impulse;
        }

        public void Reset()
        {
            Value = Vector3.zero;
            Velocity = Vector3.zero;
        }

        public void Update(float frequencyHz, float dampingRatio, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float omega = Mathf.Max(0.001f, frequencyHz * Mathf.PI * 2f);
            float maximumStableStep = Mathf.Min(0.025f, 0.18f / omega);
            int steps = Mathf.Max(1, Mathf.CeilToInt(deltaTime / maximumStableStep));
            float stepDelta = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 acceleration = -omega * omega * Value - 2f * dampingRatio * omega * Velocity;
                Velocity += acceleration * stepDelta;
                Value += Velocity * stepDelta;
            }
        }
    }

    internal struct SpringFloat
    {
        public float Value;
        public float Velocity;

        public void AddImpulse(float impulse)
        {
            Velocity += impulse;
        }

        public void Reset()
        {
            Value = 0f;
            Velocity = 0f;
        }

        public void Update(float frequencyHz, float dampingRatio, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float omega = Mathf.Max(0.001f, frequencyHz * Mathf.PI * 2f);
            float maximumStableStep = Mathf.Min(0.025f, 0.18f / omega);
            int steps = Mathf.Max(1, Mathf.CeilToInt(deltaTime / maximumStableStep));
            float stepDelta = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                float acceleration = -omega * omega * Value - 2f * dampingRatio * omega * Velocity;
                Velocity += acceleration * stepDelta;
                Value += Velocity * stepDelta;
            }
        }
    }
}
