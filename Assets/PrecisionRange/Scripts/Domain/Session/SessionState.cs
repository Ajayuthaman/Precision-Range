namespace PrecisionRange.Domain.Session
{
    public enum SessionState
    {
        /// <summary>Ready to start; no session data.</summary>
        Idle,

        /// <summary>Timer running and shots are accepted.</summary>
        Running,

        /// <summary>Timer stopped; shots are rejected; recorded data kept.</summary>
        Paused,

        /// <summary>Finished; results are frozen in a snapshot.</summary>
        Completed,
    }
}
