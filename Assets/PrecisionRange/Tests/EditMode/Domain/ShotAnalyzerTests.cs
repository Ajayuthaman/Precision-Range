using System;
using NUnit.Framework;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class ShotAnalyzerTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void Analyze_KnownGroup_ProducesExpectedStatistics()
        {
            // Hits at the centre and 0.15 m either side (zones 1, 2, 2) plus one shot that never reached the target.
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(
                new Vector2D(0d, 0d),
                new Vector2D(0.15d, 0d),
                new Vector2D(-0.15d, 0d),
                null);

            ShotAnalysis analysis = ShotAnalyzer.Analyze(snapshot);

            Assert.That(analysis.TotalScore, Is.EqualTo(26));
            Assert.That(analysis.MaximumPossibleScore, Is.EqualTo(100));
            Assert.That(analysis.ShotCount, Is.EqualTo(4));
            Assert.That(analysis.HitCount, Is.EqualTo(3));
            Assert.That(analysis.MissCount, Is.EqualTo(1));
            Assert.That(analysis.HitRatio, Is.EqualTo(0.75d).Within(Tolerance));
            Assert.That(analysis.AverageScorePerShot, Is.EqualTo(6.5d).Within(Tolerance));
            Assert.That(analysis.MeanPointOfImpact.Value.X, Is.EqualTo(0d).Within(Tolerance));
            Assert.That(analysis.MeanPointOfImpact.Value.Y, Is.EqualTo(0d).Within(Tolerance));
            Assert.That(analysis.ExtremeSpread.Value, Is.EqualTo(0.3d).Within(Tolerance));
            Assert.That(analysis.MeanRadius.Value, Is.EqualTo(0.1d).Within(Tolerance));
            Assert.That(analysis.AverageDistanceFromCentre.Value, Is.EqualTo(0.1d).Within(Tolerance));
            Assert.That(analysis.ZoneShotCounts, Is.EqualTo(new[] { 1, 1, 2, 0, 0, 0 }));
            Assert.That(analysis.BestShot.ShotNumber, Is.EqualTo(1));
            Assert.That(analysis.AverageShotIntervalSeconds.Value, Is.EqualTo(2d).Within(Tolerance));
        }

        [Test]
        public void Analyze_ZoneCountsAddUpToShotCount()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(
                new Vector2D(0.05d, 0.05d),
                new Vector2D(0.35d, 0d),
                new Vector2D(2d, 2d),
                new Vector2D(0d, -0.45d));

            ShotAnalysis analysis = ShotAnalyzer.Analyze(snapshot);

            int sum = 0;
            foreach (int count in analysis.ZoneShotCounts)
            {
                sum += count;
            }

            Assert.That(sum, Is.EqualTo(snapshot.ShotCount));
            Assert.That(analysis.ZoneShotCounts[0], Is.EqualTo(1), "A shot that lands off the target face counts as outside.");
        }

        [Test]
        public void Analyze_NoShots_ReturnsEmptyStatistics()
        {
            ShotAnalysis analysis = ShotAnalyzer.Analyze(DomainTestData.CreateSnapshot());

            Assert.That(analysis.ShotCount, Is.Zero);
            Assert.That(analysis.HitRatio, Is.Zero);
            Assert.That(analysis.AverageScorePerShot, Is.Zero);
            Assert.That(analysis.MeanPointOfImpact, Is.Null);
            Assert.That(analysis.ExtremeSpread, Is.Null);
            Assert.That(analysis.MeanRadius, Is.Null);
            Assert.That(analysis.BestShot, Is.Null);
            Assert.That(analysis.AverageShotIntervalSeconds, Is.Null);
        }

        [Test]
        public void Analyze_SingleHit_HasNoSpread()
        {
            ShotAnalysis analysis = ShotAnalyzer.Analyze(DomainTestData.CreateSnapshot(new Vector2D(0.1d, 0d)));

            Assert.That(analysis.MeanPointOfImpact.Value.X, Is.EqualTo(0.1d).Within(Tolerance));
            Assert.That(analysis.ExtremeSpread, Is.Null);
            Assert.That(analysis.MeanRadius.Value, Is.Zero);
        }

        [Test]
        public void Analyze_BestShotTie_PrefersEarlierShot()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(
                new Vector2D(0.3d, 0d),
                new Vector2D(0.05d, 0d),
                new Vector2D(-0.05d, 0d));

            Assert.That(ShotAnalyzer.Analyze(snapshot).BestShot.ShotNumber, Is.EqualTo(2));
        }

        [Test]
        public void Analyze_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ShotAnalyzer.Analyze(null));
        }
    }
}
