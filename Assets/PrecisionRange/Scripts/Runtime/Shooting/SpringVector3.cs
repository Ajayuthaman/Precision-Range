using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// Damped spring pulling a vector towards a target. Used for recoil, sway and camera kick: an impulse sets it
    /// moving, and with moderate damping it settles with a small overshoot, which reads as physical motion
    /// rather than a straight slide back to rest.
    /// </summary>
    public struct SpringVector3
    {
        // Integrating in small fixed steps keeps the spring stable during long frames (e.g. an Editor hitch).
        private const float MaxStep = 1f / 120f;

        public Vector3 Value;
        public Vector3 Velocity;

        public void AddImpulse(Vector3 velocity)
        {
            Velocity += velocity;
        }

        /// <param name="stiffness">Pull towards the target (1/s²). Higher is snappier.</param>
        /// <param name="damping">Velocity loss (1/s). About 2·√stiffness settles without overshoot.</param>
        public void Step(Vector3 target, float stiffness, float damping, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            int steps = Mathf.CeilToInt(deltaTime / MaxStep);
            float step = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 acceleration = ((target - Value) * stiffness) - (Velocity * damping);
                Velocity += acceleration * step;
                Value += Velocity * step;
            }
        }

        public void Reset()
        {
            Value = Vector3.zero;
            Velocity = Vector3.zero;
        }
    }
}
