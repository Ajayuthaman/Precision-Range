using System;
using NUnit.Framework;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;
using PrecisionRange.Tests.EditMode.Domain;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class SessionTextTests
    {
        [Test]
        public void EveryRejectionReason_HasAMessage()
        {
            foreach (ShotRejectionReason reason in Enum.GetValues(typeof(ShotRejectionReason)))
            {
                if (reason == ShotRejectionReason.None)
                {
                    continue;
                }

                Assert.That(SessionText.Rejection(reason), Is.Not.Empty, reason.ToString());
            }
        }

        [Test]
        public void EveryState_HasLabelAndMessage()
        {
            foreach (SessionState state in Enum.GetValues(typeof(SessionState)))
            {
                Assert.That(SessionText.StatusLabel(state), Is.Not.Empty, state.ToString());
                Assert.That(SessionText.StateMessage(state), Is.Not.Empty, state.ToString());
            }
        }

        [Test]
        public void DescribeShot_Hit_ShowsRingPointsAndTime()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0.15d, 0d));

            string text = SessionText.DescribeShot(snapshot.Shots[0]);

            Assert.That(text, Is.EqualTo("Shot 1: ring 2, 8 pts at 2.0 s"));
        }

        [Test]
        public void DescribeShot_Miss_SaysMiss()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D?[] { null });

            string text = SessionText.DescribeShot(snapshot.Shots[0]);

            Assert.That(text, Is.EqualTo("Shot 1: miss, 0 pts at 2.0 s"));
        }

        [Test]
        public void Completion_SummarisesSnapshot()
        {
            SessionSnapshot snapshot = DomainTestData.CreateSnapshot(new Vector2D(0d, 0d), new Vector2D(0.25d, 0d));

            Assert.That(SessionText.Completion(snapshot), Is.EqualTo("Session complete (ended by shooter). 16 points from 2 shots."));
        }

        [Test]
        public void RestartWarning_UsesSingularForOneShot()
        {
            Assert.That(SessionText.RestartWarning(1, 8), Does.Contain("1 recorded shot and"));
            Assert.That(SessionText.RestartWarning(3, 20), Does.Contain("3 recorded shots and"));
        }
    }
}
