using System;
using System.Globalization;
using System.Linq;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Presentation;
using UnityEngine.InputSystem;

namespace PrecisionRange.App
{
    /// <summary>
    /// Decides which centre card is shown from the session state and the other panels: the briefing before a
    /// session, the pause card while paused, and the completion card until the results open.
    /// </summary>
    public sealed class SessionOverlayController : IDisposable
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private readonly SessionOverlayView _view;
        private readonly RangeSessionController _session;
        private readonly ReviewController _review;
        private readonly ReplayController _replay;
        private readonly ConfirmDialogView _dialog;
        private readonly SessionHudView _hud;
        private readonly string _rules;
        private int _shownPauseTenths = -1;

        public SessionOverlayController(
            SessionOverlayView view,
            RangeSessionController session,
            ReviewController review,
            ReplayController replay,
            ConfirmDialogView dialog,
            SessionHudView hud)
        {
            _view = view ? view : throw new ArgumentNullException(nameof(view));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _review = review ?? throw new ArgumentNullException(nameof(review));
            _replay = replay ?? throw new ArgumentNullException(nameof(replay));
            _dialog = dialog ? dialog : throw new ArgumentNullException(nameof(dialog));
            _hud = hud ? hud : throw new ArgumentNullException(nameof(hud));
            _rules = BuildRules(session.Recorder);

            _view.StartRequested += _session.StartSession;
            _view.ResumeRequested += _session.ResumeSession;
            _view.RestartRequested += _session.RequestRestart;
            _view.EndRequested += _session.EndSession;
            _view.ResultsRequested += _review.SkipCompletion;
        }

        public void Tick()
        {
            SessionCard wanted = Decide();
            SessionRecorder recorder = _session.Recorder;
            _hud.SetSessionCardVisible(wanted != SessionCard.Briefing);

            switch (wanted)
            {
                case SessionCard.Briefing:
                    if (_view.Shown != SessionCard.Briefing)
                    {
                        bool again = recorder.State == SessionState.Completed;
                        _view.ShowBriefing(
                            again ? "READY FOR ANOTHER ROUND" : "READY",
                            $"{recorder.Shooter.DisplayName}  \u00B7  {recorder.Scenario.Name}",
                            _rules);
                    }

                    break;

                case SessionCard.Pause:
                    int tenths = (int)Math.Ceiling(recorder.RemainingSeconds * 10d);
                    if (_view.Shown != SessionCard.Pause)
                    {
                        _shownPauseTenths = tenths;
                        _view.ShowPause(PauseStats(recorder));
                    }
                    else if (tenths != _shownPauseTenths)
                    {
                        _shownPauseTenths = tenths;
                        _view.SetPauseStats(PauseStats(recorder));
                    }

                    break;

                case SessionCard.Completion:
                    if (_view.Shown != SessionCard.Completion && _review.LastSnapshot != null)
                    {
                        _view.ShowCompletion(CompletionSummary(_review.LastSnapshot));
                    }

                    _view.SetCompletionProgress(_review.CompletionProgress, _review.CompletionStatus);
                    Keyboard keyboard = Keyboard.current;
                    if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                    {
                        _review.SkipCompletion();
                    }

                    break;

                default:
                    if (_view.Shown != SessionCard.None)
                    {
                        _view.Hide();
                    }

                    break;
            }
        }

        public void Dispose()
        {
            _view.StartRequested -= _session.StartSession;
            _view.ResumeRequested -= _session.ResumeSession;
            _view.RestartRequested -= _session.RequestRestart;
            _view.EndRequested -= _session.EndSession;
            _view.ResultsRequested -= _review.SkipCompletion;
        }

        private SessionCard Decide()
        {
            if (_replay.IsActive)
            {
                return SessionCard.None;
            }

            switch (_session.Recorder.State)
            {
                case SessionState.Running:
                    return SessionCard.None;
                case SessionState.Paused:
                    // The restart question is asked while paused; it replaces the pause card until answered.
                    return _dialog.IsOpen ? SessionCard.None : SessionCard.Pause;
                case SessionState.Completed:
                    if (_review.IsCompletionPending)
                    {
                        return SessionCard.Completion;
                    }

                    return _review.IsOpen ? SessionCard.None : SessionCard.Briefing;
                default:
                    return _review.IsOpen ? SessionCard.None : SessionCard.Briefing;
            }
        }

        private static string BuildRules(SessionRecorder recorder)
        {
            ScoringRules rules = recorder.Scenario.ScoringRules;
            string points = string.Join(" / ", rules.Zones.Select(zone => zone.Points.ToString(Invariant)));
            return string.Format(
                Invariant,
                "<b>{0:0} seconds</b>  \u00B7  <b>{1} shots</b>\n"
                + "Rings score {2}; outside the rings scores 0.\n\n"
                + "<size=85%><b>LEFT CLICK</b> fire    <b>HOLD RIGHT CLICK</b> scope    <b>SHIFT</b> hold breath    <b>ESC</b> pause</size>",
                recorder.Settings.TimeLimitSeconds,
                recorder.Settings.MaxShots,
                points);
        }

        private static string PauseStats(SessionRecorder recorder) =>
            string.Format(
                Invariant,
                "{0:0.0} s left  \u00B7  {1} / {2} shots  \u00B7  {3} points",
                Math.Ceiling(recorder.RemainingSeconds * 10d) / 10d,
                recorder.ShotCount,
                recorder.Settings.MaxShots,
                recorder.TotalScore);

        private static string CompletionSummary(SessionSnapshot snapshot)
        {
            string reason = SessionText.EndReason(snapshot.EndReason);
            return string.Format(
                Invariant,
                "{0}{1}  \u00B7  {2} points from {3} {4}",
                char.ToUpperInvariant(reason[0]),
                reason.Substring(1),
                snapshot.TotalScore,
                snapshot.ShotCount,
                snapshot.ShotCount == 1 ? "shot" : "shots");
        }
    }
}
