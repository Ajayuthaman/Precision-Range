using System;
using NUnit.Framework;
using PrecisionRange.Domain.Session;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class SessionClockTests
    {
        [Test]
        public void Advance_AccumulatesElapsedTime()
        {
            var clock = new SessionClock(60d);

            clock.Advance(1.5d);
            clock.Advance(2.25d);

            Assert.That(clock.ElapsedSeconds, Is.EqualTo(3.75d).Within(1e-12));
            Assert.That(clock.RemainingSeconds, Is.EqualTo(56.25d).Within(1e-12));
            Assert.That(clock.IsExpired, Is.False);
        }

        [Test]
        public void Advance_PastLimit_ClampsAndExpires()
        {
            var clock = new SessionClock(60d);
            clock.Advance(59d);

            double added = clock.Advance(5d);

            Assert.That(added, Is.EqualTo(1d).Within(1e-12));
            Assert.That(clock.ElapsedSeconds, Is.EqualTo(60d));
            Assert.That(clock.RemainingSeconds, Is.Zero);
            Assert.That(clock.IsExpired, Is.True);
        }

        [Test]
        public void Advance_ExactlyToLimit_Expires()
        {
            var clock = new SessionClock(60d);

            clock.Advance(60d);

            Assert.That(clock.IsExpired, Is.True);
        }

        [Test]
        public void Advance_NegativeDelta_Throws()
        {
            var clock = new SessionClock(60d);

            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1d));
        }

        [Test]
        public void Reset_ClearsElapsedTime()
        {
            var clock = new SessionClock(60d);
            clock.Advance(60d);

            clock.Reset();

            Assert.That(clock.ElapsedSeconds, Is.Zero);
            Assert.That(clock.IsExpired, Is.False);
        }

        [TestCase(0d)]
        [TestCase(-1d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void Constructor_InvalidLimit_Throws(double limit)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionClock(limit));
        }
    }
}
