using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Session
{
    /// <summary>
    /// Owns the single in-progress session: lifecycle, clock and recorded shots.
    /// When the session completes it publishes an immutable <see cref="SessionSnapshot"/>.
    /// </summary>
    public sealed class SessionRecorder
    {
        private readonly SessionStateMachine _stateMachine = new SessionStateMachine();
        private readonly List<ShotRecord> _shots = new List<ShotRecord>();
        private readonly ReadOnlyCollection<ShotRecord> _readOnlyShots;
        private readonly SessionClock _clock;
        private readonly Func<DateTime> _utcNow;
        private readonly Func<Guid> _newId;
        private DateTime _startedAtUtc;

        public SessionRecorder(SessionSettings settings, ShooterIdentity shooter, RangeScenario scenario)
            : this(settings, shooter, scenario, () => DateTime.UtcNow, Guid.NewGuid)
        {
        }

        /// <param name="utcNow">Wall-clock source; injectable so tests are deterministic.</param>
        /// <param name="newId">Identifier source; injectable so tests are deterministic.</param>
        public SessionRecorder(
            SessionSettings settings,
            ShooterIdentity shooter,
            RangeScenario scenario,
            Func<DateTime> utcNow,
            Func<Guid> newId)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Shooter = shooter ?? throw new ArgumentNullException(nameof(shooter));
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
            _newId = newId ?? throw new ArgumentNullException(nameof(newId));
            _clock = new SessionClock(settings.TimeLimitSeconds);
            _readOnlyShots = _shots.AsReadOnly();
            _stateMachine.StateChanged += OnStateMachineChanged;
        }

        /// <summary>Raised after every lifecycle transition with (previous, current).</summary>
        public event Action<SessionState, SessionState> StateChanged;

        public event Action<ShotRecord> ShotRecorded;

        /// <summary>Raised once per session, after the state has changed to <see cref="SessionState.Completed"/>.</summary>
        public event Action<SessionSnapshot> SessionCompleted;

        public SessionSettings Settings { get; }

        public ShooterIdentity Shooter { get; }

        public RangeScenario Scenario { get; }

        public SessionState State => _stateMachine.Current;

        /// <summary>Identifier of the current session; <see cref="Guid.Empty"/> while idle.</summary>
        public Guid SessionId { get; private set; }

        public double ElapsedSeconds => _clock.ElapsedSeconds;

        public double RemainingSeconds => _clock.RemainingSeconds;

        public IReadOnlyList<ShotRecord> Shots => _readOnlyShots;

        public int ShotCount => _shots.Count;

        public int ShotsRemaining => Settings.MaxShots - _shots.Count;

        public int TotalScore { get; private set; }

        public SessionEndReason EndReason { get; private set; }

        /// <summary>Most recent completed session; kept when a new session starts so it can still be reviewed.</summary>
        public SessionSnapshot LastCompletedSnapshot { get; private set; }

        /// <summary>True when restarting would discard progress, so the UI must ask for confirmation.</summary>
        public bool IsUnfinished => State == SessionState.Running || State == SessionState.Paused;

        public bool CanRecordShot => GetShotRejection() == ShotRejectionReason.None;

        /// <summary>Starts a new session. Allowed from Idle, or from Completed (the finished session stays available as a snapshot).</summary>
        public bool Start()
        {
            if (State == SessionState.Completed)
            {
                ClearSession();
            }

            if (!_stateMachine.CanFire(SessionTrigger.Start))
            {
                return false;
            }

            SessionId = _newId();
            _startedAtUtc = _utcNow();
            return _stateMachine.TryFire(SessionTrigger.Start);
        }

        public bool Pause() => _stateMachine.TryFire(SessionTrigger.Pause);

        public bool Resume() => _stateMachine.TryFire(SessionTrigger.Resume);

        /// <summary>Ends the session at the shooter's request and preserves its results.</summary>
        public bool End() => Complete(SessionEndReason.EndedByShooter);

        /// <summary>
        /// Discards the current session's shots and score and immediately starts a fresh session.
        /// Confirmation for unfinished sessions is the caller's responsibility (see <see cref="IsUnfinished"/>).
        /// </summary>
        public bool Restart()
        {
            ClearSession();
            return Start();
        }

        /// <summary>Advances the session clock while running and completes the session when time runs out.</summary>
        public void Tick(double deltaSeconds)
        {
            if (State != SessionState.Running)
            {
                return;
            }

            _clock.Advance(deltaSeconds);
            if (_clock.IsExpired)
            {
                Complete(SessionEndReason.TimeExpired);
            }
        }

        public ShotRejectionReason GetShotRejection()
        {
            switch (State)
            {
                case SessionState.Idle:
                    return ShotRejectionReason.SessionNotStarted;
                case SessionState.Paused:
                    return ShotRejectionReason.SessionPaused;
                case SessionState.Completed:
                    return ShotRejectionReason.SessionCompleted;
            }

            if (_shots.Count >= Settings.MaxShots)
            {
                return ShotRejectionReason.ShotLimitReached;
            }

            return _clock.IsExpired ? ShotRejectionReason.TimeExpired : ShotRejectionReason.None;
        }

        /// <param name="wasScoped">Whether the shooter was looking through the scope when firing.</param>
        public RecordShotResult TryRecordShot(MousePosition mousePosition, ShotOutcome outcome, bool wasScoped = false)
        {
            if (outcome == null)
            {
                throw new ArgumentNullException(nameof(outcome));
            }

            ShotRejectionReason rejection = GetShotRejection();
            if (rejection != ShotRejectionReason.None)
            {
                return RecordShotResult.Rejected(rejection);
            }

            var shot = new ShotRecord(
                _newId(),
                SessionId,
                _shots.Count + 1,
                _clock.ElapsedSeconds,
                _utcNow(),
                mousePosition,
                outcome,
                wasScoped);

            _shots.Add(shot);
            TotalScore += shot.Points;
            ShotRecorded?.Invoke(shot);

            if (_shots.Count >= Settings.MaxShots)
            {
                Complete(SessionEndReason.ShotLimitReached);
            }

            return RecordShotResult.Recorded(shot);
        }

        private bool Complete(SessionEndReason reason)
        {
            if (!_stateMachine.CanFire(SessionTrigger.Complete))
            {
                return false;
            }

            EndReason = reason;
            DateTime endedAtUtc = _utcNow();
            var snapshot = new SessionSnapshot(
                SessionId,
                Shooter,
                Scenario,
                Settings,
                _startedAtUtc,
                endedAtUtc < _startedAtUtc ? _startedAtUtc : endedAtUtc,
                _clock.ElapsedSeconds,
                reason,
                _shots);

            LastCompletedSnapshot = snapshot;
            _stateMachine.TryFire(SessionTrigger.Complete);
            SessionCompleted?.Invoke(snapshot);
            return true;
        }

        private void ClearSession()
        {
            _stateMachine.TryFire(SessionTrigger.Reset);
            _shots.Clear();
            _clock.Reset();
            TotalScore = 0;
            EndReason = SessionEndReason.None;
            SessionId = Guid.Empty;
        }

        private void OnStateMachineChanged(SessionState previous, SessionState current) =>
            StateChanged?.Invoke(previous, current);
    }
}
