using System;
using System.IO;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Persistence;
using PrecisionRange.Presentation;
using PrecisionRange.Shooting;
using PrecisionRange.Targets;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Composition root of the range scene. Creates the domain objects from the configuration, hands them the
    /// scene references assigned in the Inspector, and drives the controller once per frame.
    /// No other script looks anything up in the scene; every dependency is passed in from here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RangeBootstrap : MonoBehaviour
    {
        [SerializeField] private RangeConfiguration _configuration;

        [Header("Shooter")]
        [SerializeField] private CameraRig _cameraRig;
        [SerializeField] private RifleView _rifle;

        [Header("Range")]
        [SerializeField] private CircleTargetView _target;
        [SerializeField] private TrajectoryView _trajectories;
        [SerializeField] private ImpactMarkerView _impactMarkers;

        [Header("Interface")]
        [SerializeField] private SessionHudView _hud;
        [SerializeField] private CrosshairView _crosshair;
        [SerializeField] private ScopeOverlayView _scopeOverlay;
        [SerializeField] private ConfirmDialogView _confirmDialog;

        [Header("Review")]
        [SerializeField] private ResultsView _results;
        [SerializeField] private HistoryView _history;

        [Header("Replay")]
        [SerializeField] private ReplayView _replayView;
        [SerializeField] private NetworkPanelView _networkPanel;
        [SerializeField] private SessionOverlayView _sessionOverlay;
        [SerializeField] private Camera _sideCamera;
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private Camera _freeCamera;
        [SerializeField] private BulletCameraView _bulletCamera;

        private RangeSessionController _controller;
        private RemoteControl _remote;
        private SessionOverlayController _overlay;
        private ReviewController _review;
        private ReplayController _replay;
        private DatabaseSync _database;

        public RangeSessionController Controller => _controller;

        public RemoteControl Remote => _remote;

        private void Awake()
        {
            if (!HasAllReferences())
            {
                enabled = false;
                return;
            }

            try
            {
                CreateControllers();
            }
            catch (Exception exception)
            {
                // Invalid configuration values are reported by the domain constructors; stop cleanly instead of
                // running with a half-built scene.
                Debug.LogException(exception, this);
                enabled = false;
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            _remote.Tick();
            _controller.Tick(deltaTime);
            _review.Tick(deltaTime);
            _overlay?.Tick();
            _replay.Tick(deltaTime);

            if (_networkPanel != null)
            {
                _networkPanel.Render(
                    _remote.Ports,
                    _remote.UnavailableReason,
                    _remote.HandledCount,
                    _remote.RejectedCount,
                    _remote.MalformedCount,
                    _remote.DroppedCount,
                    _remote.Log,
                    _remote.Version);
            }
        }

        private void OnDestroy()
        {
            // Stopping the listener first closes its sockets and ends the receive threads.
            _remote?.Dispose();
            _overlay?.Dispose();
            _controller?.Dispose();
            _review?.Dispose();
            _replay?.Dispose();
            _database?.Dispose();
        }

        private void CreateControllers()
        {
            TargetPlane targetPlane = _target.CreatePlane();
            double targetDistance = Vector3.Distance(_rifle.Muzzle.position, _target.transform.position);
            RangeScenario scenario = _configuration.CreateScenario(targetDistance);

            _target.Build(scenario.ScoringRules);
            _impactMarkers.Initialize(targetPlane);
            _results.SetTarget(targetPlane);

            var resolver = new ShotResolver(new BallisticSimulator(scenario.Ballistics), targetPlane, scenario.ScoringRules, _configuration.CreateEnclosure());
            var recorder = new SessionRecorder(_configuration.CreateSessionSettings(), _configuration.CreateShooter(), scenario);
            // Completed sessions live in the per-user data folder, e.g. %USERPROFILE%\AppData\LocalLow\<company>\Precision Range\Sessions.
            var store = new SessionHistoryStore(Path.Combine(Application.persistentDataPath, "Sessions"));
            _replay = new ReplayController(new ReplaySceneViews
            {
                Controls = _replayView,
                Hud = _hud,
                Rifle = _rifle,
                CameraRig = _cameraRig,
                ScopeOverlay = _scopeOverlay,
                Trajectories = _trajectories,
                ImpactMarkers = _impactMarkers,
                SideCamera = _sideCamera,
                TargetCamera = _targetCamera,
                FreeCamera = _freeCamera,
                BulletCamera = GetOrCreateBulletCamera(),
            });
            // Database settings and the list of sessions still to upload sit next to the Sessions folder.
            _database = DatabaseSync.Create(Application.persistentDataPath);
            if (_database.IsAvailable && _database.HasPending)
            {
                _database.ResumePending(store.LoadSessions(_database.PendingIds));
            }

            _review = new ReviewController(recorder, store, _hud, _results, _history, _replay, _database);

            var views = new RangeSceneViews
            {
                CameraRig = _cameraRig,
                Rifle = _rifle,
                Hud = _hud,
                Crosshair = _crosshair,
                ScopeOverlay = _scopeOverlay,
                Trajectories = _trajectories,
                ImpactMarkers = _impactMarkers,
                ConfirmDialog = _confirmDialog,
                NetworkPanel = _networkPanel,
                IsReviewOpen = () => _review.IsOpen,
                IsReplayActive = () => _replay.IsActive,
            };

            // Interfaces saved before the centre cards existed keep the full control dock instead.
            _hud.CentreCardsAvailable = _sessionOverlay != null;
            if (_sessionOverlay == null)
            {
                Debug.LogWarning("No session cards in the interface; run Precision Range > Update UI Prefabs to add them.");
            }

            var aimSway = new AimSway(_configuration.AimSway);
            _controller = new RangeSessionController(recorder, resolver, targetPlane, new ShooterInput(_cameraRig.Camera), aimSway, views);
            if (_sessionOverlay != null)
            {
                _overlay = new SessionOverlayController(_sessionOverlay, _controller, _review, _replay, _confirmDialog, _hud);
            }

            _remote = RemoteControl.Create(Application.persistentDataPath, _controller, _review, _replay, _hud);
        }

        /// <summary>Scenes built before the bullet camera existed get one made from the target camera's settings.</summary>
        private BulletCameraView GetOrCreateBulletCamera()
        {
            if (_bulletCamera == null)
            {
                GameObject copy = Instantiate(_targetCamera.gameObject, _targetCamera.transform.parent);
                copy.name = "Bullet Camera";
                Camera camera = copy.GetComponent<Camera>();
                camera.enabled = false;
                camera.nearClipPlane = 0.01f;
                camera.fieldOfView = 50f;
                _bulletCamera = copy.AddComponent<BulletCameraView>();
            }

            _bulletCamera.Initialize(_trajectories);
            return _bulletCamera;
        }

        private bool HasAllReferences()
        {
            bool valid = true;
            valid &= Require(_configuration, nameof(_configuration));
            valid &= Require(_cameraRig, nameof(_cameraRig));
            valid &= Require(_rifle, nameof(_rifle));
            valid &= Require(_target, nameof(_target));
            valid &= Require(_trajectories, nameof(_trajectories));
            valid &= Require(_impactMarkers, nameof(_impactMarkers));
            valid &= Require(_hud, nameof(_hud));
            valid &= Require(_crosshair, nameof(_crosshair));
            valid &= Require(_scopeOverlay, nameof(_scopeOverlay));
            valid &= Require(_confirmDialog, nameof(_confirmDialog));
            valid &= Require(_results, nameof(_results));
            valid &= Require(_history, nameof(_history));
            valid &= Require(_replayView, nameof(_replayView));
            valid &= Require(_sideCamera, nameof(_sideCamera));
            valid &= Require(_targetCamera, nameof(_targetCamera));
            valid &= Require(_freeCamera, nameof(_freeCamera));
            return valid;
        }

        private bool Require(UnityEngine.Object reference, string fieldName)
        {
            if (reference != null)
            {
                return true;
            }

            Debug.LogError($"{nameof(RangeBootstrap)}: '{fieldName}' is not assigned. Assign it in the Inspector.", this);
            return false;
        }
    }
}
