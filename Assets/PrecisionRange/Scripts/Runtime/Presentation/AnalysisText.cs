using System;
using System.Globalization;
using System.Linq;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Formatting for results, analysis and reports. Distances are shown in centimetres because ring widths are
    /// 10 cm and impacts differ by millimetres to centimetres. Invariant culture keeps numbers identical everywhere.
    /// </summary>
    public static class AnalysisText
    {
        public const string NotAvailable = "-";

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Centimetres(double metres) => string.Format(Invariant, "{0:0.0} cm", metres * 100d);

        public static string Centimetres(double? metres) => metres.HasValue ? Centimetres(metres.Value) : NotAvailable;

        public static string Millimetres(double metres) => string.Format(Invariant, "{0:0.0} mm", metres * 1000d);

        public static string Seconds(double seconds) => string.Format(Invariant, "{0:0.0} s", seconds);

        public static string Seconds(double? seconds) => seconds.HasValue ? Seconds(seconds.Value) : NotAvailable;

        public static string Percent(double ratio) => string.Format(Invariant, "{0:0.0} %", ratio * 100d);

        /// <summary>First eight characters of the id, enough to tell sessions apart on screen.</summary>
        public static string ShortId(Guid id) => id.ToString("N").Substring(0, 8).ToUpperInvariant();

        public static string LocalDateTime(DateTime utc) => utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", Invariant);

        /// <summary>Impact position as "x, y" in centimetres from the centre (+x right, +y up as seen by the shooter).</summary>
        public static string Position(Vector2D local) => string.Format(Invariant, "{0:+0.0;-0.0;0.0}, {1:+0.0;-0.0;0.0}", local.X * 100d, local.Y * 100d);

        /// <summary>Describes an offset from the centre in words, e.g. "1.2 cm right, 0.4 cm low".</summary>
        public static string Offset(Vector2D? offset)
        {
            if (!offset.HasValue)
            {
                return NotAvailable;
            }

            Vector2D value = offset.Value;

            // Below half a millimetre the direction is meaningless; call it centred.
            const double threshold = 0.0005d;
            string horizontal = Math.Abs(value.X) < threshold ? null : string.Format(Invariant, "{0:0.0} cm {1}", Math.Abs(value.X) * 100d, value.X > 0d ? "right" : "left");
            string vertical = Math.Abs(value.Y) < threshold ? null : string.Format(Invariant, "{0:0.0} cm {1}", Math.Abs(value.Y) * 100d, value.Y > 0d ? "high" : "low");

            if (horizontal == null && vertical == null)
            {
                return "centred";
            }

            return horizontal == null ? vertical : vertical == null ? horizontal : horizontal + ", " + vertical;
        }

        public static string ShotResult(ShotRecord shot)
        {
            if (shot.IsHit)
            {
                return "Hit";
            }

            return shot.HasImpact ? "Miss" : "No impact";
        }

        public static string Ring(ShotRecord shot) => shot.IsHit ? shot.ZoneNumber.ToString(Invariant) : NotAvailable;

        public static string ImpactPosition(ShotRecord shot) => shot.ImpactLocal.HasValue ? Position(shot.ImpactLocal.Value) : NotAvailable;

        public static string DistanceFromCentre(ShotRecord shot) =>
            shot.ImpactLocal.HasValue ? Centimetres(shot.ImpactLocal.Value.Magnitude) : NotAvailable;

        /// <summary>"10 + 8 + 0 = 18" — lets a reviewer check the total against the individual shots at a glance.</summary>
        public static string ScoreSum(SessionSnapshot snapshot)
        {
            if (snapshot.ShotCount == 0)
            {
                return "No shots fired: total 0";
            }

            string terms = string.Join(" + ", snapshot.Shots.Select(shot => shot.Points.ToString(Invariant)));
            int sum = snapshot.Shots.Sum(shot => shot.Points);
            return string.Format(Invariant, "{0} = {1}", terms, sum);
        }

        public static string SessionSubtitle(SessionSnapshot snapshot) =>
            string.Format(
                Invariant,
                "{0}  ·  {1} ({2})  ·  {3}  ·  {4} active  ·  {5}  ·  Session {6}",
                snapshot.Scenario.Name,
                snapshot.Shooter.DisplayName,
                snapshot.Shooter.ShooterId,
                LocalDateTime(snapshot.StartedAtUtc),
                Seconds(snapshot.ActiveDurationSeconds),
                Capitalise(SessionText.EndReason(snapshot.EndReason)),
                ShortId(snapshot.SessionId));

        /// <summary>Label and value columns for the analysis panel, one statistic per line.</summary>
        public static void StatisticLines(ShotAnalysis analysis, out string labels, out string values)
        {
            string bestShot = analysis.BestShot == null
                ? NotAvailable
                : string.Format(Invariant, "#{0}, {1} from centre", analysis.BestShot.ShotNumber, DistanceFromCentre(analysis.BestShot));

            string[] labelLines =
            {
                "Average per shot",
                "Mean point of impact",
                "Extreme spread",
                "Mean radius",
                "Avg. from centre",
                "Best shot",
                "Avg. shot interval",
                "Shots per ring",
            };

            string[] valueLines =
            {
                string.Format(Invariant, "{0:0.0} pts", analysis.AverageScorePerShot),
                Offset(analysis.MeanPointOfImpact),
                Centimetres(analysis.ExtremeSpread),
                Centimetres(analysis.MeanRadius),
                Centimetres(analysis.AverageDistanceFromCentre),
                bestShot,
                Seconds(analysis.AverageShotIntervalSeconds),
                // The longest line; drawn slightly smaller so it fits the panel column.
                "<size=85%>" + ZoneCounts(analysis) + "</size>",
            };

            labels = string.Join("\n", labelLines);
            values = string.Join("\n", valueLines);
        }

        /// <summary>"R1 2 · R2 3 · R3 0 · R4 1 · R5 0 · Miss 1".</summary>
        public static string ZoneCounts(ShotAnalysis analysis)
        {
            var parts = new string[analysis.ZoneShotCounts.Count];
            for (int zone = 1; zone < analysis.ZoneShotCounts.Count; zone++)
            {
                parts[zone - 1] = string.Format(Invariant, "R{0} {1}", zone, analysis.ZoneShotCounts[zone]);
            }

            parts[parts.Length - 1] = string.Format(Invariant, "Miss {0}", analysis.ZoneShotCounts[0]);
            return string.Join(" · ", parts);
        }

        private static string Capitalise(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
