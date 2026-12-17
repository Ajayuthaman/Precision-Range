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

        private RangeSessionController _controller;
        private ReviewController _review;

        public RangeSessionController Controller => _controller;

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
            _controller.Tick(deltaTime);
            _review.Tick(deltaTime);
        }

        private void OnDestroy()
        {
            _controller?.Dispose();
            _review?.Dispose();
        }

        private void CreateControllers()
        {
            TargetPlane targetPlane = _target.CreatePlane();
            double targetDistance = Vector3.Distance(_rifle.Muzzle.position, _target.transform.position);
            RangeScenario scenario = _configuration.CreateScenario(targetDistance);

            _target.Build(scenario.ScoringRules);
            _impactMarkers.Initialize(targetPlane);

            var resolver = new ShotResolver(new BallisticSimulator(scenario.Ballistics), targetPlane, scenario.ScoringRules);
            var recorder = new SessionRecorder(_configuration.CreateSessionSettings(), _configuration.CreateShooter(), scenario);
            // Completed sessions live in the per-user data folder, e.g. %USERPROFILE%\AppData\LocalLow\<company>\Precision Range\Sessions.
            var store = new SessionHistoryStore(Path.Combine(Application.persistentDataPath, "Sessions"));
            _review = new ReviewController(recorder, store, _hud, _results, _history);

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
                IsReviewOpen = () => _review.IsOpen,
            };

            var aimSway = new AimSway(_configuration.AimSway);
            _controller = new RangeSessionController(recorder, resolver, targetPlane, new ShooterInput(_cameraRig.Camera), aimSway, views);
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
