using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PrecisionRange.Persistence
{
    /// <summary>
    /// Ids of sessions that are saved locally but not yet in the database, one per line.
    /// Kept on disk so uploads that failed are retried the next time the game starts.
    /// </summary>
    public sealed class PendingUploadList
    {
        private static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false);

        private readonly string _path;
        private readonly HashSet<Guid> _ids = new HashSet<Guid>();

        public PendingUploadList(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A file path is required.", nameof(path));
            }

            _path = path;
            Load();
        }

        public IReadOnlyCollection<Guid> Ids => _ids;

        public bool Contains(Guid sessionId) => _ids.Contains(sessionId);

        public void Add(Guid sessionId)
        {
            if (_ids.Add(sessionId))
            {
                Save();
            }
        }

        public void Remove(Guid sessionId)
        {
            if (_ids.Remove(sessionId))
            {
                Save();
            }
        }

        private void Load()
        {
            if (!File.Exists(_path))
            {
                return;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(_path, Utf8WithoutBom);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // An unreadable list only means earlier failed uploads are not retried; start empty.
                return;
            }

            foreach (string line in lines)
            {
                if (Guid.TryParse(line.Trim(), out Guid id))
                {
                    _ids.Add(id);
                }
            }
        }

        private void Save()
        {
            string directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = _path + ".tmp";
            File.WriteAllLines(temporaryPath, _ids.Select(id => id.ToString("D")), Utf8WithoutBom);
            if (File.Exists(_path))
            {
                File.Replace(temporaryPath, _path, null);
            }
            else
            {
                File.Move(temporaryPath, _path);
            }
        }
    }
}
