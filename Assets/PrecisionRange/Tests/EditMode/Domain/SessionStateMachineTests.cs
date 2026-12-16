using NUnit.Framework;
using PrecisionRange.Domain.Session;

namespace PrecisionRange.Tests.EditMode.Domain
{
    public class SessionStateMachineTests
    {
        [Test]
        public void NewMachine_StartsIdle()
        {
            Assert.That(new SessionStateMachine().Current, Is.EqualTo(SessionState.Idle));
        }

        [TestCase(SessionState.Idle, SessionTrigger.Start, SessionState.Running)]
        [TestCase(SessionState.Running, SessionTrigger.Pause, SessionState.Paused)]
        [TestCase(SessionState.Paused, SessionTrigger.Resume, SessionState.Running)]
        [TestCase(SessionState.Running, SessionTrigger.Complete, SessionState.Completed)]
        [TestCase(SessionState.Paused, SessionTrigger.Complete, SessionState.Completed)]
        [TestCase(SessionState.Running, SessionTrigger.Reset, SessionState.Idle)]
        [TestCase(SessionState.Paused, SessionTrigger.Reset, SessionState.Idle)]
        [TestCase(SessionState.Completed, SessionTrigger.Reset, SessionState.Idle)]
        public void ValidTrigger_MovesToExpectedState(SessionState from, SessionTrigger trigger, SessionState expected)
        {
            SessionStateMachine machine = MachineIn(from);

            Assert.That(machine.TryFire(trigger), Is.True);
            Assert.That(machine.Current, Is.EqualTo(expected));
        }

        [TestCase(SessionState.Idle, SessionTrigger.Pause)]
        [TestCase(SessionState.Idle, SessionTrigger.Resume)]
        [TestCase(SessionState.Idle, SessionTrigger.Complete)]
        [TestCase(SessionState.Idle, SessionTrigger.Reset)]
        [TestCase(SessionState.Running, SessionTrigger.Start)]
        [TestCase(SessionState.Running, SessionTrigger.Resume)]
        [TestCase(SessionState.Paused, SessionTrigger.Start)]
        [TestCase(SessionState.Paused, SessionTrigger.Pause)]
        [TestCase(SessionState.Completed, SessionTrigger.Start)]
        [TestCase(SessionState.Completed, SessionTrigger.Pause)]
        [TestCase(SessionState.Completed, SessionTrigger.Resume)]
        [TestCase(SessionState.Completed, SessionTrigger.Complete)]
        public void InvalidTrigger_IsRejectedAndStateUnchanged(SessionState from, SessionTrigger trigger)
        {
            SessionStateMachine machine = MachineIn(from);

            Assert.That(machine.CanFire(trigger), Is.False);
            Assert.That(machine.TryFire(trigger), Is.False);
            Assert.That(machine.Current, Is.EqualTo(from));
        }

        [Test]
        public void StateChanged_ReportsPreviousAndCurrent()
        {
            var machine = new SessionStateMachine();
            SessionState? previous = null;
            SessionState? current = null;
            machine.StateChanged += (p, c) =>
            {
                previous = p;
                current = c;
            };

            machine.TryFire(SessionTrigger.Start);

            Assert.That(previous, Is.EqualTo(SessionState.Idle));
            Assert.That(current, Is.EqualTo(SessionState.Running));
        }

        [Test]
        public void RejectedTrigger_DoesNotRaiseStateChanged()
        {
            var machine = new SessionStateMachine();
            int raised = 0;
            machine.StateChanged += (p, c) => raised++;

            machine.TryFire(SessionTrigger.Pause);

            Assert.That(raised, Is.Zero);
        }

        private static SessionStateMachine MachineIn(SessionState state)
        {
            var machine = new SessionStateMachine();
            switch (state)
            {
                case SessionState.Running:
                    machine.TryFire(SessionTrigger.Start);
                    break;
                case SessionState.Paused:
                    machine.TryFire(SessionTrigger.Start);
                    machine.TryFire(SessionTrigger.Pause);
                    break;
                case SessionState.Completed:
                    machine.TryFire(SessionTrigger.Start);
                    machine.TryFire(SessionTrigger.Complete);
                    break;
            }

            Assert.That(machine.Current, Is.EqualTo(state), "Test setup failed to reach the requested state.");
            return machine;
        }
    }
}
