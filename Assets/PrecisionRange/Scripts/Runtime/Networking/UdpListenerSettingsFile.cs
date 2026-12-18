using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PrecisionRange.Networking
{
    public sealed class UdpSettingsLoadResult
    {
        public UdpSettingsLoadResult(UdpListenerSettings settings, string problem)
        {
            Settings = settings;
            Problem = problem;
        }

        /// <summary>Usable settings, or null when the listener should stay off.</summary>
        public UdpListenerSettings Settings { get; }

        /// <summary>Why the listener is off; null when <see cref="Settings"/> is set.</summary>
        public string Problem { get; }
    }

    /// <summary>Reads <c>network.json</c>, creating it with the default ports the first time.</summary>
    public static class UdpListenerSettingsFile
    {
        public const string FileName = "network.json";

        private static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false);

        public static UdpSettingsLoadResult Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    string directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    File.WriteAllText(path, JsonUtility.ToJson(new UdpListenerSettings(), true), Utf8WithoutBom);
                }

                UdpListenerSettings settings = JsonUtility.FromJson<UdpListenerSettings>(File.ReadAllText(path, Utf8WithoutBom));
                if (settings == null)
                {
                    return new UdpSettingsLoadResult(null, "settings file is empty: " + path);
                }

                if (!settings.Enabled)
                {
                    return new UdpSettingsLoadResult(null, "switched off in " + path);
                }

                IReadOnlyList<string> problems = settings.Validate();
                return problems.Count > 0
                    ? new UdpSettingsLoadResult(null, string.Join("; ", problems) + " in " + path)
                    : new UdpSettingsLoadResult(settings, null);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                return new UdpSettingsLoadResult(null, "could not read " + path + " (" + exception.Message + ")");
            }
        }
    }
}
