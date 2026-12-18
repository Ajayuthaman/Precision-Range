using System;

namespace PrecisionRange.Networking
{
    public enum RemoteLogKind
    {
        Handled,
        Rejected,
        Malformed,
        Error,
    }

    public sealed class RemoteLogEntry
    {
        public RemoteLogEntry(DateTime timeUtc, RemoteLogKind kind, string source, string text)
        {
            TimeUtc = timeUtc;
            Kind = kind;
            Source = source;
            Text = text;
        }

        public DateTime TimeUtc { get; }

        public RemoteLogKind Kind { get; }

        /// <summary>"port 5005 from 127.0.0.1:55000", or the port for receive errors.</summary>
        public string Source { get; }

        public string Text { get; }
    }
}
