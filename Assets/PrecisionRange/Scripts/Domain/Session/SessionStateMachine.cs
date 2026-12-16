using System;
using System.Collections.Generic;

namespace PrecisionRange.Domain.Session
{
    /// <summary>
    /// Explicit transition table for the session lifecycle. Any (state, trigger) pair not listed is rejected,
    /// so invalid button presses or remote commands can never put the session into an inconsistent state.
    /// </summary>
    public sealed class SessionStateMachine
    {
        private static readonly Dictionary<(SessionState, SessionTrigger), SessionState> Transitions =
            new Dictionary<(SessionState, SessionTrigger), SessionState>
            {
                { (SessionState.Idle, SessionTrigger.Start), SessionState.Running },
                { (SessionState.Running, SessionTrigger.Pause), SessionState.Paused },
                { (SessionState.Paused, SessionTrigger.Resume), SessionState.Running },
                { (SessionState.Running, SessionTrigger.Complete), SessionState.Completed },
                { (SessionState.Paused, SessionTrigger.Complete), SessionState.Completed },
                { (SessionState.Running, SessionTrigger.Reset), SessionState.Idle },
                { (SessionState.Paused, SessionTrigger.Reset), SessionState.Idle },
                { (SessionState.Completed, SessionTrigger.Reset), SessionState.Idle },
            };

        /// <summary>Raised after every successful transition with (previous, current).</summary>
        public event Action<SessionState, SessionState> StateChanged;

        public SessionState Current { get; private set; } = SessionState.Idle;

        public bool CanFire(SessionTrigger trigger) => Transitions.ContainsKey((Current, trigger));

        public bool TryFire(SessionTrigger trigger)
        {
            if (!Transitions.TryGetValue((Current, trigger), out SessionState next))
            {
                return false;
            }

            SessionState previous = Current;
            Current = next;
            StateChanged?.Invoke(previous, next);
            return true;
        }
    }
}
