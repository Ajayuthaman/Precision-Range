using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>
    /// The physical surroundings of the target, measured from the target face: the board the target is printed on,
    /// the backstop behind it, the side walls and the floor. A bullet that misses the board keeps flying until it
    /// meets one of these, instead of stopping in mid-air at the target plane.
    /// </summary>
    public sealed class RangeEnclosure
    {
        /// <param name="boardHalfWidth">Half the width of the target board, in metres.</param>
        /// <param name="boardHalfHeight">Half the height of the target board, in metres.</param>
        /// <param name="backstopDistance">How far behind the target face the backstop stands.</param>
        /// <param name="wallHalfSpacing">Distance from the target centre line to each side wall.</param>
        /// <param name="floorBelowCentre">How far the floor is below the target centre.</param>
        public RangeEnclosure(double boardHalfWidth, double boardHalfHeight, double backstopDistance, double wallHalfSpacing, double floorBelowCentre)
        {
            if (boardHalfWidth <= 0d || boardHalfHeight <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(boardHalfWidth), "The target board must have a positive size.");
            }

            if (backstopDistance <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(backstopDistance), "The backstop must be behind the target.");
            }

            if (wallHalfSpacing < boardHalfWidth || floorBelowCentre < boardHalfHeight)
            {
                throw new ArgumentException("The walls and floor must be outside the target board.");
            }

            BoardHalfWidth = boardHalfWidth;
            BoardHalfHeight = boardHalfHeight;
            BackstopDistance = backstopDistance;
            WallHalfSpacing = wallHalfSpacing;
            FloorBelowCentre = floorBelowCentre;
        }

        public double BoardHalfWidth { get; }

        public double BoardHalfHeight { get; }

        public double BackstopDistance { get; }

        public double WallHalfSpacing { get; }

        public double FloorBelowCentre { get; }

        /// <summary>Whether a point on the target face (target-local metres) is on the board, so the bullet stops there.</summary>
        public bool BoardContains(Vector2D local) =>
            Math.Abs(local.X) <= BoardHalfWidth && Math.Abs(local.Y) <= BoardHalfHeight;

        /// <summary>The backstop face, parallel to the target and behind it.</summary>
        public TargetPlane CreateBackstopPlane(TargetPlane target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            return new TargetPlane(target.Centre - (target.Normal * BackstopDistance), target.Normal, target.Up);
        }

        /// <summary>
        /// Cuts a path where it first leaves the lane through a side wall or the floor, interpolating the exact
        /// crossing point and time. A path that stays inside is returned unchanged.
        /// </summary>
        public IReadOnlyList<TrajectoryPoint> ClipToLane(IReadOnlyList<TrajectoryPoint> path, TargetPlane target)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (path.Count < 2 || !IsInside(target.ToLocal(path[0].Position)))
            {
                return path;
            }

            for (int i = 1; i < path.Count; i++)
            {
                Vector2D current = target.ToLocal(path[i].Position);
                if (IsInside(current))
                {
                    continue;
                }

                Vector2D previous = target.ToLocal(path[i - 1].Position);
                double fraction = 1d;
                if (Math.Abs(current.X) > WallHalfSpacing)
                {
                    double wall = Math.Sign(current.X) * WallHalfSpacing;
                    fraction = Math.Min(fraction, (wall - previous.X) / (current.X - previous.X));
                }

                if (current.Y < -FloorBelowCentre)
                {
                    fraction = Math.Min(fraction, (-FloorBelowCentre - previous.Y) / (current.Y - previous.Y));
                }

                fraction = Math.Max(0d, Math.Min(1d, fraction));
                var clipped = new TrajectoryPoint[i + 1];
                for (int j = 0; j < i; j++)
                {
                    clipped[j] = path[j];
                }

                clipped[i] = new TrajectoryPoint(
                    path[i - 1].TimeOffsetSeconds + ((path[i].TimeOffsetSeconds - path[i - 1].TimeOffsetSeconds) * fraction),
                    Vector3D.Lerp(path[i - 1].Position, path[i].Position, fraction));
                return Array.AsReadOnly(clipped);
            }

            return path;
        }

        private bool IsInside(Vector2D local) => Math.Abs(local.X) <= WallHalfSpacing && local.Y >= -FloorBelowCentre;
    }
}
