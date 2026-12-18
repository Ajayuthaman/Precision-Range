using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PrecisionRange.Persistence
{
    public enum DatabaseSettingsState
    {
        Ready,
        Disabled,
        Invalid,
    }

    public sealed class DatabaseSettingsLoadResult
    {
        public DatabaseSettingsLoadResult(DatabaseSettingsState state, DatabaseSettings settings, string message)
        {
            State = state;
            Settings = settings;
            Message = message;
        }

        public DatabaseSettingsState State { get; }

        /// <summary>Set when <see cref="State"/> is <see cref="DatabaseSettingsState.Ready"/>.</summary>
        public DatabaseSettings Settings { get; }

        public string Message { get; }
    }

    /// <summary>Reads <c>database.json</c>, creating a switched-off template the first time.</summary>
    public static class DatabaseSettingsFile
    {
        public const string FileName = "database.json";

        private static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false);

        /// <param name="path">Full path of the settings file.</param>
        /// <param name="environmentPassword">Password from the environment; used instead of the file's when set.</param>
        public static DatabaseSettingsLoadResult Load(string path, string environmentPassword)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A settings path is required.", nameof(path));
            }

            try
            {
                if (!File.Exists(path))
                {
                    WriteTemplate(path);
                    return new DatabaseSettingsLoadResult(DatabaseSettingsState.Disabled, null, "off (set Enabled in " + path + ")");
                }

                DatabaseSettings settings = JsonUtility.FromJson<DatabaseSettings>(File.ReadAllText(path, Utf8WithoutBom));
                if (settings == null)
                {
                    return new DatabaseSettingsLoadResult(DatabaseSettingsState.Invalid, null, "settings file is empty: " + path);
                }

                if (!settings.Enabled)
                {
                    return new DatabaseSettingsLoadResult(DatabaseSettingsState.Disabled, null, "off (set Enabled in " + path + ")");
                }

                if (!string.IsNullOrEmpty(environmentPassword))
                {
                    settings.Password = environmentPassword;
                }

                IReadOnlyList<string> problems = settings.Validate();
                if (problems.Count > 0)
                {
                    return new DatabaseSettingsLoadResult(DatabaseSettingsState.Invalid, null, string.Join("; ", problems) + " in " + path);
                }

                return new DatabaseSettingsLoadResult(DatabaseSettingsState.Ready, settings, "MySQL " + settings.Host + ":" + settings.Port + "/" + settings.Database);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                // JsonUtility reports malformed JSON as an ArgumentException.
                return new DatabaseSettingsLoadResult(DatabaseSettingsState.Invalid, null, "could not read " + path + " (" + exception.Message + ")");
            }
        }

        public static void WriteTemplate(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, JsonUtility.ToJson(new DatabaseSettings(), true), Utf8WithoutBom);
        }
    }
}
