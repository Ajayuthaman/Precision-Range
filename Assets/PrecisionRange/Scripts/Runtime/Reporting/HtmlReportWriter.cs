using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace PrecisionRange.Reporting
{
    /// <summary>
    /// Writes a report as a single self-contained HTML page laid out for A4 printing. Open it in any browser and
    /// print it, or choose "Save as PDF" in the print dialog. The target plot is an inline SVG, so it prints sharply.
    /// </summary>
    public static class HtmlReportWriter
    {
        private const double PlotSizePx = 300d;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Write(SessionReport report)
        {
            var html = new StringBuilder(16384);
            string title = $"Session report - {report.Snapshot.Shooter.DisplayName} - {report.FileStem}";

            html.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
            html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
            html.Append("<title>").Append(E(title)).Append("</title>\n");
            html.Append("<style>\n").Append(Styles).Append("</style>\n</head>\n<body>\n");

            html.Append("<div class=\"toolbar\"><button onclick=\"window.print()\">Print or save as PDF</button></div>\n");
            html.Append("<main>\n<header>\n<div class=\"brand\">PRECISION RANGE</div>\n<h1>Session report</h1>\n");
            html.Append("<p class=\"sub\">").Append(E(report.Snapshot.Scenario.Name)).Append(" &middot; ")
                .Append(E(report.Snapshot.Shooter.DisplayName)).Append(" &middot; generated ")
                .Append(E(report.GeneratedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Invariant))).Append("</p>\n</header>\n");

            // Headline numbers.
            html.Append("<section class=\"tiles\">\n");
            Tile(html, "Total score", $"{report.Snapshot.TotalScore}", $"of {report.Analysis.MaximumPossibleScore}");
            Tile(html, "Shots", $"{report.Snapshot.ShotCount}", $"of {report.Snapshot.Settings.MaxShots}");
            Tile(html, "Hits", $"{report.Snapshot.HitCount}", $"{report.Snapshot.MissCount} missed");
            Tile(html, "Duration", report.Snapshot.ActiveDurationSeconds.ToString("0.0", Invariant) + " s", "of " + report.Snapshot.Settings.TimeLimitSeconds.ToString("0", Invariant) + " s");
            html.Append("</section>\n");

            // Session facts beside the target plot.
            html.Append("<section class=\"split\">\n<div>\n<h2>Session</h2>\n");
            Facts(html, report.SessionFacts);
            html.Append("<h2>Score</h2>\n");
            Facts(html, report.ScoreFacts);
            html.Append("</div>\n<figure>\n").Append(TargetPlot(report));
            html.Append("<figcaption>Where each shot crossed the target face. Numbers are the shot order; red marks scored no points. Shots far outside the target are shown at the edge of the plot; the shot table has their exact position.</figcaption>\n</figure>\n</section>\n");

            ShotTable(html, report);

            html.Append("<section class=\"split\">\n<div>\n<h2>Analysis</h2>\n");
            Facts(html, report.AnalysisFacts);
            html.Append("</div>\n<div>\n<h2>Target zones</h2>\n");
            ZoneTable(html, report);
            html.Append("</div>\n</section>\n");

            html.Append("<footer>Impact positions are measured on the target face in centimetres from the centre (x to the right, y up). ")
                .Append("A shot scores the points of the ring it lands in; a shot on a ring line scores the inner ring; anything outside the outer ring scores 0. ")
                .Append("Trajectories and replay data stay in the local session file and are not part of this report.</footer>\n");
            html.Append("</main>\n</body>\n</html>\n");
            return html.ToString();
        }

        private static void Tile(StringBuilder html, string label, string value, string note)
        {
            html.Append("<div class=\"tile\"><div class=\"label\">").Append(E(label)).Append("</div><div class=\"value\">")
                .Append(E(value)).Append("</div><div class=\"note\">").Append(E(note)).Append("</div></div>\n");
        }

        private static void Facts(StringBuilder html, IEnumerable<KeyValuePair<string, string>> facts)
        {
            html.Append("<table class=\"facts\">\n");
            foreach (KeyValuePair<string, string> fact in facts)
            {
                html.Append("<tr><th>").Append(E(fact.Key)).Append("</th><td>").Append(E(fact.Value)).Append("</td></tr>\n");
            }

            html.Append("</table>\n");
        }

        private static void ShotTable(StringBuilder html, SessionReport report)
        {
            html.Append("<section>\n<h2>Shots</h2>\n");
            if (report.Shots.Count == 0)
            {
                html.Append("<p>No shots were fired in this session.</p>\n</section>\n");
                return;
            }

            html.Append("<table class=\"grid\">\n<thead><tr><th>#</th><th>Time</th><th>Fired at</th><th>Mouse (px)</th><th>Scope</th>")
                .Append("<th>Impact x, y (cm)</th><th>From centre</th><th>Ring</th><th>Result</th><th>Points</th><th>Total</th></tr></thead>\n<tbody>\n");
            foreach (ReportShotRow shot in report.Shots)
            {
                string impact = shot.ImpactXCm.HasValue
                    ? string.Format(Invariant, "{0:+0.0;-0.0;0.0}, {1:+0.0;-0.0;0.0}", shot.ImpactXCm.Value, shot.ImpactYCm.Value)
                    : "-";
                string distance = shot.DistanceFromCentreCm.HasValue ? shot.DistanceFromCentreCm.Value.ToString("0.0", Invariant) + " cm" : "-";
                html.Append(shot.Points > 0 ? "<tr>" : "<tr class=\"miss\">")
                    .Append("<td>").Append(shot.Number.ToString(Invariant)).Append("</td>")
                    .Append("<td>").Append(shot.ElapsedSeconds.ToString("0.0", Invariant)).Append(" s</td>")
                    .Append("<td>").Append(E(shot.FiredAtUtc.ToLocalTime().ToString("HH:mm:ss.f", Invariant))).Append("</td>")
                    .Append("<td>").Append(string.Format(Invariant, "{0:0}, {1:0}", shot.MouseX, shot.MouseY)).Append("</td>")
                    .Append("<td>").Append(shot.Scoped ? "yes" : "no").Append("</td>")
                    .Append("<td>").Append(impact).Append("</td>")
                    .Append("<td>").Append(distance).Append("</td>")
                    .Append("<td>").Append(shot.Ring > 0 ? shot.Ring.ToString(Invariant) : "-").Append("</td>")
                    .Append("<td>").Append(E(shot.Result)).Append("</td>")
                    .Append("<td class=\"num\">").Append(shot.Points.ToString(Invariant)).Append("</td>")
                    .Append("<td class=\"num\">").Append(shot.RunningTotal.ToString(Invariant)).Append("</td></tr>\n");
            }

            html.Append("</tbody>\n<tfoot><tr><td colspan=\"9\">Total</td><td class=\"num\">")
                .Append(report.Snapshot.TotalScore.ToString(Invariant)).Append("</td><td></td></tr></tfoot>\n</table>\n</section>\n");
        }

        private static void ZoneTable(StringBuilder html, SessionReport report)
        {
            html.Append("<table class=\"grid\">\n<thead><tr><th>Ring</th><th>Radius (cm)</th><th>Points</th><th>Shots</th></tr></thead>\n<tbody>\n");
            foreach (ReportZoneRow zone in report.Zones)
            {
                html.Append("<tr><td>").Append(zone.Ring.ToString(Invariant)).Append("</td><td>")
                    .Append(string.Format(Invariant, "{0:0} - {1:0}", zone.InnerRadiusCm, zone.OuterRadiusCm)).Append("</td><td class=\"num\">")
                    .Append(zone.Points.ToString(Invariant)).Append("</td><td class=\"num\">")
                    .Append(zone.ShotCount.ToString(Invariant)).Append("</td></tr>\n");
            }

            html.Append("<tr class=\"miss\"><td>Outside</td><td>over ").Append(report.TargetRadiusCm.ToString("0", Invariant))
                .Append("</td><td class=\"num\">0</td><td class=\"num\">").Append(report.MissCount.ToString(Invariant)).Append("</td></tr>\n</tbody>\n</table>\n");
        }

        /// <summary>The target drawn to scale with each impact numbered; impacts beyond the plot are pinned to its edge.</summary>
        private static string TargetPlot(SessionReport report)
        {
            double radius = report.TargetRadiusCm;
            // A fixed scale keeps the target readable; shots further out are pinned to the edge of the plot.
            double extent = radius * 1.25d;
            double scale = PlotSizePx / 2d / extent;
            double centre = PlotSizePx / 2d;

            var svg = new StringBuilder(4096);
            svg.Append(string.Format(Invariant, "<svg class=\"plot\" viewBox=\"0 0 {0:0} {0:0}\" width=\"{0:0}\" height=\"{0:0}\" role=\"img\" aria-label=\"Target plot\">\n", PlotSizePx));
            svg.Append(string.Format(Invariant, "<rect width=\"{0:0}\" height=\"{0:0}\" fill=\"#f4f6f7\"/>\n", PlotSizePx));

            // Rings from the outside in, alternating shades, each labelled with its points.
            string[] fills = { "#ffffff", "#e8eced", "#d3dadc", "#bcc6c9", "#a4b2b6" };
            for (int i = report.Zones.Count - 1; i >= 0; i--)
            {
                ReportZoneRow zone = report.Zones[i];
                svg.Append(string.Format(Invariant, "<circle cx=\"{0:0.0}\" cy=\"{0:0.0}\" r=\"{1:0.0}\" fill=\"{2}\" stroke=\"#6b7a7f\" stroke-width=\"0.8\"/>\n", centre, zone.OuterRadiusCm * scale, fills[i % fills.Length]));
            }

            foreach (ReportZoneRow zone in report.Zones)
            {
                double labelX = centre - ((zone.InnerRadiusCm + zone.OuterRadiusCm) / 2d * scale);
                svg.Append(string.Format(Invariant, "<text x=\"{0:0.0}\" y=\"{1:0.0}\" class=\"ring\">{2}</text>\n", labelX, centre + 3.5d, zone.Points));
            }

            svg.Append(string.Format(Invariant, "<line x1=\"{0:0.0}\" y1=\"{1:0.0}\" x2=\"{2:0.0}\" y2=\"{1:0.0}\" class=\"axis\"/><line x1=\"{1:0.0}\" y1=\"{0:0.0}\" x2=\"{1:0.0}\" y2=\"{2:0.0}\" class=\"axis\"/>\n", 0d, centre, PlotSizePx));

            // Mean point of impact.
            if (report.Analysis.MeanPointOfImpact.HasValue)
            {
                double mx = centre + (report.Analysis.MeanPointOfImpact.Value.X * 100d * scale);
                double my = centre - (report.Analysis.MeanPointOfImpact.Value.Y * 100d * scale);
                svg.Append(string.Format(Invariant, "<path d=\"M{0:0.0} {1:0.0}h10M{2:0.0} {3:0.0}v10\" class=\"mpi\"/>\n", mx - 5d, my, mx, my - 5d));
            }

            foreach (ReportShotRow shot in report.Shots.Where(shot => shot.ImpactXCm.HasValue))
            {
                double x = shot.ImpactXCm.Value;
                double y = shot.ImpactYCm.Value;
                double distance = Math.Sqrt((x * x) + (y * y));
                double limit = extent * 0.96d;
                if (distance > limit)
                {
                    x *= limit / distance;
                    y *= limit / distance;
                }

                double px = centre + (x * scale);
                double py = centre - (y * scale);
                string css = shot.Points > 0 ? "hit" : "off";
                svg.Append(string.Format(Invariant, "<g class=\"{0}\"><circle cx=\"{1:0.0}\" cy=\"{2:0.0}\" r=\"8\"/><text x=\"{1:0.0}\" y=\"{3:0.0}\">{4}</text></g>\n", css, px, py, py + 3.5d, shot.Number));
            }

            svg.Append("</svg>\n");
            return svg.ToString();
        }

        private static string E(string text) => WebUtility.HtmlEncode(text ?? string.Empty);

        private const string Styles = @"
:root { --ink:#1d2a2e; --muted:#5f6f74; --line:#d5dcde; --accent:#2fa4a0; --danger:#c8504a; }
* { box-sizing:border-box; }
body { margin:0; background:#e9eef0; color:var(--ink); font:13px/1.45 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; }
.toolbar { max-width:210mm; margin:16px auto 0; text-align:right; }
.toolbar button { font:inherit; font-weight:600; padding:8px 16px; border:0; border-radius:6px; background:var(--accent); color:#fff; cursor:pointer; }
main { max-width:210mm; margin:12px auto 32px; padding:14mm 14mm 10mm; background:#fff; box-shadow:0 2px 12px rgba(0,0,0,.12); }
header { border-bottom:3px solid var(--accent); padding-bottom:8px; margin-bottom:14px; }
.brand { font-size:11px; letter-spacing:4px; color:var(--accent); font-weight:700; }
h1 { margin:2px 0 0; font-size:24px; }
.sub { margin:2px 0 0; color:var(--muted); }
h2 { font-size:13px; letter-spacing:2px; text-transform:uppercase; color:var(--muted); margin:16px 0 6px; }
.tiles { display:grid; grid-template-columns:repeat(4,1fr); gap:8px; }
.tile { border:1px solid var(--line); border-radius:6px; padding:8px 10px; }
.tile .label { font-size:10px; letter-spacing:1.5px; text-transform:uppercase; color:var(--muted); }
.tile .value { font-size:24px; font-weight:700; color:var(--accent); }
.tile .note { font-size:11px; color:var(--muted); }
.split { display:grid; grid-template-columns:1fr auto; gap:18px; align-items:start; }
figure { margin:16px 0 0; width:300px; }
figcaption { font-size:10.5px; color:var(--muted); margin-top:4px; }
table { border-collapse:collapse; width:100%; }
.facts th { text-align:left; font-weight:600; color:var(--muted); width:38%; padding:3px 8px 3px 0; vertical-align:top; }
.facts td { padding:3px 0; word-break:break-word; }
.grid th { text-align:left; font-size:10.5px; letter-spacing:.5px; color:var(--muted); border-bottom:1.5px solid var(--ink); padding:4px 6px; white-space:nowrap; }
.grid td { border-bottom:1px solid var(--line); padding:4px 6px; white-space:nowrap; }
.grid .num { text-align:right; font-variant-numeric:tabular-nums; }
.grid tfoot td { font-weight:700; border-bottom:0; border-top:1.5px solid var(--ink); }
.grid tr.miss td { color:var(--danger); }
.plot .ring { font-size:9px; fill:#4d5c61; text-anchor:middle; }
.plot .axis { stroke:#8a989c; stroke-width:.6; stroke-dasharray:3 3; }
.plot .mpi { stroke:#1d2a2e; stroke-width:1.6; fill:none; }
.plot g circle { stroke:#fff; stroke-width:1.2; }
.plot g text { font-size:9px; font-weight:700; fill:#fff; text-anchor:middle; }
.plot .hit circle { fill:var(--accent); }
.plot .off circle { fill:var(--danger); }
footer { margin-top:16px; padding-top:8px; border-top:1px solid var(--line); font-size:10.5px; color:var(--muted); }
@page { size:A4; margin:12mm; }
@media print {
  body { background:#fff; font-size:10.5px; }
  .toolbar { display:none; }
  main { margin:0; padding:0; max-width:none; box-shadow:none; }
  header { margin-bottom:8px; }
  h1 { font-size:20px; }
  h2 { margin:10px 0 4px; font-size:11px; }
  .tile { padding:5px 8px; }
  .tile .value { font-size:18px; }
  .facts th, .facts td { padding-top:1.5px; padding-bottom:1.5px; }
  .grid th, .grid td { padding:2.5px 5px; }
  figure { margin-top:10px; width:240px; }
  .plot { width:240px; height:240px; }
  tr, figure, .tiles { break-inside:avoid; }
  footer { margin-top:10px; }
}
";
    }
}
