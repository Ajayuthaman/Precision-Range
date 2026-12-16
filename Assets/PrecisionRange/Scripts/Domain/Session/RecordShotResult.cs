using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Session
{
    public readonly struct RecordShotResult
    {
        private RecordShotResult(ShotRecord shot, ShotRejectionReason rejection)
        {
            Shot = shot;
            Rejection = rejection;
        }

        /// <summary>The recorded shot; null when rejected.</summary>
        public ShotRecord Shot { get; }

        public ShotRejectionReason Rejection { get; }

        public bool IsRecorded => Shot != null;

        public static RecordShotResult Recorded(ShotRecord shot) => new RecordShotResult(shot, ShotRejectionReason.None);

        public static RecordShotResult Rejected(ShotRejectionReason reason) => new RecordShotResult(null, reason);
    }
}
