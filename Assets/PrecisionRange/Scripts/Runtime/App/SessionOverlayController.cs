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
            _view.LastResultsRequested += _review.ShowLastResults;
            _view.HistoryRequested += _review.ShowHistory;
            _view.QuitRequested += Quit;
            _view.SetInstructions(BuildInstructions(session.Recorder));
        }

        public void Tick()
        {
            SessionCard wanted = Decide();
            SessionRecorder recorder = _session.Recorder;
            _hud.SetMenuShown(wanted == SessionCard.Briefing);

            switch (wanted)
            {
                case SessionCard.Briefing:
                    _view.SetMenuOptions(_review.LastSnapshot != null, _review.HasHistory);
                    Keyboard escape = Keyboard.current;
                    if (_view.InstructionsOpen && escape != null && escape.escapeKey.wasPressedThisFrame)
                    {
                        _view.CloseInstructions();
                    }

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
            _view.LastResultsRequested -= _review.ShowLastResults;
            _view.HistoryRequested -= _review.ShowHistory;
            _view.QuitRequested -= Quit;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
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
                "<b>{0:0} seconds</b>  \u00B7  <b>{1} shots</b>  \u00B7  rings score {2}",
                recorder.Settings.TimeLimitSeconds,
                recorder.Settings.MaxShots,
                points);
        }

        private static string BuildInstructions(SessionRecorder recorder)
        {
            ScoringRules rules = recorder.Scenario.ScoringRules;
            string points = string.Join(" / ", rules.Zones.Select(zone => zone.Points.ToString(Invariant)));
            return string.Format(
                Invariant,
                "<b>THE SESSION</b>\n"
                + "You have {0:0} seconds and {1} shots. The rings score {2} from the centre out; a shot outside them scores 0. "
                + "The session ends when all shots are fired, the time runs out, or you press END.\n\n"
                + "<b>CONTROLS</b>\n"
                + "<b>Left click</b>  fire        <b>Hold right click</b>  scope        <b>Hold Shift</b>  hold breath to steady the scope\n"
                + "<b>Esc</b>  pause and resume        <b>F2</b>  network panel        <b>Alt+Enter</b>  fullscreen\n\n"
                + "<b>DURING A SESSION</b>\n"
                + "PAUSE stops the clock and the rifle. RESTART asks first, then starts again. END finishes early and keeps the shots fired.\n\n"
                + "<b>AFTER A SESSION</b>\n"
                + "The results show your score, each shot on the target, the analysis and the flight paths. "
                + "REPLAY plays the session back from several cameras; EXPORT REPORT saves a printable report. "
                + "HISTORY lists every saved session.",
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
