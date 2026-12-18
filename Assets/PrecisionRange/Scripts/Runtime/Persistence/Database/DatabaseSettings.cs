using System;
using System.Collections.Generic;

namespace PrecisionRange.Persistence
{
    /// <summary>
    /// MySQL connection settings, read from <c>database.json</c> in the player's data folder. That file is
    /// created on first run with the database switched off and is never part of the project or the build.
    /// </summary>
    [Serializable]
    public sealed class DatabaseSettings
    {
        public const string PasswordEnvironmentVariable = "PRECISIONRANGE_DB_PASSWORD";

        public bool Enabled;
        public string Host = "localhost";
        public int Port = 3306;
        public string Database = "precision_range";
        public string User = "precision_range";
        public string Password = string.Empty;
        public string SslMode = "Preferred";
        public bool AllowPublicKeyRetrieval = true;
        public int ConnectTimeoutSeconds = 5;

        /// <summary>Problems that would stop a connection, in plain words; empty when the settings are usable.</summary>
        public IReadOnlyList<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(Host))
            {
                problems.Add("Host is empty");
            }

            if (Port < 1 || Port > 65535)
            {
                problems.Add("Port must be between 1 and 65535");
            }

            if (string.IsNullOrWhiteSpace(Database))
            {
                problems.Add("Database is empty");
            }

            if (string.IsNullOrWhiteSpace(User))
            {
                problems.Add("User is empty");
            }

            if (ConnectTimeoutSeconds < 1 || ConnectTimeoutSeconds > 60)
            {
                problems.Add("ConnectTimeoutSeconds must be between 1 and 60");
            }

            return problems;
        }
    }
}
