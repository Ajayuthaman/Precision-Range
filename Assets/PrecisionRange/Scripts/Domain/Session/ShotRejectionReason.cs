namespace PrecisionRange.Domain.Session
{
    public enum ShotRejectionReason
    {
        None,
        SessionNotStarted,
        SessionPaused,
        SessionCompleted,
        ShotLimitReached,
        TimeExpired,
    }
}
