using System.Collections.Generic;
using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>
    /// First-person bolt-action rifle with procedural handling: it tracks the aim point with a little inertia,
    /// sways with mouse movement, kicks back on a spring when fired, cycles its bolt and ejects the spent case,
    /// and comes up to the eye when the scope is raised. Breathing is not animated here: it moves the aim point
    /// itself (see <see cref="AimSway"/>), and the rifle follows the aim, so rifle, crosshair and shot stay together.
    /// Everything here is presentation. A shot's path is resolved from the muzzle position and aim point by
    /// the domain, so none of this motion can change where a bullet lands.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RifleView : MonoBehaviour
    {
        private enum BoltPhase
        {
            Ready,
            Settling,
            Lifting,
            Opening,
            Closing,
            Lowering,
        }

        [Header("Parts")]
        [SerializeField] private GameObject _model;
        [SerializeField] private Transform _muzzle;
        [Tooltip("Turns to lift the bolt handle.")]
        [SerializeField] private Transform _bolt;
        [Tooltip("Slides back and forward. Leave empty if the bolt handle also slides.")]
        [SerializeField] private Transform _boltSlide;
        [SerializeField] private Transform _ejectionPort;
        [SerializeField] private GameObject _muzzleFlash;
        [SerializeField] private Light _flashLight;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private Material _shellMaterial;

        [Header("Holding")]
        [Tooltip("Rifle position relative to the eye when looking through the scope (scope eyepiece just in front of the eye).")]
        [SerializeField] private Vector3 _aimDownSightsPosition = new Vector3(0f, -0.064f, 0.16f);
        [Tooltip("How quickly the rifle follows the aim point. Lower values feel heavier.")]
        [SerializeField, Min(1f)] private float _aimSharpness = 12f;
        [Tooltip("Degrees of sway per degree-per-second of mouse movement.")]
        [SerializeField, Min(0f)] private float _movementSway = 0.02f;
        [SerializeField, Min(0f)] private float _maxSwayDegrees = 4f;

        [Header("Recoil")]
        [Tooltip("Initial velocity of the rifle when fired, in metres per second (x right, y up, z forward).")]
        [SerializeField] private Vector3 _recoilVelocity = new Vector3(0f, 0.12f, -0.8f);
        [Tooltip("Muzzle rise speed in degrees per second.")]
        [SerializeField, Min(0f)] private float _recoilRise = 120f;
        [SerializeField, Min(0f)] private float _recoilYawJitter = 20f;
        [SerializeField, Min(0f)] private float _recoilRollJitter = 40f;
        [SerializeField, Min(1f)] private float _springStiffness = 170f;
        [SerializeField, Min(0f)] private float _springDamping = 15f;

        [Header("Bolt cycle")]
        [SerializeField, Min(0f)] private float _boltDelaySeconds = 0.16f;
        [SerializeField, Min(0.01f)] private float _boltLiftSeconds = 0.07f;
        [SerializeField, Min(0.01f)] private float _boltTravelSeconds = 0.09f;
        [Tooltip("Negative turns the handle the other way.")]
        [SerializeField, Range(-90f, 90f)] private float _boltLiftDegrees = 65f;
        [SerializeField, Min(0f)] private float _boltTravelMetres = 0.06f;

        [Header("Effects")]
        [SerializeField, Min(0.01f)] private float _flashSeconds = 0.05f;
        [SerializeField, Range(0f, 1f)] private float _gunshotVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float _boltVolume = 0.35f;
        [SerializeField, Min(0.1f)] private float _shellLifetimeSeconds = 1.2f;

        [Header("Lowered (between sessions)")]
        [SerializeField] private Vector3 _loweredOffset = new Vector3(0.03f, -0.07f, -0.05f);
        [SerializeField] private Vector3 _loweredAngles = new Vector3(28f, -14f, 10f);
        [SerializeField, Min(0.1f)] private float _lowerSharpness = 6f;

        [Header("Sound Overrides")]
        [SerializeField] private AudioClip _gunshotClip;
        [Tooltip("Played when the bolt opens. A clip with the whole open-and-close cycle can go here; leave Bolt Close Clip empty or set to the same clip.")]
        [SerializeField] private AudioClip _boltOpenClip;
        [SerializeField] private AudioClip _boltCloseClip;

        private readonly List<Shell> _shells = new List<Shell>();
        private Transform _shellContainer;

        private Vector3 _hipPosition;
        private Vector3 _muzzleLocalPosition;
        private Vector3 _boltRestPosition;
        private Quaternion _boltRestRotation;
        private Vector3 _boltLiftAxis;
        private Vector3 _boltTravelOffset;
        private float _aimDownSightsBlend;
        private bool _lowered;
        private float _loweredBlend;

        private Vector3 _aimPoint;
        private bool _hasAimPoint;
        private Quaternion _aimRotation;
        private Quaternion _previousTargetRotation;

        private SpringVector3 _recoilPosition;
        private SpringVector3 _recoilRotation;
        private SpringVector3 _sway;

        private BoltPhase _boltPhase = BoltPhase.Ready;
        private float _boltPhaseTime;
        private float _flashRemaining;

        private AudioClip _gunshot;
        private AudioClip _boltOpen;
        private AudioClip _boltClose;

        // A recorded close clip starts with the bolt going forward; the generated one is just the final click.
        private bool _closeClipStartsWithStroke;

        public Transform Muzzle => _muzzle;

        /// <summary>
        /// Where the muzzle sits when the rifle is settled on <paramref name="aimPoint"/>, without recoil or sway.
        /// Replay uses it to start each path at the barrel for any recorded shot, whether or not it has just been fired.
        /// </summary>
        /// <param name="eyePosition">Position of the shooter's eye (the rifle's parent).</param>
        /// <param name="eyeRotation">Rotation of the eye at the time of the shot.</param>
        /// <param name="aimDownSightsBlend">0 = held at the hip, 1 = scope at the eye.</param>
        public Vector3 SettledMuzzlePosition(Vector3 aimPoint, Vector3 eyePosition, Quaternion eyeRotation, float aimDownSightsBlend)
        {
            Vector3 holdPosition = Vector3.Lerp(_hipPosition, _aimDownSightsPosition, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(aimDownSightsBlend)));
            Vector3 pivot = eyePosition + (eyeRotation * holdPosition);
            Vector3 toAim = aimPoint - pivot;
            Quaternion rotation = toAim.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toAim, eyeRotation * Vector3.up) : eyeRotation;
            return pivot + (rotation * _muzzleLocalPosition);
        }

        /// <summary>False while the bolt is being worked; a bolt-action rifle can't fire again until a round is chambered.</summary>
        public bool IsReady => _boltPhase == BoltPhase.Ready;

        public void AimAt(Vector3 worldPoint)
        {
            _aimPoint = worldPoint;
            _hasAimPoint = true;
        }

        /// <param name="blend">0 = held at the hip, 1 = scope at the eye.</param>
        public void SetAimDownSights(float blend)
        {
            _aimDownSightsBlend = Mathf.Clamp01(blend);
        }

        /// <summary>Lowers the rifle to a relaxed carry when no session is running, and raises it again.</summary>
        public void SetLowered(bool lowered) => _lowered = lowered;

        public void SetModelVisible(bool visible)
        {
            if (_model.activeSelf != visible)
            {
                _model.SetActive(visible);
            }
        }

        public void PlayShot()
        {
            _recoilPosition.AddImpulse(_recoilVelocity);
            _recoilRotation.AddImpulse(new Vector3(
                -_recoilRise,
                Random.Range(-_recoilYawJitter, _recoilYawJitter),
                Random.Range(-_recoilRollJitter, _recoilRollJitter)));

            _flashRemaining = _flashSeconds;

            // Through the scope the flash would sit right in front of the lens, so only the light is shown.
            _muzzleFlash.SetActive(_model.activeSelf);
            _muzzleFlash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            _flashLight.enabled = true;
            _audioSource.PlayOneShot(_gunshot, _gunshotVolume);

            EnterBoltPhase(BoltPhase.Settling);
        }

        private void Awake()
        {
            _hipPosition = transform.localPosition;
            _muzzleLocalPosition = transform.InverseTransformPoint(_muzzle.position);
            _aimRotation = transform.rotation;
            _previousTargetRotation = _aimRotation;
            // The bolt turns about the barrel and slides straight back, measured in the rifle's own axes, so
            // models whose bones point in other directions or are scaled still move correctly.
            Transform slide = _boltSlide != null ? _boltSlide : _bolt;
            _boltRestPosition = slide.localPosition;
            _boltRestRotation = _bolt.localRotation;
            _boltLiftAxis = Quaternion.Inverse(_bolt.rotation) * transform.forward;
            _boltTravelOffset = slide.parent != null
                ? slide.parent.InverseTransformVector(-transform.forward * _boltTravelMetres)
                : -transform.forward * _boltTravelMetres;

            _gunshot = _gunshotClip != null ? _gunshotClip : GunshotSound.Create();
            _boltOpen = _boltOpenClip != null ? _boltOpenClip : BoltSound.CreateOpen();
            // One clip covering the whole cycle plays once, at the opening.
            bool singleCycleClip = _boltOpenClip != null && (_boltCloseClip == null || _boltCloseClip == _boltOpenClip);
            _boltClose = singleCycleClip ? null : _boltCloseClip != null ? _boltCloseClip : BoltSound.CreateClose();
            _closeClipStartsWithStroke = _boltCloseClip != null;

            // Ejected cases fly in world space, so they must not be children of the moving rifle.
            _shellContainer = new GameObject("Ejected Cases").transform;

            _muzzleFlash.SetActive(false);
            _flashLight.enabled = false;
        }

        private void OnDestroy()
        {
            DestroyIfGenerated(_gunshot, _gunshotClip);
            DestroyIfGenerated(_boltOpen, _boltOpenClip);
            DestroyIfGenerated(_boltClose, _boltCloseClip);
            if (_shellContainer != null)
            {
                Destroy(_shellContainer.gameObject);
            }
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            UpdateAim(deltaTime);
            UpdateHandling(deltaTime);
            UpdateBolt(deltaTime);
            UpdateShells(deltaTime);
            UpdateFlash(deltaTime);
        }

        private void UpdateAim(float deltaTime)
        {
            if (!_hasAimPoint || deltaTime <= 0f)
            {
                return;
            }

            Vector3 toAim = _aimPoint - transform.position;
            if (toAim.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 up = transform.parent != null ? transform.parent.up : Vector3.up;
            Quaternion target = Quaternion.LookRotation(toAim, up);

            // Fast mouse movement makes the rifle lag and roll against the turn, then settle on the spring.
            Vector3 turn = WrapAngles((Quaternion.Inverse(_previousTargetRotation) * target).eulerAngles) / deltaTime;
            _previousTargetRotation = target;
            Vector3 swayTarget = Vector3.ClampMagnitude(new Vector3(-turn.x, -turn.y, turn.y * 0.6f) * _movementSway, _maxSwayDegrees);
            _sway.Step(swayTarget, _springStiffness * 0.5f, _springDamping * 0.7f, deltaTime);

            _aimRotation = Quaternion.Slerp(_aimRotation, target, 1f - Mathf.Exp(-_aimSharpness * deltaTime));
        }

        private void UpdateHandling(float deltaTime)
        {
            _recoilPosition.Step(Vector3.zero, _springStiffness, _springDamping, deltaTime);
            _recoilRotation.Step(Vector3.zero, _springStiffness, _springDamping, deltaTime);

            _loweredBlend = Mathf.Lerp(_loweredBlend, _lowered ? 1f : 0f, 1f - Mathf.Exp(-_lowerSharpness * deltaTime));
            float lowered = Mathf.SmoothStep(0f, 1f, _loweredBlend);

            Vector3 holdPosition = Vector3.Lerp(_hipPosition, _aimDownSightsPosition, Mathf.SmoothStep(0f, 1f, _aimDownSightsBlend));
            Quaternion offsetRotation = Quaternion.Euler(_recoilRotation.Value + _sway.Value);
            Quaternion aimed = _aimRotation * offsetRotation;
            Quaternion carried = aimed * Quaternion.Euler(_loweredAngles);
            transform.rotation = Quaternion.Slerp(aimed, carried, lowered);

            // The recoil offset is expressed along the rifle's own axes (back = towards the shoulder).
            Vector3 localOffset = transform.localRotation * _recoilPosition.Value;
            transform.localPosition = holdPosition + localOffset + (_loweredOffset * lowered);
        }

        private void UpdateBolt(float deltaTime)
        {
            if (_boltPhase == BoltPhase.Ready)
            {
                return;
            }

            _boltPhaseTime += deltaTime;
            switch (_boltPhase)
            {
                case BoltPhase.Settling:
                    if (_boltPhaseTime >= _boltDelaySeconds)
                    {
                        _audioSource.PlayOneShot(_boltOpen, _boltVolume);
                        EnterBoltPhase(BoltPhase.Lifting);
                    }

                    break;

                case BoltPhase.Lifting:
                    PoseBolt(Progress(_boltLiftSeconds), 0f);
                    if (_boltPhaseTime >= _boltLiftSeconds)
                    {
                        EnterBoltPhase(BoltPhase.Opening);
                    }

                    break;

                case BoltPhase.Opening:
                    PoseBolt(1f, Progress(_boltTravelSeconds));
                    if (_boltPhaseTime >= _boltTravelSeconds)
                    {
                        EjectCase();
                        EnterBoltPhase(BoltPhase.Closing);
                        if (_boltClose != null && _closeClipStartsWithStroke)
                        {
                            _audioSource.PlayOneShot(_boltClose, _boltVolume);
                        }
                    }

                    break;

                case BoltPhase.Closing:
                    PoseBolt(1f, 1f - Progress(_boltTravelSeconds));
                    if (_boltPhaseTime >= _boltTravelSeconds)
                    {
                        EnterBoltPhase(BoltPhase.Lowering);
                    }

                    break;

                case BoltPhase.Lowering:
                    PoseBolt(1f - Progress(_boltLiftSeconds), 0f);
                    if (_boltPhaseTime >= _boltLiftSeconds)
                    {
                        if (_boltClose != null && !_closeClipStartsWithStroke)
                        {
                            _audioSource.PlayOneShot(_boltClose, _boltVolume);
                        }

                        PoseBolt(0f, 0f);
                        EnterBoltPhase(BoltPhase.Ready);
                    }

                    break;
            }
        }

        private float Progress(float phaseDuration) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_boltPhaseTime / phaseDuration));

        private void EnterBoltPhase(BoltPhase phase)
        {
            _boltPhase = phase;
            _boltPhaseTime = 0f;
        }

        /// <param name="lift">0 = handle down, 1 = handle up.</param>
        /// <param name="travel">0 = bolt closed, 1 = bolt fully back.</param>
        private void PoseBolt(float lift, float travel)
        {
            // Rotating about the barrel swings the handle (on the right side) upwards.
            _bolt.localRotation = _boltRestRotation * Quaternion.AngleAxis(lift * _boltLiftDegrees, _boltLiftAxis);
            Transform slide = _boltSlide != null ? _boltSlide : _bolt;
            slide.localPosition = _boltRestPosition + (_boltTravelOffset * travel);
        }

        private void EjectCase()
        {
            Shell shell = null;
            foreach (Shell candidate in _shells)
            {
                if (!candidate.Transform.gameObject.activeSelf)
                {
                    shell = candidate;
                    break;
                }
            }

            if (shell == null)
            {
                shell = CreateShell();
                _shells.Add(shell);
            }

            Transform port = _ejectionPort;
            shell.Transform.SetPositionAndRotation(port.position, port.rotation * Quaternion.Euler(0f, 90f, 0f));
            shell.Velocity = (port.right * Random.Range(1.2f, 1.6f)) + (port.up * Random.Range(0.8f, 1.2f)) - (port.forward * 0.3f);
            shell.Spin = new Vector3(Random.Range(-900f, 900f), Random.Range(-300f, 300f), Random.Range(-900f, 900f));
            shell.Age = 0f;
            shell.Transform.gameObject.SetActive(true);
        }

        private Shell CreateShell()
        {
            GameObject shellObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shellObject.name = "Case";
            Destroy(shellObject.GetComponent<Collider>());
            shellObject.transform.SetParent(_shellContainer, false);

            // A .22 case is about 5.7 mm across and 15 mm long; the cylinder primitive is 1 wide and 2 tall.
            shellObject.transform.localScale = new Vector3(0.0057f, 0.0075f, 0.0057f);
            var meshRenderer = shellObject.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = _shellMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shellObject.SetActive(false);
            return new Shell(shellObject.transform);
        }

        private void UpdateShells(float deltaTime)
        {
            foreach (Shell shell in _shells)
            {
                if (!shell.Transform.gameObject.activeSelf)
                {
                    continue;
                }

                shell.Age += deltaTime;
                if (shell.Age >= _shellLifetimeSeconds)
                {
                    shell.Transform.gameObject.SetActive(false);
                    continue;
                }

                shell.Velocity += Physics.gravity * deltaTime;
                shell.Transform.position += shell.Velocity * deltaTime;
                shell.Transform.rotation *= Quaternion.Euler(shell.Spin * deltaTime);
            }
        }

        private void UpdateFlash(float deltaTime)
        {
            if (_flashRemaining <= 0f)
            {
                return;
            }

            _flashRemaining -= deltaTime;
            if (_flashRemaining <= 0f)
            {
                _muzzleFlash.SetActive(false);
                _flashLight.enabled = false;
            }
        }

        private static Vector3 WrapAngles(Vector3 angles) =>
            new Vector3(Mathf.DeltaAngle(0f, angles.x), Mathf.DeltaAngle(0f, angles.y), Mathf.DeltaAngle(0f, angles.z));

        private static void DestroyIfGenerated(AudioClip clip, AudioClip assigned)
        {
            if (clip != null && clip != assigned)
            {
                Destroy(clip);
            }
        }

        private sealed class Shell
        {
            public Shell(Transform transform)
            {
                Transform = transform;
            }

            public Transform Transform { get; }

            public Vector3 Velocity { get; set; }

            public Vector3 Spin { get; set; }

            public float Age { get; set; }
        }
    }
}
