using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Analysis
{
    /// <summary>One point of a trajectory profile.</summary>
    public readonly struct ProfilePoint
    {
        public ProfilePoint(double distanceMetres, double heightMetres)
        {
            DistanceMetres = distanceMetres;
            HeightMetres = heightMetres;
        }

        /// <summary>Distance travelled along the line of fire.</summary>
        public double DistanceMetres { get; }

        /// <summary>Height above (positive) or below (negative) the line of fire.</summary>
        public double HeightMetres { get; }
    }

    /// <summary>
    /// Describes a recorded path relative to its line of fire: the straight line from the muzzle to where the
    /// path ended. A zeroed shot rises above that line and comes back down onto it at the target, so the
    /// profile shows the arc that is too small to see in the 3D view (millimetres over ten metres).
    /// </summary>
    public static class TrajectoryProfile
    {
        public static IReadOnlyList<ProfilePoint> Compute(IReadOnlyList<TrajectoryPoint> path)
        {
            Validate(path);
            return Project(path, path[path.Count - 1].Position, path.Count);
        }

        /// <summary>
        /// Profile up to <paramref name="end"/>, normally where the path crosses the target face. Points past it
        /// (a miss flying on to the backstop) are left out, so every shot is measured over the same distance.
        /// A path that stops before reaching the end point (it hit a side wall) is profiled as recorded.
        /// </summary>
        public static IReadOnlyList<ProfilePoint> Compute(IReadOnlyList<TrajectoryPoint> path, Vector3D end)
        {
            Validate(path);
            Vector3D start = path[0].Position;
            double length = (end - start).Magnitude;
            Vector3D direction = (end - start) / Math.Max(length, 1e-12);
            double lastAlong = Vector3D.Dot(path[path.Count - 1].Position - start, direction);
            if (length < 1e-9 || lastAlong < length - 1e-6)
            {
                return Compute(path);
            }

            int count = 1;
            while (count < path.Count && Vector3D.Dot(path[count].Position - start, direction) < length)
            {
                count++;
            }

            return Project(path, end, count, true);
        }

        private static void Validate(IReadOnlyList<TrajectoryPoint> path)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (path.Count < 2)
            {
                throw new ArgumentException("A profile needs at least two trajectory points.", nameof(path));
            }
        }

        private static IReadOnlyList<ProfilePoint> Project(IReadOnlyList<TrajectoryPoint> path, Vector3D end, int count, bool appendEnd = false)
        {
            Vector3D start = path[0].Position;
            Vector3D chord = end - start;
            double length = chord.Magnitude;
            if (length < 1e-9)
            {
                throw new ArgumentException("The trajectory has no length.", nameof(path));
            }

            Vector3D direction = chord / length;

            // "Up" measured perpendicular to the line of fire, so a slightly inclined shot still reads correctly.
            Vector3D upAcrossLine = (Vector3D.Up - (direction * Vector3D.Dot(Vector3D.Up, direction))).Normalized;

            var profile = new ProfilePoint[appendEnd ? count + 1 : count];
            for (int i = 0; i < count; i++)
            {
                Vector3D offset = path[i].Position - start;
                double along = Vector3D.Dot(offset, direction);
                Vector3D across = offset - (direction * along);
                profile[i] = new ProfilePoint(along, Vector3D.Dot(across, upAcrossLine));
            }

            if (appendEnd)
            {
                profile[count] = new ProfilePoint(length, 0d);
            }

            return Array.AsReadOnly(profile);
        }

        /// <summary>The highest point of the profile above the line of fire.</summary>
        public static ProfilePoint PeakRise(IReadOnlyList<ProfilePoint> profile)
        {
            if (profile == null || profile.Count == 0)
            {
                throw new ArgumentException("Profile is empty.", nameof(profile));
            }

            ProfilePoint peak = profile[0];
            for (int i = 1; i < profile.Count; i++)
            {
                if (profile[i].HeightMetres > peak.HeightMetres)
                {
                    peak = profile[i];
                }
            }

            return peak;
        }
    }
}
