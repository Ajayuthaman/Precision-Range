using System;
using System.IO;
using System.Text;
using PrecisionRange.Domain.Session;

namespace PrecisionRange.Reporting
{
    /// <summary>The two files written for one session report.</summary>
    public sealed class ExportedReport
    {
        public ExportedReport(string csvPath, string htmlPath)
        {
            CsvPath = csvPath;
            HtmlPath = htmlPath;
        }

        public string CsvPath { get; }

        public string HtmlPath { get; }
    }

    /// <summary>Writes the CSV and HTML versions of a session report into a folder, replacing earlier copies.</summary>
    public sealed class ReportExporter
    {
        // The BOM lets Excel open the CSV as UTF-8; the HTML declares its encoding itself.
        private static readonly UTF8Encoding CsvEncoding = new UTF8Encoding(true);
        private static readonly UTF8Encoding HtmlEncoding = new UTF8Encoding(false);

        public ReportExporter(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                throw new ArgumentException("A folder is required.", nameof(directoryPath));
            }

            DirectoryPath = directoryPath;
        }

        public string DirectoryPath { get; }

        /// <exception cref="IOException">The files could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The folder is not writable.</exception>
        public ExportedReport Export(SessionSnapshot snapshot, DateTime generatedAtUtc)
        {
            SessionReport report = SessionReport.Create(snapshot, generatedAtUtc);
            Directory.CreateDirectory(DirectoryPath);

            string stem = Path.Combine(DirectoryPath, "PrecisionRange-Report_" + report.FileStem);
            string csvPath = stem + ".csv";
            string htmlPath = stem + ".html";
            File.WriteAllText(csvPath, CsvReportWriter.Write(report), CsvEncoding);
            File.WriteAllText(htmlPath, HtmlReportWriter.Write(report), HtmlEncoding);
            return new ExportedReport(csvPath, htmlPath);
        }
    }
}
