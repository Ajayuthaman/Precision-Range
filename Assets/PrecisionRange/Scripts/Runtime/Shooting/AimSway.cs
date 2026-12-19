using System;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>Tuning for <see cref="AimSway"/>.</summary>
    [Serializable]
    public sealed class AimSwaySettings
    {
        [Tooltip("Largest drift of the aim from the hip, in degrees. 0.35° is about 6 cm at 10 m. Set 0 for perfectly steady aim.")]
        [SerializeField, Min(0f)] private float _hipDegrees = 0.35f;

        [Tooltip("Drift through the scope as a share of the hip drift; a shouldered rifle is steadier.")]
        [SerializeField, Range(0f, 1f)] private float _scopedFactor = 0.5f;

        [Tooltip("Drift while holding breath as a share of normal drift.")]
        [SerializeField, Range(0f, 1f)] private float _holdBreathFactor = 0.2f;

        [Tooltip("Breaths per second (one breath = one full figure-of-eight).")]
        [SerializeField, Min(0.01f)] private float _breathsPerSecond = 0.25f;

        [Tooltip("How long a breath can be held before it is released automatically.")]
        [SerializeField, Min(0.5f)] private float _holdBreathSeconds = 3.5f;

        [Tooltip("After running out of breath, how long the shooter needs to recover; sway is larger meanwhile.")]
        [SerializeField, Min(0f)] private float _recoverySeconds = 3.5f;

        [Tooltip("Sway multiplier while recovering from a held breath.")]
        [SerializeField, Min(1f)] private float _recoveryFactor = 1.8f;

        public float HipDegrees => _hipDegrees;

        public float ScopedFactor => _scopedFactor;

        public float HoldBreathFactor => _holdBreathFactor;

        public float BreathsPerSecond => _breathsPerSecond;

        public float HoldBreathSeconds => _holdBreathSeconds;

        public float RecoverySeconds => _recoverySeconds;

        public float RecoveryFactor => _recoveryFactor;
    }

    /// <summary>
    /// Breathing sway of the point of aim. The drift moves the real aim — crosshair, scope reticle, rifle and the
    /// shot all follow it — so steadying the shot (shouldering the rifle, holding breath) matters, as on a real range.
    /// The motion is a slow figure-of-eight, which is how a sight picture moves with breathing.
    /// </summary>
    public sealed class AimSway
    {
        private readonly AimSwaySettings _settings;
        private float _time;
        private float _breathHeldSeconds;
        private float _recoveryRemaining;
        private float _currentFactor = 1f;

        public AimSway(AimSwaySettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public bool IsHoldingBreath { get; private set; }

        public bool IsRecovering => _recoveryRemaining > 0f;

        /// <summary>Breath left to hold, 1 = full lungs, 0 = must breathe.</summary>
        public float BreathRemaining => 1f - Mathf.Clamp01(_breathHeldSeconds / _settings.HoldBreathSeconds);

        /// <summary>Advances the sway and returns the aim offset in degrees (x = pitch up, y = yaw right).</summary>
        public Vector2 Update(float deltaTime, bool scoped, bool holdBreathRequested)
        {
            _time += deltaTime;
            float targetFactor = UpdateBreath(deltaTime, holdBreathRequested);

            // Ease between breathing states so holding or releasing a breath doesn't jerk the sight.
            _currentFactor = Mathf.Lerp(_currentFactor, targetFactor, 1f - Mathf.Exp(-5f * deltaTime));

            float amplitude = _settings.HipDegrees * (scoped ? _settings.ScopedFactor : 1f) * _currentFactor;
            float phase = _time * _settings.BreathsPerSecond * Mathf.PI * 2f;

            // Vertical follows the breath; horizontal runs at half the rate, tracing a figure-of-eight.
            return new Vector2(Mathf.Sin(phase), Mathf.Sin((phase * 0.5f) + 1.3f) * 0.7f) * amplitude;
        }

        private float UpdateBreath(float deltaTime, bool holdBreathRequested)
        {
            if (_recoveryRemaining > 0f)
            {
                _recoveryRemaining -= deltaTime;
                IsHoldingBreath = false;
                if (_recoveryRemaining <= 0f)
                {
                    _breathHeldSeconds = 0f;
                }

                return _settings.RecoveryFactor;
            }

            if (holdBreathRequested && _breathHeldSeconds < _settings.HoldBreathSeconds)
            {
                IsHoldingBreath = true;
                _breathHeldSeconds += deltaTime;
                if (_breathHeldSeconds >= _settings.HoldBreathSeconds)
                {
                    // Out of breath: the breath is released and the shooter has to recover before holding again.
                    IsHoldingBreath = false;
                    _recoveryRemaining = _settings.RecoverySeconds;
                    return _settings.RecoveryFactor;
                }

                return _settings.HoldBreathFactor;
            }

            // Breathing normally refills the lungs at the same pace they were emptied.
            IsHoldingBreath = false;
            _breathHeldSeconds = Mathf.Max(0f, _breathHeldSeconds - deltaTime);
            return 1f;
        }
    }
}
