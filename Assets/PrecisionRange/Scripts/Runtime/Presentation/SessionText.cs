using System.Globalization;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Presentation
{
    /// <summary>All user-facing wording for session status, kept in one place so views, reports and tests share it.</summary>
    public static class SessionText
    {
        public static string StatusLabel(SessionState state)
        {
            switch (state)
            {
                case SessionState.Running:
                    return "RUNNING";
                case SessionState.Paused:
                    return "PAUSED";
                case SessionState.Completed:
                    return "COMPLETE";
                default:
                    return "READY";
            }
        }

        public static string StateMessage(SessionState state)
        {
            switch (state)
            {
                case SessionState.Running:
                    return "Session running. Click the target to fire.";
                case SessionState.Paused:
                    return "Paused. Shots are not recorded until you resume.";
                case SessionState.Completed:
                    return "Session complete.";
                default:
                    return "Press Start to begin a session.";
            }
        }

        public static string Rejection(ShotRejectionReason reason)
        {
            switch (reason)
            {
                case ShotRejectionReason.SessionNotStarted:
                    return "Press Start before firing.";
                case ShotRejectionReason.SessionPaused:
                    return "Session is paused. Resume to fire.";
                case ShotRejectionReason.SessionCompleted:
                    return "Session is complete. Start a new session to fire again.";
                case ShotRejectionReason.ShotLimitReached:
                    return "Shot limit reached.";
                case ShotRejectionReason.TimeExpired:
                    return "Time is up.";
                default:
                    return string.Empty;
            }
        }

        public static string EndReason(SessionEndReason reason)
        {
            switch (reason)
            {
                case SessionEndReason.EndedByShooter:
                    return "ended by shooter";
                case SessionEndReason.TimeExpired:
                    return "time limit reached";
                case SessionEndReason.ShotLimitReached:
                    return "shot limit reached";
                default:
                    return "not finished";
            }
        }

        public static string DescribeShot(ShotRecord shot)
        {
            return shot.IsHit
                ? string.Format(CultureInfo.InvariantCulture, "Shot {0}: ring {1}, {2} pts at {3:0.0} s", shot.ShotNumber, shot.ZoneNumber, shot.Points, shot.ElapsedSeconds)
                : string.Format(CultureInfo.InvariantCulture, "Shot {0}: miss, 0 pts at {1:0.0} s", shot.ShotNumber, shot.ElapsedSeconds);
        }

        public static string Completion(SessionSnapshot snapshot)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Session complete ({0}). {1} points from {2} {3}.",
                EndReason(snapshot.EndReason),
                snapshot.TotalScore,
                snapshot.ShotCount,
                snapshot.ShotCount == 1 ? "shot" : "shots");
        }

        public static string RestartWarning(int shotCount, int score)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "This discards {0} recorded {1} and the current score of {2}. It cannot be undone.",
                shotCount,
                shotCount == 1 ? "shot" : "shots",
                score);
        }
    }
}
