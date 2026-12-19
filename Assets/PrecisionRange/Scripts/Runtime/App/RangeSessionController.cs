using System;
using PrecisionRange.Common;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;
using PrecisionRange.Shooting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PrecisionRange.App
{
    /// <summary>Scene objects the controller drives. Grouped so the constructor stays readable.</summary>
    public sealed class RangeSceneViews
    {
        public CameraRig CameraRig;
        public RifleView Rifle;
        public SessionHudView Hud;
        public CrosshairView Crosshair;
        public ScopeOverlayView ScopeOverlay;
        public TrajectoryView Trajectories;
        public ImpactMarkerView ImpactMarkers;
        public ConfirmDialogView ConfirmDialog;
        public NetworkPanelView NetworkPanel;

        /// <summary>True while the results or history panel is open.</summary>
        public Func<bool> IsReviewOpen;

        /// <summary>True while a recorded session is being replayed; live aiming and firing are off meanwhile.</summary>
        public Func<bool> IsReplayActive;
    }

    /// <summary>
    /// Connects the session rules to the scene: turns control requests and mouse input into recorder calls,
    /// and recorder events into visuals. It holds no session data of its own; <see cref="SessionRecorder"/> does.
    /// </summary>
    public sealed class RangeSessionController : IDisposable
    {
        private readonly SessionRecorder _recorder;
        private readonly ShotResolver _resolver;
        private readonly TargetPlane _targetPlane;
        private readonly ShooterInput _input;
        private readonly AimSway _aimSway;
        private readonly RangeSceneViews _views;

        public RangeSessionController(
            SessionRecorder recorder,
            ShotResolver resolver,
            TargetPlane targetPlane,
            ShooterInput input,
            AimSway aimSway,
            RangeSceneViews views)
        {
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            _targetPlane = targetPlane ?? throw new ArgumentNullException(nameof(targetPlane));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _aimSway = aimSway ?? throw new ArgumentNullException(nameof(aimSway));
            _views = views ?? throw new ArgumentNullException(nameof(views));

            _recorder.StateChanged += OnStateChanged;
            _recorder.ShotRecorded += OnShotRecorded;
            _views.Hud.StartRequested += StartSession;
            _views.Hud.PauseRequested += PauseSession;
            _views.Hud.ResumeRequested += ResumeSession;
            _views.Hud.RestartRequested += RequestRestart;
            _views.Hud.EndRequested += EndSession;

            _views.Hud.SetShooter(_recorder.Shooter.DisplayName, _recorder.Shooter.ShooterId);
            _views.Hud.SetLastShot(AnalysisText.NotAvailable);
            _views.Hud.SetMessage(string.Empty);
            RefreshHud();
        }

        public SessionRecorder Recorder => _recorder;

        /// <summary>
        /// Called once per frame. The clock is advanced before input is read, so a click in the frame where
        /// time runs out is rejected rather than recorded after the limit.
        /// </summary>
        public void Tick(float deltaTime)
        {
            _recorder.Tick(deltaTime);
            HandlePauseKey();
            UpdateAiming(deltaTime);
            RefreshHud();
        }

        public void StartSession()
        {
            if (_recorder.State == SessionState.Completed)
            {
                ClearShotVisuals();
            }

            _recorder.Start();
        }

        public void PauseSession() => _recorder.Pause();

        public void ResumeSession() => _recorder.Resume();

        public void EndSession() => _recorder.End();

        /// <summary>Restarts immediately when nothing would be lost, otherwise asks first.</summary>
        public void RequestRestart()
        {
            if (!_recorder.IsUnfinished)
            {
                Restart();
                return;
            }

            // Pause while the question is open so the countdown doesn't keep running behind the dialog.
            bool pausedForDialog = _recorder.Pause();
            _views.ConfirmDialog.Show(
                "Restart session?",
                SessionText.RestartWarning(_recorder.ShotCount, _recorder.TotalScore),
                "Restart",
                Restart,
                () =>
                {
                    if (pausedForDialog)
                    {
                        _recorder.Resume();
                    }
                });
        }

        public void Dispose()
        {
            _recorder.StateChanged -= OnStateChanged;
            _recorder.ShotRecorded -= OnShotRecorded;
            _views.Hud.StartRequested -= StartSession;
            _views.Hud.PauseRequested -= PauseSession;
            _views.Hud.ResumeRequested -= ResumeSession;
            _views.Hud.RestartRequested -= RequestRestart;
            _views.Hud.EndRequested -= EndSession;
            Cursor.visible = true;
        }

        private void Restart()
        {
            ClearShotVisuals();
            _recorder.Restart();
        }

        private void UpdateAiming(float deltaTime)
        {
            PointerInput pointer = _input.Read();
            CameraRig cameraRig = _views.CameraRig;
            if (_views.IsReplayActive())
            {
                // The replay drives the rifle, camera and scope; the shooter only uses the replay controls.
                // The session has ended by now, so the rifle must be raised again for the replay to aim it.
                _views.Rifle.SetLowered(false);
                _views.Crosshair.Render(pointer.Pixels, false);
                Cursor.visible = true;
                return;
            }

            if (_recorder.State != SessionState.Running)
            {
                HoldRifle(_recorder.State);
                return;
            }

            _views.Rifle.SetLowered(false);
            if (!pointer.HasPointer)
            {
                _views.CameraRig.SetScope(false, Vector3.zero);
                return;
            }

            // Aiming is active whenever the cursor is over the range itself and no dialog or review panel is open.
            bool aiming = !pointer.IsOverInterface && !_views.ConfirmDialog.IsOpen && !_views.IsReviewOpen();
            float shouldered = cameraRig.ScopeBlend;

            // Breathing moves the real aim: the shot, the rifle, the crosshair and the scope all use this swayed ray.
            Vector2 sway = _aimSway.Update(deltaTime, shouldered > 0.5f, aiming && pointer.HoldBreath);
            Ray aimRay = cameraRig.GetAimRay(pointer.Viewport, sway);
            Vector3D aimPoint = ResolveAimPoint(aimRay);

            _views.Rifle.AimAt(aimPoint.ToUnity());
            cameraRig.SetScope(aiming && pointer.ScopeHeld, aimRay.direction);

            bool scoped = cameraRig.IsScoped;
            _views.Rifle.SetAimDownSights(shouldered);
            _views.Rifle.SetModelVisible(!scoped);
            _views.ScopeOverlay.SetVisible(scoped);
            if (scoped)
            {
                _views.ScopeOverlay.SetBreath(_aimSway.BreathRemaining, _aimSway.IsHoldingBreath, _aimSway.IsRecovering);
            }

            Rect screen = cameraRig.Camera.pixelRect;
            Vector2 aimViewport = cameraRig.GetAimViewport(pointer.Viewport, sway);
            var crosshairPosition = new Vector2(screen.x + (aimViewport.x * screen.width), screen.y + (aimViewport.y * screen.height));
            _views.Crosshair.Render(crosshairPosition, aiming && shouldered < 0.3f);
            Cursor.visible = !aiming;

            // A bolt-action rifle can't fire again until the next round is chambered; clicks during that
            // half second are ignored, just as a real trigger would do nothing.
            if (aiming && pointer.FirePressed && _views.Rifle.IsReady)
            {
                Fire(pointer, aimPoint);
            }
        }

        /// <summary>
        /// Outside a running session the rifle can't be aimed or scoped: it is carried lowered before and after a
        /// session, and held still where it was while paused. Breathing sway is not advanced either.
        /// </summary>
        private void HoldRifle(SessionState state)
        {
            CameraRig cameraRig = _views.CameraRig;
            cameraRig.SetScope(false, Vector3.zero);

            if (state != SessionState.Paused)
            {
                _views.Rifle.SetLowered(true);
                _views.Rifle.AimAt(_targetPlane.Centre.ToUnity());
            }

            bool scoped = cameraRig.IsScoped;
            _views.Rifle.SetAimDownSights(cameraRig.ScopeBlend);
            _views.Rifle.SetModelVisible(!scoped);
            _views.ScopeOverlay.SetVisible(scoped);
            _views.Crosshair.Render(Vector2.zero, false);
            Cursor.visible = true;
        }

        /// <summary>Esc pauses and resumes, unless a dialog, review panel or replay has the focus.</summary>
        private void HandlePauseKey()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            // Esc closes the network panel first, so it doesn't pause the session behind it.
            if (_views.NetworkPanel != null && _views.NetworkPanel.IsOpen)
            {
                _views.NetworkPanel.Close();
                return;
            }

            if (_views.ConfirmDialog.IsOpen || _views.IsReviewOpen() || _views.IsReplayActive())
            {
                return;
            }

            if (_recorder.State == SessionState.Running)
            {
                _recorder.Pause();
            }
            else if (_recorder.State == SessionState.Paused)
            {
                _recorder.Resume();
            }
        }

        private void Fire(PointerInput pointer, Vector3D aimPoint)
        {
            ShotRejectionReason rejection = _recorder.GetShotRejection();
            if (rejection != ShotRejectionReason.None)
            {
                _views.Hud.SetMessage(SessionText.Rejection(rejection));
                return;
            }

            ShotOutcome outcome = _resolver.Resolve(_views.Rifle.Muzzle.position.ToDomain(), aimPoint);
            var mousePosition = new MousePosition(pointer.Pixels.ToDomain(), pointer.Viewport.ToDomain());
            RecordShotResult result = _recorder.TryRecordShot(mousePosition, outcome, _views.CameraRig.IsScoped);
            if (result.IsRecorded)
            {
                _views.Rifle.PlayShot();
                _views.CameraRig.Kick();
            }
        }

        private Vector3D ResolveAimPoint(Ray ray)
        {
            Vector3D origin = ray.origin.ToDomain();
            Vector3D direction = ray.direction.ToDomain();
            if (_targetPlane.TryIntersectRay(origin, direction, out Vector3D hitPoint))
            {
                return hitPoint;
            }

            // The aim ray never reaches the target plane (aiming away from it). Aim at the target distance
            // along the ray; the simulated bullet will then miss, which is the honest result.
            return origin + (direction.Normalized * _recorder.Scenario.TargetDistanceMetres);
        }

        private void RefreshHud()
        {
            _views.Hud.Render(
                _recorder.State,
                _recorder.RemainingSeconds,
                _recorder.Settings.TimeLimitSeconds,
                _recorder.ShotCount,
                _recorder.Settings.MaxShots,
                _recorder.TotalScore);
        }

        private void ClearShotVisuals()
        {
            _views.Trajectories.Clear();
            _views.ImpactMarkers.Clear();
            _views.Hud.SetLastShot(AnalysisText.NotAvailable);
        }

        private void OnStateChanged(SessionState previous, SessionState current)
        {
            // The restart question is asked while paused; if the session resumes or ends some other way
            // (for example a remote command), the question no longer applies.
            if (current != SessionState.Paused)
            {
                _views.ConfirmDialog.Dismiss();
            }

            // Before a session and while paused the centre cards explain what to do, so the toast stays empty.
            // Completion has its own, more detailed message, written once the session has been saved.
            if (current == SessionState.Running)
            {
                _views.Hud.SetMessage(SessionText.StateMessage(current));
            }
            else if (current != SessionState.Completed)
            {
                _views.Hud.SetMessage(string.Empty);
            }
        }

        private void OnShotRecorded(ShotRecord shot)
        {
            _views.Trajectories.Show(shot, TrajectoryStyle.Tracer);
            _views.ImpactMarkers.Show(shot, _views.Trajectories.ArrivalDelay(shot, TrajectoryStyle.Tracer));
            string description = SessionText.DescribeShot(shot);
            _views.Hud.SetLastShot(description);
            _views.Hud.SetMessage(description);
        }
    }
}
