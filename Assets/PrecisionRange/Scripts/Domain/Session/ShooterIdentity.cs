using System;

namespace PrecisionRange.Domain.Session
{
    /// <summary>Placeholder shooter identity. The assessment requires no registration flow.</summary>
    public sealed class ShooterIdentity
    {
        public ShooterIdentity(string shooterId, string displayName)
        {
            if (string.IsNullOrWhiteSpace(shooterId))
            {
                throw new ArgumentException("Shooter id is required.", nameof(shooterId));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("Display name is required.", nameof(displayName));
            }

            ShooterId = shooterId.Trim();
            DisplayName = displayName.Trim();
        }

        public string ShooterId { get; }

        public string DisplayName { get; }

        public static ShooterIdentity CreatePlaceholder() => new ShooterIdentity("SHOOTER-001", "Shooter 01");
    }
}
