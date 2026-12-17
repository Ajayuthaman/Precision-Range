using System;
using System.Linq;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Editable configuration for the shooter, session limits, scoring zones and ammunition.
    /// Domain objects are created from it once at start-up; invalid values are rejected by their constructors.
    /// </summary>
    [CreateAssetMenu(menuName = "Precision Range/Range Configuration", fileName = "RangeConfiguration")]
    public sealed class RangeConfiguration : ScriptableObject
    {
        [Header("Placeholder shooter")]
        [SerializeField] private string _shooterId = "SHOOTER-001";
        [SerializeField] private string _shooterName = "Shooter 01";

        [Header("Session")]
        [SerializeField] private string _scenarioName = "10 m Precision Target";
        [SerializeField, Min(1f)] private float _timeLimitSeconds = 60f;
        [SerializeField, Min(1)] private int _maxShots = 10;

        [Header("Scoring zones, centre outwards (radius in metres)")]
        [SerializeField] private ZoneDefinition[] _zones = CreateDefaultZones();

        [Header("Ballistics")]
        [SerializeField, Min(1f)] private float _muzzleVelocity = 330f;
        [SerializeField, Min(0f)] private float _gravity = 9.81f;
        [SerializeField, Min(0f)] private float _dragCoefficient = 0.0019f;
        [SerializeField, Min(0.0001f)] private float _timeStepSeconds = 0.0005f;
        [SerializeField, Min(0.1f)] private float _maxFlightTimeSeconds = 2f;
        [SerializeField, Range(2, 200)] private int _trajectorySamples = 24;

        [Header("Aim sway (breathing). Hold Shift in play to hold breath.")]
        [SerializeField] private AimSwaySettings _aimSway = new AimSwaySettings();

        [Header("Range surroundings (measured from the target face)")]
        [Tooltip("Size of the board the target is printed on. Shots that land on it stop there.")]
        [SerializeField] private Vector2 _boardSize = new Vector2(1.2f, 1.2f);
        [Tooltip("Distance from the target face to the backstop; shots that miss the board stop on it.")]
        [SerializeField, Min(0.01f)] private float _backstopDistance = 1.35f;
        [Tooltip("Distance from the target centre line to each side wall.")]
        [SerializeField, Min(0.1f)] private float _wallHalfSpacing = 2.9f;
        [Tooltip("Height of the target centre above the floor.")]
        [SerializeField, Min(0.1f)] private float _targetCentreHeight = 1.5f;

        public AimSwaySettings AimSway => _aimSway ?? (_aimSway = new AimSwaySettings());

        public SessionSettings CreateSessionSettings() => new SessionSettings(_timeLimitSeconds, _maxShots);

        public ShooterIdentity CreateShooter() => new ShooterIdentity(_shooterId, _shooterName);

        public ScoringRules CreateScoringRules() =>
            new ScoringRules((_zones ?? Array.Empty<ZoneDefinition>()).Select(zone => new ScoringZone(zone.OuterRadius, zone.Points)));

        public BallisticSettings CreateBallisticSettings() => new BallisticSettings(
            _muzzleVelocity,
            _gravity,
            _dragCoefficient,
            _timeStepSeconds,
            _maxFlightTimeSeconds,
            _trajectorySamples);

        public RangeEnclosure CreateEnclosure() =>
            new RangeEnclosure(_boardSize.x * 0.5d, _boardSize.y * 0.5d, _backstopDistance, _wallHalfSpacing, _targetCentreHeight);

        /// <param name="targetDistanceMetres">Measured in the scene, so the scenario always matches what is rendered.</param>
        public RangeScenario CreateScenario(double targetDistanceMetres) =>
            new RangeScenario(_scenarioName, targetDistanceMetres, CreateScoringRules(), CreateBallisticSettings());

        private static ZoneDefinition[] CreateDefaultZones() => new[]
        {
            new ZoneDefinition(0.10f, 10),
            new ZoneDefinition(0.20f, 8),
            new ZoneDefinition(0.30f, 6),
            new ZoneDefinition(0.40f, 4),
            new ZoneDefinition(0.50f, 2),
        };

        [Serializable]
        public struct ZoneDefinition
        {
            [SerializeField] private float _outerRadius;
            [SerializeField] private int _points;

            public ZoneDefinition(float outerRadius, int points)
            {
                _outerRadius = outerRadius;
                _points = points;
            }

            public float OuterRadius => _outerRadius;

            public int Points => _points;
        }
    }
}
