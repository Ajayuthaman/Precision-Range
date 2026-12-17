using System;
using NUnit.Framework;
using PrecisionRange.Domain.Analysis;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Presentation;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class AnalysisTextTests
    {
        [TestCase(0.012, -0.004, "1.2 cm right, 0.4 cm low")]
        [TestCase(-0.03, 0.0, "3.0 cm left")]
        [TestCase(0.0, 0.025, "2.5 cm high")]
        [TestCase(0.0001, -0.0002, "centred")]
        public void Offset_DescribesDirectionInWords(double x, double y, string expected)
        {
            Assert.That(AnalysisText.Offset(new Vector2D(x, y)), Is.EqualTo(expected));
        }

        [Test]
        public void Offset_WithoutValue_IsNotAvailable()
        {
            Assert.That(AnalysisText.Offset(null), Is.EqualTo(AnalysisText.NotAvailable));
        }

        [Test]
        public void Position_IsSignedCentimetres()
        {
            Assert.That(AnalysisText.Position(new Vector2D(0.123d, -0.05d)), Is.EqualTo("+12.3, -5.0"));
            Assert.That(AnalysisText.Position(Vector2D.Zero), Is.EqualTo("0.0, 0.0"));
        }

        [Test]
        public void ScoreSum_ListsEveryShotAndTheTotal()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), new Vector2D(0.15d, 0d), null);

            Assert.That(AnalysisText.ScoreSum(snapshot), Is.EqualTo("10 + 8 + 0 = 18"));
        }

        [Test]
        public void ScoreSum_WithoutShots_SaysSo()
        {
            Assert.That(AnalysisText.ScoreSum(DomainTestData.CreateSnapshot()), Is.EqualTo("No shots fired: total 0"));
        }

        [Test]
        public void ZoneCounts_ListsRingsThenMisses()
        {
            ShotAnalysis analysis = ShotAnalyzer.Analyze(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), new Vector2D(0.15d, 0d), new Vector2D(2d, 0d)));

            Assert.That(AnalysisText.ZoneCounts(analysis), Is.EqualTo("R1 1 · R2 1 · R3 0 · R4 0 · R5 0 · Miss 1"));
        }

        [Test]
        public void ShortId_IsFirstEightHexCharacters()
        {
            Assert.That(AnalysisText.ShortId(new Guid("0a1b2c3d-0000-0000-0000-000000000000")), Is.EqualTo("0A1B2C3D"));
        }

        [Test]
        public void StatisticLines_HaveMatchingLabelAndValueCounts()
        {
            ShotAnalysis analysis = ShotAnalyzer.Analyze(DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), new Vector2D(0.1d, 0.1d)));

            AnalysisText.StatisticLines(analysis, out string labels, out string values);

            Assert.That(labels.Split('\n').Length, Is.EqualTo(values.Split('\n').Length));
        }
    }
}
