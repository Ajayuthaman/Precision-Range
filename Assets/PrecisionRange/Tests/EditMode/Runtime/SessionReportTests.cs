using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Reporting;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SessionReportTests
    {
        private static readonly DateTime Generated = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);

        private static SessionSnapshot Snapshot() =>
            DomainTestData.CreateSnapshot(new Vector2D(0.02d, 0.01d), new Vector2D(0.15d, -0.12d), null, new Vector2D(0.9d, 0.4d));

        [Test]
        public void Rows_MatchTheSession()
        {
            SessionSnapshot snapshot = Snapshot();

            SessionReport report = SessionReport.Create(snapshot, Generated);

            Assert.That(report.Shots.Count, Is.EqualTo(snapshot.ShotCount));
            for (int i = 0; i < snapshot.ShotCount; i++)
            {
                Assert.That(report.Shots[i].Number, Is.EqualTo(snapshot.Shots[i].ShotNumber));
                Assert.That(report.Shots[i].Points, Is.EqualTo(snapshot.Shots[i].Points));
                Assert.That(report.Shots[i].ElapsedSeconds, Is.EqualTo(snapshot.Shots[i].ElapsedSeconds));
            }

            Assert.That(report.Shots.Last().RunningTotal, Is.EqualTo(snapshot.TotalScore));
            Assert.That(report.Zones.Sum(zone => zone.ShotCount) + report.MissCount, Is.EqualTo(snapshot.ShotCount));
            Assert.That(report.Shots[2].ImpactXCm, Is.Null, "A shot without an impact has no position.");
            Assert.That(report.Shots[0].ImpactXCm.Value, Is.EqualTo(2d).Within(1e-6));
        }

        [Test]
        public void Csv_HasEveryShotAndMatchingTotal()
        {
            SessionSnapshot snapshot = Snapshot();

            string csv = CsvReportWriter.Write(SessionReport.Create(snapshot, Generated));
            List<string[]> shotRows = ShotRows(csv);

            Assert.That(shotRows.Count, Is.EqualTo(snapshot.ShotCount));
            Assert.That(shotRows.All(row => row.Length == 13), Is.True);
            Assert.That(shotRows.Sum(row => int.Parse(row[11])), Is.EqualTo(snapshot.TotalScore));
            StringAssert.Contains("Target zones", csv);
            StringAssert.Contains("Analysis", csv);
            StringAssert.Contains(snapshot.SessionId.ToString("D"), csv);
        }

        [TestCase("plain", "plain")]
        [TestCase("a,b", "\"a,b\"")]
        [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"")]
        [TestCase("=SUM(A1)", "'=SUM(A1)")]
        [TestCase("-12.5", "-12.5")]
        [TestCase("-", "-")]
        public void Csv_EscapesCells(string value, string expected)
        {
            Assert.That(CsvReportWriter.Escape(value), Is.EqualTo(expected));
        }

        [Test]
        public void Html_HasEveryShotAndPlotMarker()
        {
            SessionSnapshot snapshot = Snapshot();

            string html = HtmlReportWriter.Write(SessionReport.Create(snapshot, Generated));
            string body = html.Substring(html.IndexOf("<tbody>", StringComparison.Ordinal));
            body = body.Substring(0, body.IndexOf("</tbody>", StringComparison.Ordinal));

            Assert.That(Regex.Matches(body, "<tr").Count, Is.EqualTo(snapshot.ShotCount));
            Assert.That(Regex.Matches(html, "<g class=\"(hit|off)\">").Count, Is.EqualTo(snapshot.Shots.Count(shot => shot.ImpactLocal.HasValue)));
            StringAssert.Contains("@media print", html);
            StringAssert.Contains(">" + snapshot.TotalScore + "<", html);
        }

        [Test]
        public void Html_EncodesText()
        {
            string html = HtmlReportWriter.Write(SessionReport.Create(Snapshot(), Generated));

            Assert.That(html, Does.Not.Contain("<script"));
            StringAssert.Contains("&middot;", html);
        }

        [Test]
        public void Exporter_WritesBothFiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "PrecisionRangeTests", Guid.NewGuid().ToString("N"));
            try
            {
                ExportedReport exported = new ReportExporter(folder).Export(Snapshot(), Generated);

                Assert.That(File.Exists(exported.CsvPath), Is.True);
                Assert.That(File.Exists(exported.HtmlPath), Is.True);
                byte[] csv = File.ReadAllBytes(exported.CsvPath);
                Assert.That(csv.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "Excel needs the UTF-8 byte order mark.");
                StringAssert.StartsWith("<!DOCTYPE html>", File.ReadAllText(exported.HtmlPath, Encoding.UTF8));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>The data rows between the "Shots" header row and the next blank line.</summary>
        private static List<string[]> ShotRows(string csv)
        {
            string[] lines = csv.Split(new[] { "\r\n" }, StringSplitOptions.None);
            int header = Array.FindIndex(lines, line => line.StartsWith("Shot,Elapsed", StringComparison.Ordinal));
            return lines.Skip(header + 1).TakeWhile(line => line.Length > 0).Select(line => line.Split(',')).ToList();
        }
    }
}
