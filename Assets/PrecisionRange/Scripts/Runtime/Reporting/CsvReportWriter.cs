using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PrecisionRange.Reporting
{
    /// <summary>
    /// Writes a report as CSV for editing in Excel, LibreOffice or Google Sheets: a session section, the shot table,
    /// the target zones and the analysis, separated by blank lines. Numbers use a dot as the decimal separator and
    /// carry no units, so they can be summed or charted directly.
    /// </summary>
    public static class CsvReportWriter
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Write(SessionReport report)
        {
            var csv = new StringBuilder(4096);
            Row(csv, "Precision Range session report");
            Row(csv, "Generated (UTC)", report.GeneratedAtUtc.ToString("yyyy-MM-dd HH:mm:ss", Invariant));
            csv.Append("\r\n");

            Row(csv, "Session");
            Facts(csv, report.SessionFacts);
            Facts(csv, report.ScoreFacts);
            csv.Append("\r\n");

            Row(csv, "Shots");
            Row(csv, "Shot", "Elapsed (s)", "Fired at (UTC)", "Mouse X (px)", "Mouse Y (px)", "Scoped", "Impact X (cm)", "Impact Y (cm)", "From centre (cm)", "Ring", "Result", "Points", "Running total");
            foreach (ReportShotRow shot in report.Shots)
            {
                Row(
                    csv,
                    shot.Number.ToString(Invariant),
                    shot.ElapsedSeconds.ToString("0.000", Invariant),
                    shot.FiredAtUtc.ToString("yyyy-MM-dd HH:mm:ss.fff", Invariant),
                    shot.MouseX.ToString("0", Invariant),
                    shot.MouseY.ToString("0", Invariant),
                    shot.Scoped ? "yes" : "no",
                    Number(shot.ImpactXCm),
                    Number(shot.ImpactYCm),
                    Number(shot.DistanceFromCentreCm),
                    shot.Ring > 0 ? shot.Ring.ToString(Invariant) : string.Empty,
                    shot.Result,
                    shot.Points.ToString(Invariant),
                    shot.RunningTotal.ToString(Invariant));
            }

            csv.Append("\r\n");
            Row(csv, "Target zones");
            Row(csv, "Ring", "Inner radius (cm)", "Outer radius (cm)", "Points", "Shots");
            foreach (ReportZoneRow zone in report.Zones)
            {
                Row(
                    csv,
                    zone.Ring.ToString(Invariant),
                    zone.InnerRadiusCm.ToString("0.0", Invariant),
                    zone.OuterRadiusCm.ToString("0.0", Invariant),
                    zone.Points.ToString(Invariant),
                    zone.ShotCount.ToString(Invariant));
            }

            Row(csv, "Outside", report.TargetRadiusCm.ToString("0.0", Invariant), string.Empty, "0", report.MissCount.ToString(Invariant));
            csv.Append("\r\n");

            Row(csv, "Analysis");
            Facts(csv, report.AnalysisFacts);
            return csv.ToString();
        }

        private static void Facts(StringBuilder csv, IEnumerable<KeyValuePair<string, string>> facts)
        {
            foreach (KeyValuePair<string, string> fact in facts)
            {
                Row(csv, fact.Key, fact.Value);
            }
        }

        private static string Number(double? value) => value.HasValue ? value.Value.ToString("0.00", Invariant) : string.Empty;

        private static void Row(StringBuilder csv, params string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0)
                {
                    csv.Append(',');
                }

                csv.Append(Escape(cells[i]));
            }

            csv.Append("\r\n");
        }

        /// <summary>RFC 4180 quoting; a leading = + - @ is prefixed so spreadsheets never treat text as a formula.</summary>
        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.Length > 1 && IsFormulaStart(value[0]) && !double.TryParse(value, NumberStyles.Float, Invariant, out _))
            {
                value = "'" + value;
            }

            bool needsQuotes = value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0;
            return needsQuotes ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }

        private static bool IsFormulaStart(char c) => c == '=' || c == '+' || c == '-' || c == '@';
    }
}
