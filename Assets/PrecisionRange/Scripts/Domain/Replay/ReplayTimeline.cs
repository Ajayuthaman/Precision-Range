using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Replay
{
    /// <summary>
    /// Plays a completed session back on its own clock. Shots are released in their recorded order at their
    /// recorded session times, scaled by the playback speed. The timeline only reads the snapshot, which is
    /// immutable, so a replay can be watched any number of times without changing the stored results.
    /// </summary>
    public sealed class ReplayTimeline
    {
        public const double MinimumSpeed = 0.1d;
        public const double MaximumSpeed = 16d;

        // Seeking to a shot lands slightly before it, so the shot is seen being fired rather than already landed.
        private const double SeekLeadSeconds = 0.4d;

        private readonly IReadOnlyList<ShotRecord> _shots;
        private double _speed = 1d;

        public ReplayTimeline(SessionSnapshot snapshot)
        {
            Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            _shots = snapshot.Shots;

            // Long enough to include the whole session and the flight of the last shot.
            double end = snapshot.ActiveDurationSeconds;
            foreach (ShotRecord shot in _shots)
            {
                end = Math.Max(end, shot.ElapsedSeconds + shot.Outcome.FlightTimeSeconds);
            }

            DurationSeconds = end;
        }

        public SessionSnapshot Snapshot { get; }

        /// <summary>Length of the replay in session seconds.</summary>
        public double DurationSeconds { get; }

        /// <summary>Current position in session seconds.</summary>
        public double PositionSeconds { get; private set; }

        public bool IsPlaying { get; private set; }

        public bool IsFinished => PositionSeconds >= DurationSeconds;

        /// <summary>Number of shots already released; also the index of the next shot to fire.</summary>
        public int FiredCount { get; private set; }

        /// <summary>The next shot to be fired, or null when all have been fired.</summary>
        public ShotRecord NextShot => FiredCount < _shots.Count ? _shots[FiredCount] : null;

        /// <summary>Session seconds per real second.</summary>
        public double Speed
        {
            get => _speed;
            set
            {
                if (double.IsNaN(value) || value < MinimumSpeed || value > MaximumSpeed)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), $"Replay speed must be between {MinimumSpeed} and {MaximumSpeed}.");
                }

                _speed = value;
            }
        }

        /// <summary>Starts or continues playback; playing a finished replay starts it again from the beginning.</summary>
        public void Play()
        {
            if (IsFinished)
            {
                Restart();
            }

            IsPlaying = true;
        }

        public void Pause() => IsPlaying = false;

        /// <summary>Back to the start, paused state unchanged. No shots are fired yet.</summary>
        public void Restart()
        {
            PositionSeconds = 0d;
            FiredCount = 0;
        }

        /// <summary>
        /// Advances by real time while playing and adds every shot whose recorded time has been reached to
        /// <paramref name="fired"/>, in firing order. The list is cleared first and is reused to avoid allocations.
        /// </summary>
        public void Advance(double realDeltaSeconds, List<ShotRecord> fired)
        {
            if (fired == null)
            {
                throw new ArgumentNullException(nameof(fired));
            }

            fired.Clear();
            if (!IsPlaying || realDeltaSeconds <= 0d)
            {
                return;
            }

            PositionSeconds = Math.Min(DurationSeconds, PositionSeconds + (realDeltaSeconds * _speed));
            ReleaseShotsUpTo(PositionSeconds, fired);

            if (IsFinished)
            {
                IsPlaying = false;
            }
        }

        /// <summary>
        /// Jumps to a position. Shots recorded at or before it are reported in <paramref name="alreadyFired"/>
        /// so the caller can show them in their finished state.
        /// </summary>
        public void Seek(double positionSeconds, List<ShotRecord> alreadyFired)
        {
            if (alreadyFired == null)
            {
                throw new ArgumentNullException(nameof(alreadyFired));
            }

            alreadyFired.Clear();
            PositionSeconds = Math.Max(0d, Math.Min(DurationSeconds, positionSeconds));
            FiredCount = 0;
            ReleaseShotsUpTo(PositionSeconds, alreadyFired);
        }

        /// <summary>Jumps to just before the given shot, so it is the next one fired.</summary>
        public void SeekToShot(int shotNumber, List<ShotRecord> alreadyFired)
        {
            if (shotNumber < 1 || shotNumber > _shots.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(shotNumber), $"Shot {shotNumber} does not exist in this session.");
            }

            if (alreadyFired == null)
            {
                throw new ArgumentNullException(nameof(alreadyFired));
            }

            ShotRecord shot = _shots[shotNumber - 1];
            double previousTime = shotNumber > 1 ? _shots[shotNumber - 2].ElapsedSeconds : 0d;

            // A short lead before the shot, but never before the previous one.
            double latest = Math.Max(previousTime, shot.ElapsedSeconds - 1e-6);
            double target = Math.Max(previousTime, Math.Min(latest, shot.ElapsedSeconds - SeekLeadSeconds));

            // Earlier shots are released by count rather than by time, so shots recorded at the same instant
            // still leave the chosen shot as the next one.
            alreadyFired.Clear();
            PositionSeconds = Math.Max(0d, Math.Min(DurationSeconds, target));
            FiredCount = 0;
            while (FiredCount < shotNumber - 1)
            {
                alreadyFired.Add(_shots[FiredCount]);
                FiredCount++;
            }
        }

        private void ReleaseShotsUpTo(double position, List<ShotRecord> released)
        {
            while (FiredCount < _shots.Count && _shots[FiredCount].ElapsedSeconds <= position)
            {
                released.Add(_shots[FiredCount]);
                FiredCount++;
            }
        }
    }
}
