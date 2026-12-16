using System;

namespace PrecisionRange.Domain.Ballistics
{
    /// <summary>
    /// Parameters of the point-mass projectile model.
    /// Drag is modelled as a deceleration of <c>DragCoefficient * speed²</c> opposing the velocity.
    /// </summary>
    public sealed class BallisticSettings
    {
        public BallisticSettings(
            double muzzleVelocity,
            double gravity,
            double dragCoefficient,
            double timeStep,
            double maxFlightTime,
            int trajectorySampleCount)
        {
            RequirePositive(muzzleVelocity, nameof(muzzleVelocity));
            RequireNonNegative(gravity, nameof(gravity));
            RequireNonNegative(dragCoefficient, nameof(dragCoefficient));
            RequirePositive(timeStep, nameof(timeStep));
            RequirePositive(maxFlightTime, nameof(maxFlightTime));

            if (timeStep > maxFlightTime)
            {
                throw new ArgumentOutOfRangeException(nameof(timeStep), "Time step must not exceed the maximum flight time.");
            }

            if (trajectorySampleCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(trajectorySampleCount), "At least two trajectory samples are required.");
            }

            MuzzleVelocity = muzzleVelocity;
            Gravity = gravity;
            DragCoefficient = dragCoefficient;
            TimeStep = timeStep;
            MaxFlightTime = maxFlightTime;
            TrajectorySampleCount = trajectorySampleCount;
        }

        /// <summary>Speed at the muzzle in metres per second.</summary>
        public double MuzzleVelocity { get; }

        /// <summary>Gravitational acceleration in metres per second squared, applied along -Y.</summary>
        public double Gravity { get; }

        /// <summary>Drag constant per metre (k in a = -k·|v|·v).</summary>
        public double DragCoefficient { get; }

        /// <summary>Integration step in seconds.</summary>
        public double TimeStep { get; }

        /// <summary>Flight is abandoned as a miss after this many seconds.</summary>
        public double MaxFlightTime { get; }

        /// <summary>Number of points kept per stored trajectory (including muzzle and end point).</summary>
        public int TrajectorySampleCount { get; }

        /// <summary>
        /// A .22 LR-class round: 330 m/s at the muzzle, losing roughly 9% of its speed over 50 m.
        /// k = ln(330 / 300) / 50 ≈ 0.0019 per metre.
        /// </summary>
        public static BallisticSettings CreateDefault() => new BallisticSettings(
            muzzleVelocity: 330d,
            gravity: 9.81d,
            dragCoefficient: 0.0019d,
            timeStep: 0.0005d,
            maxFlightTime: 2d,
            trajectorySampleCount: 24);

        private static void RequirePositive(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0d)
            {
                throw new ArgumentOutOfRangeException(name, "Value must be a positive finite number.");
            }
        }

        private static void RequireNonNegative(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0d)
            {
                throw new ArgumentOutOfRangeException(name, "Value must be a non-negative finite number.");
            }
        }
    }
}
