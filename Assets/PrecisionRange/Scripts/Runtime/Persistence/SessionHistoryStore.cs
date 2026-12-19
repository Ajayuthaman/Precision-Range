using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PrecisionRange.Domain.Session;
using UnityEngine;

namespace PrecisionRange.Persistence
{
    /// <summary>Result of reading the history folder: the sessions that loaded, and the files that could not be read.</summary>
    public sealed class HistoryLoadResult
    {
        public HistoryLoadResult(IReadOnlyList<SessionSnapshot> sessions, IReadOnlyList<string> unreadableFiles)
        {
            Sessions = sessions;
            UnreadableFiles = unreadableFiles;
        }

        /// <summary>Newest first.</summary>
        public IReadOnlyList<SessionSnapshot> Sessions { get; }

        public IReadOnlyList<string> UnreadableFiles { get; }
    }

    /// <summary>
    /// Keeps every completed session as one JSON file on this machine. This local copy holds everything,
    /// trajectories included, and is the source for history, analysis and replay. It is written before any
    /// database attempt, so a database failure can never lose a session.
    /// </summary>
    public sealed class SessionHistoryStore
    {
        private const string FileExtension = ".json";
        private static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false);

        public SessionHistoryStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("A history directory is required.", nameof(directory));
            }

            DirectoryPath = directory;
        }

        public string DirectoryPath { get; }

        /// <summary>
        /// Writes the session and returns the file path. Saving the same session again replaces its file.
        /// </summary>
        /// <exception cref="IOException">The file could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The folder is not writable.</exception>
        public string Save(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Directory.CreateDirectory(DirectoryPath);
            string path = Path.Combine(DirectoryPath, FileNameFor(snapshot));
            string json = JsonUtility.ToJson(SessionFileMapper.ToDto(snapshot), true);

            // Write to a temporary file first and swap it in, so a crash mid-write never leaves a half-written session.
            string temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, json, Utf8WithoutBom);
            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, null);
            }
            else
            {
                File.Move(temporaryPath, path);
            }

            return path;
        }

        /// <summary>True if at least one session file exists, without reading any of them.</summary>
        public bool HasSessions() =>
            Directory.Exists(DirectoryPath) && Directory.EnumerateFiles(DirectoryPath, "*" + FileExtension).Any();

        /// <summary>Loads every readable session; damaged or foreign files are listed instead of stopping the load.</summary>
        public HistoryLoadResult LoadAll()
        {
            var sessions = new List<SessionSnapshot>();
            var unreadable = new List<string>();
            if (!Directory.Exists(DirectoryPath))
            {
                return new HistoryLoadResult(sessions, unreadable);
            }

            foreach (string path in Directory.GetFiles(DirectoryPath, "*" + FileExtension))
            {
                try
                {
                    sessions.Add(Load(path));
                }
                catch (Exception exception) when (exception is FormatException || exception is IOException || exception is ArgumentException || exception is UnauthorizedAccessException)
                {
                    Debug.LogWarning($"Skipping unreadable session file '{Path.GetFileName(path)}': {exception.Message}");
                    unreadable.Add(Path.GetFileName(path));
                }
            }

            return new HistoryLoadResult(sessions.OrderByDescending(session => session.StartedAtUtc).ToList(), unreadable);
        }

        /// <summary>
        /// Loads only the given sessions, found by the id in their file names, without reading the rest of the
        /// history. Missing or unreadable sessions are skipped.
        /// </summary>
        public IReadOnlyList<SessionSnapshot> LoadSessions(IEnumerable<Guid> sessionIds)
        {
            var sessions = new List<SessionSnapshot>();
            if (sessionIds == null || !Directory.Exists(DirectoryPath))
            {
                return sessions;
            }

            foreach (Guid id in sessionIds)
            {
                foreach (string path in Directory.GetFiles(DirectoryPath, "*_" + id.ToString("N") + FileExtension))
                {
                    try
                    {
                        SessionSnapshot snapshot = Load(path);
                        if (snapshot.SessionId == id)
                        {
                            sessions.Add(snapshot);
                        }
                    }
                    catch (Exception exception) when (exception is FormatException || exception is IOException || exception is ArgumentException || exception is UnauthorizedAccessException)
                    {
                        Debug.LogWarning($"Skipping unreadable session file '{Path.GetFileName(path)}': {exception.Message}");
                    }
                }
            }

            return sessions;
        }

        /// <exception cref="FormatException">The file is not a valid session.</exception>
        public static SessionSnapshot Load(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            SessionFileDto dto = JsonUtility.FromJson<SessionFileDto>(json);
            return SessionFileMapper.FromDto(dto);
        }

        /// <summary>Start time first so files sort chronologically in Explorer; the id keeps names unique.</summary>
        public static string FileNameFor(SessionSnapshot snapshot) =>
            string.Format(
                CultureInfo.InvariantCulture,
                "{0:yyyyMMdd-HHmmss}_{1:N}{2}",
                snapshot.StartedAtUtc,
                snapshot.SessionId,
                FileExtension);
    }
}
