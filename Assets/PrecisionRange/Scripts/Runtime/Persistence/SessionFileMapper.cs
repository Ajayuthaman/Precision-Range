using System;
using System.Globalization;
using System.Linq;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Persistence
{
    /// <summary>
    /// Converts between a completed session and its file representation. Loading rebuilds the full domain
    /// snapshot, so every invariant SessionSnapshot checks (shot order, scores matching the rules, limits) is
    /// enforced again: an edited or damaged file is rejected instead of showing numbers that don't add up.
    /// </summary>
    public static class SessionFileMapper
    {
        public const int CurrentFormatVersion = 1;

        public static SessionFileDto ToDto(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            RangeScenario scenario = snapshot.Scenario;
            BallisticSettings ballistics = scenario.Ballistics;
            return new SessionFileDto
            {
                FormatVersion = CurrentFormatVersion,
                SessionId = snapshot.SessionId.ToString("D"),
                ShooterId = snapshot.Shooter.ShooterId,
                ShooterName = snapshot.Shooter.DisplayName,
                ScenarioName = scenario.Name,
                TargetDistanceMetres = scenario.TargetDistanceMetres,
                TimeLimitSeconds = snapshot.Settings.TimeLimitSeconds,
                MaxShots = snapshot.Settings.MaxShots,
                ScoringZones = scenario.ScoringRules.Zones.Select(zone => new ZoneDto { OuterRadius = zone.OuterRadius, Points = zone.Points }).ToArray(),
                Ballistics = new BallisticsDto
                {
                    MuzzleVelocity = ballistics.MuzzleVelocity,
                    Gravity = ballistics.Gravity,
                    DragCoefficient = ballistics.DragCoefficient,
                    TimeStep = ballistics.TimeStep,
                    MaxFlightTime = ballistics.MaxFlightTime,
                    TrajectorySampleCount = ballistics.TrajectorySampleCount,
                },
                StartedAtUtc = FormatTime(snapshot.StartedAtUtc),
                EndedAtUtc = FormatTime(snapshot.EndedAtUtc),
                ActiveDurationSeconds = snapshot.ActiveDurationSeconds,
                EndReason = snapshot.EndReason.ToString(),
                TotalScore = snapshot.TotalScore,
                ShotCount = snapshot.ShotCount,
                Shots = snapshot.Shots.Select(ToDto).ToArray(),
            };
        }

        /// <exception cref="FormatException">The file is from an unknown version or its values are invalid.</exception>
        public static SessionSnapshot FromDto(SessionFileDto dto)
        {
            if (dto == null)
            {
                throw new FormatException("The session file is empty.");
            }

            if (dto.FormatVersion != CurrentFormatVersion)
            {
                throw new FormatException($"Unsupported session file version {dto.FormatVersion}; expected {CurrentFormatVersion}.");
            }

            try
            {
                Guid sessionId = Guid.Parse(dto.SessionId);
                var rules = new ScoringRules((dto.ScoringZones ?? Array.Empty<ZoneDto>()).Select(zone => new ScoringZone(zone.OuterRadius, zone.Points)));
                BallisticsDto b = dto.Ballistics ?? throw new FormatException("Ballistic settings are missing.");
                var ballistics = new BallisticSettings(b.MuzzleVelocity, b.Gravity, b.DragCoefficient, b.TimeStep, b.MaxFlightTime, b.TrajectorySampleCount);
                var scenario = new RangeScenario(dto.ScenarioName, dto.TargetDistanceMetres, rules, ballistics);
                ShotRecord[] shots = (dto.Shots ?? Array.Empty<ShotDto>()).Select(shot => FromDto(shot, sessionId)).ToArray();

                var snapshot = new SessionSnapshot(
                    sessionId,
                    new ShooterIdentity(dto.ShooterId, dto.ShooterName),
                    scenario,
                    new SessionSettings(dto.TimeLimitSeconds, dto.MaxShots),
                    ParseTime(dto.StartedAtUtc),
                    ParseTime(dto.EndedAtUtc),
                    dto.ActiveDurationSeconds,
                    ParseEndReason(dto.EndReason),
                    shots);

                if (snapshot.TotalScore != dto.TotalScore || snapshot.ShotCount != dto.ShotCount)
                {
                    throw new FormatException(
                        $"Stored totals ({dto.TotalScore} points, {dto.ShotCount} shots) do not match the recorded shots ({snapshot.TotalScore} points, {snapshot.ShotCount} shots).");
                }

                return snapshot;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
            {
                // Domain constructors report invalid data as argument errors; present them all as a bad file.
                throw new FormatException($"The session file contains invalid data: {exception.Message}", exception);
            }
        }

        private static ShotDto ToDto(ShotRecord shot)
        {
            ShotOutcome outcome = shot.Outcome;
            Vector3D impactWorld = outcome.ImpactPoint ?? Vector3D.Zero;
            Vector2D impactLocal = outcome.ImpactLocal ?? Vector2D.Zero;
            return new ShotDto
            {
                ShotId = shot.ShotId.ToString("D"),
                ShotNumber = shot.ShotNumber,
                ElapsedSeconds = shot.ElapsedSeconds,
                FiredAtUtc = FormatTime(shot.FiredAtUtc),
                MousePixelX = shot.MousePosition.Pixels.X,
                MousePixelY = shot.MousePosition.Pixels.Y,
                MouseViewportX = shot.MousePosition.Viewport.X,
                MouseViewportY = shot.MousePosition.Viewport.Y,
                AimPoint = ToDto(outcome.AimPoint),
                FlightTimeSeconds = outcome.FlightTimeSeconds,
                HasImpact = shot.HasImpact,
                ImpactWorld = ToDto(impactWorld),
                ImpactX = impactLocal.X,
                ImpactY = impactLocal.Y,
                Zone = shot.ZoneNumber,
                Points = shot.Points,
                Scoped = shot.WasScoped,
                Trajectory = shot.Trajectory
                    .Select(point => new TrajectoryPointDto { T = point.TimeOffsetSeconds, X = point.Position.X, Y = point.Position.Y, Z = point.Position.Z })
                    .ToArray(),
            };
        }

        private static ShotRecord FromDto(ShotDto dto, Guid sessionId)
        {
            Vector3D? impactWorld = dto.HasImpact ? FromDto(dto.ImpactWorld) : (Vector3D?)null;
            Vector2D? impactLocal = dto.HasImpact ? new Vector2D(dto.ImpactX, dto.ImpactY) : (Vector2D?)null;
            var trajectory = (dto.Trajectory ?? Array.Empty<TrajectoryPointDto>())
                .Select(point => new TrajectoryPoint(point.T, new Vector3D(point.X, point.Y, point.Z)));

            var outcome = new ShotOutcome(
                FromDto(dto.AimPoint),
                trajectory,
                dto.FlightTimeSeconds,
                impactWorld,
                impactLocal,
                new ZoneScore(dto.Zone, dto.Points));

            var mouse = new MousePosition(new Vector2D(dto.MousePixelX, dto.MousePixelY), new Vector2D(dto.MouseViewportX, dto.MouseViewportY));
            return new ShotRecord(Guid.Parse(dto.ShotId), sessionId, dto.ShotNumber, dto.ElapsedSeconds, ParseTime(dto.FiredAtUtc), mouse, outcome, dto.Scoped);
        }

        private static Vector3Dto ToDto(Vector3D value) => new Vector3Dto { X = value.X, Y = value.Y, Z = value.Z };

        private static Vector3D FromDto(Vector3Dto value) =>
            value == null ? throw new FormatException("A position is missing.") : new Vector3D(value.X, value.Y, value.Z);

        // ISO 8601 with a trailing Z, so files are unambiguous and readable whatever the machine's locale.
        private static string FormatTime(DateTime utc) => utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

        private static DateTime ParseTime(string text) =>
            DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();

        // Exact names only; numbers such as "7" or "+1" would otherwise parse to enum values.
        private static SessionEndReason ParseEndReason(string text)
        {
            if (string.IsNullOrEmpty(text) || !Enum.IsDefined(typeof(SessionEndReason), text))
            {
                throw new FormatException($"Unknown end reason '{text}'.");
            }

            return (SessionEndReason)Enum.Parse(typeof(SessionEndReason), text);
        }
    }
}
