using System;
using System.IO;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Persistence;
using PrecisionRange.Tests.EditMode.Domain;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SessionHistoryStoreTests
    {
        private string _directory;
        private SessionHistoryStore _store;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "PrecisionRangeTests", Guid.NewGuid().ToString("N"));
            _store = new SessionHistoryStore(_directory);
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
        public void SaveThenLoad_ReturnsTheSameSession()
        {
            SessionSnapshot original = DomainTestData.CreateSnapshot(new Vector2D(0.05d, 0.01d), null);

            string path = _store.Save(original);
            SessionSnapshot loaded = SessionHistoryStore.Load(path);

            Assert.That(File.Exists(path), Is.True);
            Assert.That(loaded.SessionId, Is.EqualTo(original.SessionId));
            Assert.That(loaded.TotalScore, Is.EqualTo(original.TotalScore));
            Assert.That(loaded.ShotCount, Is.EqualTo(original.ShotCount));
            ShotRecord shot = loaded.Shots[0];
            Assert.That(shot.ImpactLocal.Value.X, Is.EqualTo(0.05d).Within(1e-12));
            Assert.That(shot.Trajectory.Count, Is.EqualTo(original.Shots[0].Trajectory.Count));
        }

        [Test]
        public void SavingTheSameSessionTwice_KeepsOneFile()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d));

            _store.Save(snapshot);
            _store.Save(snapshot);

            Assert.That(Directory.GetFiles(_directory, "*.json").Length, Is.EqualTo(1));
            Assert.That(Directory.GetFiles(_directory, "*.tmp").Length, Is.Zero, "No temporary files are left behind.");
        }

        [Test]
        public void LoadAll_WithoutFolder_ReturnsEmpty()
        {
            HistoryLoadResult result = _store.LoadAll();

            Assert.That(result.Sessions, Is.Empty);
            Assert.That(result.UnreadableFiles, Is.Empty);
        }

        [Test]
        public void LoadAll_SkipsUnreadableFilesAndReportsThem()
        {
            _store.Save(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d)));
            File.WriteAllText(Path.Combine(_directory, "broken.json"), "{ this is not json");
            File.WriteAllText(Path.Combine(_directory, "other.json"), "{\"FormatVersion\": 7}");

            HistoryLoadResult result = _store.LoadAll();

            Assert.That(result.Sessions.Count, Is.EqualTo(1));
            Assert.That(result.UnreadableFiles, Is.EquivalentTo(new[] { "broken.json", "other.json" }));
        }

        [Test]
        public void LoadAll_ReturnsNewestFirst()
        {
            SessionSnapshot older = CreateSessionStartingAt(new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc));
            SessionSnapshot newer = CreateSessionStartingAt(new DateTime(2026, 1, 2, 9, 0, 0, DateTimeKind.Utc));
            _store.Save(older);
            _store.Save(newer);

            HistoryLoadResult result = _store.LoadAll();

            Assert.That(result.Sessions[0].SessionId, Is.EqualTo(newer.SessionId));
            Assert.That(result.Sessions[1].SessionId, Is.EqualTo(older.SessionId));
        }

        [Test]
        public void SavedFile_IsReadableJson()
        {
            string path = _store.Save(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d)));
            string json = File.ReadAllText(path);

            SessionFileDto dto = JsonUtility.FromJson<SessionFileDto>(json);

            Assert.That(dto.FormatVersion, Is.EqualTo(SessionFileMapper.CurrentFormatVersion));
            Assert.That(dto.TotalScore, Is.EqualTo(10));
            Assert.That(json, Does.Contain("\"ShooterName\""));
        }

        private static SessionSnapshot CreateSessionStartingAt(DateTime startUtc)
        {
            return new SessionSnapshot(
                Guid.NewGuid(),
                ShooterIdentity.CreatePlaceholder(),
                DomainTestData.Scenario,
                SessionSettings.CreateDefault(),
                startUtc,
                startUtc.AddSeconds(60d),
                60d,
                SessionEndReason.TimeExpired,
                Array.Empty<ShotRecord>());
        }
    }
}
