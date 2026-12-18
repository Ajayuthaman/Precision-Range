using System;
using System.IO;
using NUnit.Framework;
using PrecisionRange.Persistence;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class PendingUploadListTests
    {
        private string _directory;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "PrecisionRangeTests", Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "pending.txt");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void AddedIds_AreKeptAcrossInstances()
        {
            Guid first = Guid.NewGuid();
            Guid second = Guid.NewGuid();
            var list = new PendingUploadList(_path);
            list.Add(first);
            list.Add(second);

            var reloaded = new PendingUploadList(_path);

            Assert.That(reloaded.Contains(first), Is.True);
            Assert.That(reloaded.Contains(second), Is.True);
            Assert.That(reloaded.Ids.Count, Is.EqualTo(2));
        }

        [Test]
        public void RemovedIds_StayRemoved()
        {
            Guid id = Guid.NewGuid();
            var list = new PendingUploadList(_path);
            list.Add(id);
            list.Remove(id);

            Assert.That(new PendingUploadList(_path).Contains(id), Is.False);
        }

        [Test]
        public void UnreadableLines_AreIgnored()
        {
            Guid id = Guid.NewGuid();
            Directory.CreateDirectory(_directory);
            File.WriteAllLines(_path, new[] { "not an id", id.ToString("D"), string.Empty });

            var list = new PendingUploadList(_path);

            Assert.That(list.Ids.Count, Is.EqualTo(1));
            Assert.That(list.Contains(id), Is.True);
        }

        [Test]
        public void MissingFile_StartsEmpty()
        {
            Assert.That(new PendingUploadList(_path).Ids.Count, Is.EqualTo(0));
        }
    }
}
