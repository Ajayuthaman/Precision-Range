using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;

namespace PrecisionRange.Reporting
{
    /// <summary>One shot as it appears in a report.</summary>
    public sealed class ReportShotRow
    {
        public int Number { get; set; }
        public double ElapsedSeconds { get; set; }
        public DateTime FiredAtUtc { get; set; }
        public double MouseX { get; set; }
        public double MouseY { get; set; }
        public bool Scoped { get; set; }

        /// <summary>Where the shot crossed the target face, in centimetres from the centre (x right, y up).</summary>
        public double? ImpactXCm { get; set; }
        public double? ImpactYCm { get; set; }
        public double? DistanceFromCentreCm { get; set; }
        public int Ring { get; set; }
        public string Result { get; set; }
        public int Points { get; set; }
        public int RunningTotal { get; set; }
    }

    /// <summary>One scoring ring of the target.</summary>
    public sealed class ReportZoneRow
    {
        public int Ring { get; set; }
        public double InnerRadiusCm { get; set; }
        public double OuterRadiusCm { get; set; }
        public int Points { get; set; }
        public int ShotCount { get; set; }
    }

    /// <summary>
    /// Everything a report shows, built once from a completed session so the CSV and HTML versions always agree
    /// with each other and with the results screen (they use the same analysis and formatting).
    /// Trajectories and replay data are not part of a report.
    /// </summary>
    public sealed class SessionReport
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private SessionReport()
        {
        }

        public SessionSnapshot Snapshot { get; private set; }
        public ShotAnalysis Analysis { get; private set; }
        public DateTime GeneratedAtUtc { get; private set; }
        public IReadOnlyList<ReportShotRow> Shots { get; private set; }
        public IReadOnlyList<ReportZoneRow> Zones { get; private set; }
        public int MissCount { get; private set; }
        public double TargetRadiusCm { get; private set; }

        /// <summary>Session facts as label/value pairs, in display order.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> SessionFacts { get; private set; }

        /// <summary>Score summary as label/value pairs.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> ScoreFacts { get; private set; }

        /// <summary>Analysis statistics as label/value pairs, the same lines as the results screen.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> AnalysisFacts { get; private set; }

        public static SessionReport Create(SessionSnapshot snapshot, DateTime generatedAtUtc)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ShotAnalysis analysis = ShotAnalyzer.Analyze(snapshot);
            ScoringRules rules = snapshot.Scenario.ScoringRules;

            int runningTotal = 0;
            var shots = new List<ReportShotRow>(snapshot.ShotCount);
            foreach (ShotRecord shot in snapshot.Shots)
            {
                runningTotal += shot.Points;
                shots.Add(new ReportShotRow
                {
                    Number = shot.ShotNumber,
                    ElapsedSeconds = shot.ElapsedSeconds,
                    FiredAtUtc = shot.FiredAtUtc,
                    MouseX = shot.MousePosition.Pixels.X,
                    MouseY = shot.MousePosition.Pixels.Y,
                    Scoped = shot.WasScoped,
                    ImpactXCm = shot.ImpactLocal?.X * 100d,
                    ImpactYCm = shot.ImpactLocal?.Y * 100d,
                    DistanceFromCentreCm = shot.ImpactLocal?.Magnitude * 100d,
                    Ring = shot.ZoneNumber,
                    Result = AnalysisText.ShotResult(shot),
                    Points = shot.Points,
                    RunningTotal = runningTotal,
                });
            }

            var zones = new List<ReportZoneRow>(rules.ZoneCount);
            double inner = 0d;
            for (int i = 0; i < rules.ZoneCount; i++)
            {
                ScoringZone zone = rules.Zones[i];
                zones.Add(new ReportZoneRow
                {
                    Ring = i + 1,
                    InnerRadiusCm = inner * 100d,
                    OuterRadiusCm = zone.OuterRadius * 100d,
                    Points = zone.Points,
                    ShotCount = analysis.ZoneShotCounts[i + 1],
                });
                inner = zone.OuterRadius;
            }

            var report = new SessionReport
            {
                Snapshot = snapshot,
                Analysis = analysis,
                GeneratedAtUtc = generatedAtUtc,
                Shots = shots,
                Zones = zones,
                MissCount = analysis.ZoneShotCounts[0],
                TargetRadiusCm = rules.TargetRadius * 100d,
            };

            report.SessionFacts = new[]
            {
                Fact("Shooter", $"{snapshot.Shooter.DisplayName} ({snapshot.Shooter.ShooterId})"),
                Fact("Session ID", snapshot.SessionId.ToString("D")),
                Fact("Scenario", snapshot.Scenario.Name),
                Fact("Target", string.Format(Invariant, "Circle target, {0:0} cm diameter, {1} scoring rings, {2:0.0} m away", rules.TargetRadius * 200d, rules.ZoneCount, snapshot.Scenario.TargetDistanceMetres)),
                Fact("Started", AnalysisText.LocalDateTime(snapshot.StartedAtUtc) + " local (" + snapshot.StartedAtUtc.ToString("yyyy-MM-dd HH:mm:ss", Invariant) + " UTC)"),
                Fact("Ended", AnalysisText.LocalDateTime(snapshot.EndedAtUtc) + " local"),
                Fact("Active duration", AnalysisText.Seconds(snapshot.ActiveDurationSeconds) + " of " + AnalysisText.Seconds(snapshot.Settings.TimeLimitSeconds)),
                Fact("Completion", Capitalise(SessionText.EndReason(snapshot.EndReason))),
                Fact("Shot limit", snapshot.Settings.MaxShots.ToString(Invariant)),
            };

            report.ScoreFacts = new[]
            {
                Fact("Total score", string.Format(Invariant, "{0} of {1}", snapshot.TotalScore, analysis.MaximumPossibleScore)),
                Fact("Shots fired", string.Format(Invariant, "{0} of {1}", snapshot.ShotCount, snapshot.Settings.MaxShots)),
                Fact("Hits / misses", string.Format(Invariant, "{0} / {1} ({2} hit)", snapshot.HitCount, snapshot.MissCount, AnalysisText.Percent(analysis.HitRatio))),
                Fact("Score check", AnalysisText.ScoreSum(snapshot)),
            };

            AnalysisText.StatisticLines(analysis, out string labels, out string values);
            string[] labelLines = labels.Split('\n');
            string[] valueLines = values.Split('\n');
            report.AnalysisFacts = labelLines
                .Select((label, index) => Fact(label, StripTags(index < valueLines.Length ? valueLines[index] : string.Empty)))
                .ToArray();

            return report;
        }

        /// <summary>File name stem shared by the session file and its reports.</summary>
        public string FileStem => string.Format(Invariant, "{0:yyyyMMdd-HHmmss}_{1}", Snapshot.StartedAtUtc, AnalysisText.ShortId(Snapshot.SessionId));

        private static KeyValuePair<string, string> Fact(string label, string value) => new KeyValuePair<string, string>(label, value);

        private static string Capitalise(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // The results screen uses a rich-text size tag on one line; reports show plain text.
        private static string StripTags(string text)
        {
            var builder = new System.Text.StringBuilder(text.Length);
            bool inTag = false;
            foreach (char c in text)
            {
                if (c == '<')
                {
                    inTag = true;
                }
                else if (c == '>')
                {
                    inTag = false;
                }
                else if (!inTag)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }
    }
}
