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
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (path.Count < 2)
            {
                throw new ArgumentException("A profile needs at least two trajectory points.", nameof(path));
            }

            Vector3D start = path[0].Position;
            Vector3D chord = path[path.Count - 1].Position - start;
            double length = chord.Magnitude;
            if (length < 1e-9)
            {
                throw new ArgumentException("The trajectory has no length.", nameof(path));
            }

            Vector3D direction = chord / length;

            // "Up" measured perpendicular to the line of fire, so a slightly inclined shot still reads correctly.
            Vector3D upAcrossLine = (Vector3D.Up - (direction * Vector3D.Dot(Vector3D.Up, direction))).Normalized;

            var profile = new ProfilePoint[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                Vector3D offset = path[i].Position - start;
                double along = Vector3D.Dot(offset, direction);
                Vector3D across = offset - (direction * along);
                profile[i] = new ProfilePoint(along, Vector3D.Dot(across, upAcrossLine));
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
