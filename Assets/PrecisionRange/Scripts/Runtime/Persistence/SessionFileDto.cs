using System;

namespace PrecisionRange.Persistence
{
    // Plain data shapes for the local session file. They exist only so JsonUtility can serialise a completed
    // session: it needs mutable public fields and has no support for nullable values, Guid, DateTime or enums.
    // Field names are the JSON keys, so renaming a field changes the file format.

    [Serializable]
    public sealed class SessionFileDto
    {
        public int FormatVersion;
        public string SessionId;
        public string ShooterId;
        public string ShooterName;
        public string ScenarioName;
        public double TargetDistanceMetres;
        public double TimeLimitSeconds;
        public int MaxShots;
        public ZoneDto[] ScoringZones;
        public BallisticsDto Ballistics;
        public string StartedAtUtc;
        public string EndedAtUtc;
        public double ActiveDurationSeconds;
        public string EndReason;

        // Stored for readability and checked on load; the authoritative total is always recomputed from the shots.
        public int TotalScore;
        public int ShotCount;
        public ShotDto[] Shots;
    }

    [Serializable]
    public sealed class ZoneDto
    {
        public double OuterRadius;
        public int Points;
    }

    [Serializable]
    public sealed class BallisticsDto
    {
        public double MuzzleVelocity;
        public double Gravity;
        public double DragCoefficient;
        public double TimeStep;
        public double MaxFlightTime;
        public int TrajectorySampleCount;
    }

    [Serializable]
    public sealed class ShotDto
    {
        public string ShotId;
        public int ShotNumber;
        public double ElapsedSeconds;
        public string FiredAtUtc;
        public double MousePixelX;
        public double MousePixelY;
        public double MouseViewportX;
        public double MouseViewportY;
        public Vector3Dto AimPoint;
        public double FlightTimeSeconds;
        public bool HasImpact;
        public Vector3Dto ImpactWorld;
        public double ImpactX;
        public double ImpactY;
        public int Zone;
        public int Points;

        // Added after the first release of the format; older files simply read as false.
        public bool Scoped;
        public TrajectoryPointDto[] Trajectory;
    }

    [Serializable]
    public sealed class Vector3Dto
    {
        public double X;
        public double Y;
        public double Z;
    }

    [Serializable]
    public sealed class TrajectoryPointDto
    {
        public double T;
        public double X;
        public double Y;
        public double Z;
    }
}
