using System;
using System.IO;
using NUnit.Framework;
using PrecisionRange.Persistence;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class DatabaseSettingsTests
    {
        private string _directory;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "PrecisionRangeTests", Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, DatabaseSettingsFile.FileName);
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
        public void Defaults_AreValidAndSwitchedOff()
        {
            var settings = new DatabaseSettings();

            Assert.That(settings.Enabled, Is.False);
            Assert.That(settings.Validate(), Is.Empty);
        }

        [Test]
        public void Validate_ListsEachProblem()
        {
            var settings = new DatabaseSettings { Host = " ", Port = 0, Database = string.Empty, User = null, ConnectTimeoutSeconds = 0 };

            Assert.That(settings.Validate().Count, Is.EqualTo(5));
        }

        [Test]
        public void MissingFile_CreatesSwitchedOffTemplate()
        {
            DatabaseSettingsLoadResult result = DatabaseSettingsFile.Load(_path, null);

            Assert.That(result.State, Is.EqualTo(DatabaseSettingsState.Disabled));
            Assert.That(File.Exists(_path), Is.True);
            Assert.That(File.ReadAllText(_path), Does.Contain("\"Enabled\": false"));
        }

        [Test]
        public void EnabledFile_IsReady()
        {
            WriteEnabled("secret");

            DatabaseSettingsLoadResult result = DatabaseSettingsFile.Load(_path, null);

            Assert.That(result.State, Is.EqualTo(DatabaseSettingsState.Ready));
            Assert.That(result.Settings.Password, Is.EqualTo("secret"));
            Assert.That(result.Message, Does.Not.Contain("secret"));
        }

        [Test]
        public void EnvironmentPassword_ReplacesFilePassword()
        {
            WriteEnabled("from-file");

            DatabaseSettingsLoadResult result = DatabaseSettingsFile.Load(_path, "from-environment");

            Assert.That(result.Settings.Password, Is.EqualTo("from-environment"));
        }

        [Test]
        public void InvalidValues_AreReported()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path, "{ \"Enabled\": true, \"Host\": \"\", \"Port\": 3306, \"Database\": \"precision_range\", \"User\": \"u\", \"ConnectTimeoutSeconds\": 5 }");

            DatabaseSettingsLoadResult result = DatabaseSettingsFile.Load(_path, null);

            Assert.That(result.State, Is.EqualTo(DatabaseSettingsState.Invalid));
            Assert.That(result.Message, Does.Contain("Host"));
        }

        [Test]
        public void MalformedFile_IsReportedNotThrown()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path, "{ this is not json");

            DatabaseSettingsLoadResult result = DatabaseSettingsFile.Load(_path, null);

            Assert.That(result.State, Is.EqualTo(DatabaseSettingsState.Invalid));
        }

        private void WriteEnabled(string password)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path, "{ \"Enabled\": true, \"Host\": \"localhost\", \"Port\": 3306, \"Database\": \"precision_range\", " +
                "\"User\": \"precision_range\", \"Password\": \"" + password + "\", \"SslMode\": \"Preferred\", " +
                "\"AllowPublicKeyRetrieval\": true, \"ConnectTimeoutSeconds\": 5 }");
        }
    }
}
