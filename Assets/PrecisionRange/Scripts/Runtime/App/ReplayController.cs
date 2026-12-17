using System;
using System.Collections.Generic;
using PrecisionRange.Common;
using PrecisionRange.Domain.Replay;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;
using PrecisionRange.Presentation;
using PrecisionRange.Shooting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PrecisionRange.App
{
    /// <summary>Scene objects used by replay.</summary>
    public sealed class ReplaySceneViews
    {
        public ReplayView Controls;
        public SessionHudView Hud;
        public RifleView Rifle;
        public CameraRig CameraRig;
        public ScopeOverlayView ScopeOverlay;
        public TrajectoryView Trajectories;
        public ImpactMarkerView ImpactMarkers;
        public Camera SideCamera;
        public Camera TargetCamera;
        public Camera FreeCamera;
    }

    /// <summary>
    /// Replays a completed session in the range: each shot is fired at its recorded time, from the view it was
    /// fired from (hip or scope), along its recorded path, and marked where it landed. Only the immutable snapshot
    /// is read, so replays never change results.
    /// </summary>
    public sealed class ReplayController : IDisposable
    {
        // How long (in real seconds) the scope is raised before a scoped shot and kept up after it.
        private const float ScopeLeadSeconds = 0.7f;
        private const float ScopeHoldSeconds = 0.5f;

        private readonly ReplaySceneViews _views;
        private readonly List<ShotRecord> _released = new List<ShotRecord>();
        private readonly List<ShotRecord> _fired = new List<ShotRecord>();
        private ReplayTimeline _timeline;
        private ReplayCameraView _cameraView = ReplayCameraView.Shooter;
        private bool _resumeAfterScrub;

        public ReplayController(ReplaySceneViews views)
        {
            _views = views ?? throw new ArgumentNullException(nameof(views));
            _views.Controls.PlayPauseRequested += TogglePlay;
            _views.Controls.RestartRequested += Restart;
            _views.Controls.SpeedSelected += SetSpeed;
            _views.Controls.ViewSelected += SetCameraView;
            _views.Controls.ShotSelected += JumpToShot;
            _views.Controls.ExitRequested += Exit;
            _views.Controls.Scrubber.ScrubStarted += OnScrubStarted;
            _views.Controls.Scrubber.Scrubbed += OnScrubbed;
            _views.Controls.Scrubber.ScrubEnded += OnScrubEnded;
        }

        /// <summary>Raised when the shooter leaves a replay, with the session that was being replayed.</summary>
        public event Action<SessionSnapshot> Exited;

        public bool IsActive => _timeline != null;

        public void Begin(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            _timeline = new ReplayTimeline(snapshot);
            _fired.Clear();
            _views.Hud.SetVisible(false);
            _views.Controls.Show(snapshot, _timeline.DurationSeconds);
            _views.Controls.SetSelectedSpeed((float)_timeline.Speed);
            SetCameraView(_cameraView);
            AimAtNextShot();
            Render();
        }

        public void Tick(float deltaTime)
        {
            if (_timeline == null)
            {
                return;
            }

            HandleKeyboard();

            bool wasFinished = _timeline.IsFinished;
            _timeline.Advance(deltaTime, _released);
            foreach (ShotRecord shot in _released)
            {
                FireShot(shot);
            }

            if (_released.Count > 0)
            {
                AimAtNextShot();
            }

            if (!wasFinished && _timeline.IsFinished)
            {
                _views.Controls.ShowMessage("Replay finished. Press PLAY or Space to watch again, or pick a shot on the timeline.");
            }

            UpdateScope();
            UpdatePlaybackRate();
            Render();
        }

        /// <summary>
        /// Bullets in flight and pending marks follow the replay speed and freeze while paused. A finished replay keeps
        /// running them so the last bullet still lands.
        /// </summary>
        private void UpdatePlaybackRate()
        {
            float rate = _timeline.IsPlaying || _timeline.IsFinished ? (float)_timeline.Speed : 0f;
            _views.Trajectories.PlaybackRate = rate;
            _views.ImpactMarkers.PlaybackRate = rate;
        }

        public void Dispose()
        {
            _views.Controls.PlayPauseRequested -= TogglePlay;
            _views.Controls.RestartRequested -= Restart;
            _views.Controls.SpeedSelected -= SetSpeed;
            _views.Controls.ViewSelected -= SetCameraView;
            _views.Controls.ShotSelected -= JumpToShot;
            _views.Controls.ExitRequested -= Exit;
            _views.Controls.Scrubber.ScrubStarted -= OnScrubStarted;
            _views.Controls.Scrubber.Scrubbed -= OnScrubbed;
            _views.Controls.Scrubber.ScrubEnded -= OnScrubEnded;
        }

        private void HandleKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                TogglePlay();
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                Restart();
            }

            int shotCount = _timeline.Snapshot.ShotCount;
            if (shotCount == 0)
            {
                return;
            }

            // "Current" is the shot about to be fired; after the last one, it is one past the end.
            int current = _timeline.NextShot?.ShotNumber ?? shotCount + 1;
            if (keyboard.rightArrowKey.wasPressedThisFrame && current < shotCount)
            {
                JumpToShot(current + 1);
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame)
            {
                JumpToShot(Mathf.Clamp(current - 1, 1, shotCount));
            }
        }

        private void FireShot(ShotRecord shot)
        {
            _fired.Add(shot);
            _views.Rifle.AimAt(shot.Outcome.AimPoint.ToUnity());
            _views.Rifle.PlayShot();
            if (_cameraView == ReplayCameraView.Shooter)
            {
                _views.CameraRig.Kick();
            }

            _views.Controls.ShowShot(shot);

            // The mark appears when the drawn bullet arrives; the target close-up uses the live tracer's timing.
            bool drawsPath = _cameraView == ReplayCameraView.Side || _cameraView == ReplayCameraView.Free;
            TrajectoryStyle timing = drawsPath ? TrajectoryStyle.Path : TrajectoryStyle.Tracer;
            _views.ImpactMarkers.Show(shot, _views.Trajectories.ArrivalDelay(shot, timing));

            switch (_cameraView)
            {
                case ReplayCameraView.Shooter:
                    // From the shooter's eye a permanent line would hang in front of the target; show what was seen live.
                    _views.Trajectories.Show(shot, TrajectoryStyle.Tracer);
                    break;
                case ReplayCameraView.Side:
                case ReplayCameraView.Free:
                    _views.Trajectories.Show(shot, TrajectoryStyle.Path, animate: true, launchPoint: MuzzleFor(shot));
                    break;
                default:
                    // The target close-up sits inside the bundle of paths; showing only the impacts keeps it readable.
                    break;
            }
        }

        /// <summary>Redraws every shot fired so far in its finished state, in the style of the current view.</summary>
        private void RedrawFiredShots()
        {
            _views.Trajectories.Clear();
            _views.ImpactMarkers.Clear();
            bool showPaths = _cameraView == ReplayCameraView.Side || _cameraView == ReplayCameraView.Free;
            foreach (ShotRecord shot in _fired)
            {
                _views.ImpactMarkers.Show(shot);
                if (showPaths)
                {
                    _views.Trajectories.Show(shot, TrajectoryStyle.Path, animate: false, launchPoint: MuzzleFor(shot));
                }
            }
        }

        /// <summary>
        /// Raises the rifle to the eye around shots that were fired through the scope, in every view, so the rifle
        /// is held the way it was. Only the shooter's view also looks through the scope.
        /// </summary>
        private void UpdateScope()
        {
            CameraRig cameraRig = _views.CameraRig;
            ShotRecord scopedShot = null;
            double position = _timeline.PositionSeconds;
            double speed = _timeline.Speed;
            ShotRecord next = _timeline.NextShot;
            ShotRecord last = _fired.Count > 0 ? _fired[_fired.Count - 1] : null;

            if (next != null && next.WasScoped && next.ElapsedSeconds - position <= ScopeLeadSeconds * speed)
            {
                scopedShot = next;
            }
            else if (last != null && last.WasScoped && position - last.ElapsedSeconds <= ScopeHoldSeconds * speed)
            {
                scopedShot = last;
            }

            Vector3 direction = scopedShot != null
                ? (scopedShot.Outcome.AimPoint.ToUnity() - cameraRig.transform.position).normalized
                : Vector3.zero;
            cameraRig.SetScope(scopedShot != null, direction);

            bool lookingThroughScope = cameraRig.IsScoped && _cameraView == ReplayCameraView.Shooter;
            _views.ScopeOverlay.SetVisible(lookingThroughScope);
            _views.Rifle.SetModelVisible(!lookingThroughScope);
            _views.Rifle.SetAimDownSights(cameraRig.ScopeBlend);
        }

        /// <summary>Where the muzzle was when this shot was fired, so its path is drawn leaving the barrel.</summary>
        private Vector3 MuzzleFor(ShotRecord shot)
        {
            Vector3 aimPoint = shot.Outcome.AimPoint.ToUnity();
            Transform eye = _views.CameraRig.transform;
            return _views.Rifle.SettledMuzzlePosition(
                aimPoint,
                eye.position,
                _views.CameraRig.ViewRotation(shot.WasScoped, aimPoint),
                shot.WasScoped ? 1f : 0f);
        }

        private void TogglePlay()
        {
            if (_timeline.IsPlaying)
            {
                _timeline.Pause();
                return;
            }

            if (_timeline.IsFinished)
            {
                _fired.Clear();
                RedrawFiredShots();
            }

            _timeline.Play();
        }

        private void Restart()
        {
            _timeline.Restart();
            _fired.Clear();
            RedrawFiredShots();
            _views.Controls.ShowMessage("Back to the start of the session.");
            AimAtNextShot();
        }

        private void SetSpeed(float speed)
        {
            _timeline.Speed = speed;
            _views.Controls.SetSelectedSpeed(speed);
        }

        private void JumpToShot(int shotNumber)
        {
            _timeline.SeekToShot(shotNumber, _released);
            _fired.Clear();
            _fired.AddRange(_released);
            RedrawFiredShots();
            _views.Controls.ShowMessage($"Shot {shotNumber} is next.");
            AimAtNextShot();
            _timeline.Play();
        }

        private void OnScrubStarted()
        {
            _resumeAfterScrub = _timeline != null && _timeline.IsPlaying;
            _timeline?.Pause();
        }

        private void OnScrubbed(float normalisedPosition)
        {
            if (_timeline == null)
            {
                return;
            }

            _timeline.Seek(normalisedPosition * _timeline.DurationSeconds, _released);
            _fired.Clear();
            _fired.AddRange(_released);
            RedrawFiredShots();
            AimAtNextShot();
            Render();
        }

        private void OnScrubEnded()
        {
            if (_resumeAfterScrub)
            {
                _timeline?.Play();
            }

            _resumeAfterScrub = false;
        }

        private void SetCameraView(ReplayCameraView view)
        {
            _cameraView = view;
            _views.CameraRig.Camera.enabled = view == ReplayCameraView.Shooter;
            _views.SideCamera.enabled = view == ReplayCameraView.Side;
            _views.TargetCamera.enabled = view == ReplayCameraView.Target;
            _views.FreeCamera.enabled = view == ReplayCameraView.Free;
            _views.Controls.SetSelectedView(view);
            RedrawFiredShots();

            if (view == ReplayCameraView.Free)
            {
                _views.Controls.ShowMessage("Free camera: hold the right mouse button to look around, WASD to fly, Q/E down/up, scroll to move, Shift for speed, F to reset.");
            }
        }

        private void Exit()
        {
            SessionSnapshot snapshot = _timeline.Snapshot;
            _timeline = null;
            _fired.Clear();
            _views.Trajectories.Clear();
            _views.ImpactMarkers.Clear();
            _views.Controls.Hide();
            _views.Hud.SetVisible(true);
            _views.Trajectories.PlaybackRate = 1f;
            _views.ImpactMarkers.PlaybackRate = 1f;

            // Hand back to the shooter's own view with the scope down.
            _views.CameraRig.SetScope(false, Vector3.zero);
            _views.ScopeOverlay.SetVisible(false);
            _views.Rifle.SetModelVisible(true);
            _views.Rifle.SetAimDownSights(0f);
            _views.CameraRig.Camera.enabled = true;
            _views.SideCamera.enabled = false;
            _views.TargetCamera.enabled = false;
            _views.FreeCamera.enabled = false;
            Exited?.Invoke(snapshot);
        }

        private void AimAtNextShot()
        {
            // The rifle swings onto the next shot's aim point ahead of time, so the replay shows the shooter aiming.
            ShotRecord next = _timeline.NextShot;
            if (next != null)
            {
                _views.Rifle.AimAt(next.Outcome.AimPoint.ToUnity());
            }
        }

        private void Render()
        {
            _views.Controls.Render(_timeline.PositionSeconds, _timeline.DurationSeconds, _timeline.IsPlaying, _timeline.FiredCount);
        }
    }
}
