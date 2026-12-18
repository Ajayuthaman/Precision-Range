using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PrecisionRange.Domain.Session;
using PrecisionRange.Networking;
using PrecisionRange.Presentation;
using UnityEngine;

namespace PrecisionRange.App
{
    /// <summary>
    /// Main-thread side of the UDP listener: takes received packets from the listener's queue each frame, parses
    /// them and applies them to the session exactly as the dashboard buttons would. Only this class touches the
    /// game; the receive threads never do.
    /// </summary>
    public sealed class RemoteControl : IDisposable
    {
        // Bounds the work done per frame so a flood of packets cannot stall a frame; the rest wait for the next one.
        private const int MaxMessagesPerFrame = 64;
        private const int LogCapacity = 40;
        private const int PreviewLength = 60;

        private readonly UdpListenerService _listener;
        private readonly bool _sendReplies;
        private readonly RangeSessionController _session;
        private readonly ReviewController _review;
        private readonly ReplayController _replay;
        private readonly SessionHudView _hud;
        private readonly List<UdpDatagram> _batch = new List<UdpDatagram>(MaxMessagesPerFrame);
        private readonly List<RemoteLogEntry> _log = new List<RemoteLogEntry>(LogCapacity);

        private RemoteControl(
            UdpListenerService listener,
            bool sendReplies,
            string unavailableReason,
            RangeSessionController session,
            ReviewController review,
            ReplayController replay,
            SessionHudView hud)
        {
            _listener = listener;
            _sendReplies = sendReplies;
            UnavailableReason = unavailableReason;
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _review = review ?? throw new ArgumentNullException(nameof(review));
            _replay = replay ?? throw new ArgumentNullException(nameof(replay));
            _hud = hud ? hud : throw new ArgumentNullException(nameof(hud));
        }

        /// <summary>Why the listener is not running; null when it is.</summary>
        public string UnavailableReason { get; }

        public long HandledCount { get; private set; }

        public long RejectedCount { get; private set; }

        public long MalformedCount { get; private set; }

        public long DroppedCount => _listener?.DroppedCount ?? 0;

        /// <summary>Newest entry last.</summary>
        public IReadOnlyList<RemoteLogEntry> Log => _log;

        /// <summary>Bumped whenever something new is logged, so views can refresh only when needed.</summary>
        public int Version { get; private set; }

        public IReadOnlyList<UdpPortStatus> Ports => _listener?.GetPortStatus() ?? (IReadOnlyList<UdpPortStatus>)Array.Empty<UdpPortStatus>();

        public static RemoteControl Create(
            string dataFolder,
            RangeSessionController session,
            ReviewController review,
            ReplayController replay,
            SessionHudView hud)
        {
            UdpSettingsLoadResult loaded = UdpListenerSettingsFile.Load(Path.Combine(dataFolder, UdpListenerSettingsFile.FileName));
            if (loaded.Settings == null)
            {
                Debug.LogWarning("UDP listener off: " + loaded.Problem);
                return new RemoteControl(null, false, loaded.Problem, session, review, replay, hud);
            }

            var listener = new UdpListenerService(loaded.Settings);
            listener.Start();
            var control = new RemoteControl(listener, loaded.Settings.SendReplies, null, session, review, replay, hud);
            foreach (UdpPortStatus port in listener.GetPortStatus())
            {
                if (port.Listening)
                {
                    Debug.Log($"UDP listener: port {port.Port} on {loaded.Settings.BindAddress}.");
                }
                else
                {
                    Debug.LogWarning($"UDP listener: port {port.Port} could not be opened ({port.Error}).");
                    control.Add(RemoteLogKind.Error, $"port {port.Port}", "could not open: " + port.Error);
                }
            }

            return control;
        }

        public void Tick()
        {
            if (_listener == null)
            {
                return;
            }

            while (_listener.TryTakeError(out string error))
            {
                Add(RemoteLogKind.Error, "listener", error);
            }

            _batch.Clear();
            _listener.Drain(_batch, MaxMessagesPerFrame);
            foreach (UdpDatagram datagram in _batch)
            {
                Handle(datagram);
            }
        }

        public void Dispose() => _listener?.Dispose();

        private void Handle(UdpDatagram datagram)
        {
            string source = $"port {datagram.LocalPort} from {datagram.Sender}";
            ParseResult parsed = RemoteMessageParser.Parse(datagram.Data, datagram.Data.Length);
            if (!parsed.Success)
            {
                MalformedCount++;
                Add(RemoteLogKind.Malformed, source, $"{Preview(datagram)}  ->  {parsed.Error}");
                Reply(datagram, "PR1;ERROR;" + parsed.Error);
                return;
            }

            RemoteCommand command = parsed.Command;
            string name = command.Type.ToString().ToUpperInvariant();
            string problem = Execute(command, datagram, out string detail);
            if (problem == null)
            {
                HandledCount++;
                Add(RemoteLogKind.Handled, source, string.IsNullOrEmpty(detail) ? name : $"{name}  {detail}");
                Reply(datagram, string.IsNullOrEmpty(detail) ? $"PR1;OK;{name}" : $"PR1;OK;{name};{detail}");
            }
            else
            {
                RejectedCount++;
                Add(RemoteLogKind.Rejected, source, $"{name}  ->  {problem}");
                Reply(datagram, $"PR1;ERROR;{name};{problem}");
            }
        }

        /// <summary>Applies a command; returns why it was refused, or null when it was carried out.</summary>
        private string Execute(RemoteCommand command, UdpDatagram datagram, out string detail)
        {
            detail = null;
            SessionState state = _session.Recorder.State;
            bool controlsSession = command.Type != RemoteCommandType.Ping && command.Type != RemoteCommandType.Note;
            if (controlsSession && _replay.IsActive)
            {
                return "a replay is open; exit it first";
            }

            switch (command.Type)
            {
                case RemoteCommandType.Start:
                    if (state == SessionState.Running || state == SessionState.Paused)
                    {
                        return "a session is already in progress";
                    }

                    _review.CloseReview();
                    _session.StartSession();
                    return _session.Recorder.State == SessionState.Running ? null : "the session could not start";

                case RemoteCommandType.Pause:
                    if (state != SessionState.Running)
                    {
                        return "no running session to pause";
                    }

                    _session.PauseSession();
                    return null;

                case RemoteCommandType.Resume:
                    if (state != SessionState.Paused)
                    {
                        return "the session is not paused";
                    }

                    _session.ResumeSession();
                    return null;

                case RemoteCommandType.End:
                    if (state != SessionState.Running && state != SessionState.Paused)
                    {
                        return "no session in progress";
                    }

                    _session.EndSession();
                    return null;

                case RemoteCommandType.Ping:
                    SessionRecorder recorder = _session.Recorder;
                    detail = string.Format(
                        CultureInfo.InvariantCulture,
                        "state={0};shots={1}/{2};score={3};remaining={4:0.0}",
                        recorder.State,
                        recorder.ShotCount,
                        recorder.Settings.MaxShots,
                        recorder.TotalScore,
                        recorder.RemainingSeconds);
                    return null;

                case RemoteCommandType.Note:
                    _hud.SetMessage($"Note from port {datagram.LocalPort}: {command.Text}");
                    detail = command.Text;
                    return null;

                default:
                    return "not supported";
            }
        }

        private void Reply(UdpDatagram datagram, string text)
        {
            if (_sendReplies)
            {
                _listener.Reply(datagram, text);
            }
        }

        private void Add(RemoteLogKind kind, string source, string text)
        {
            if (_log.Count == LogCapacity)
            {
                _log.RemoveAt(0);
            }

            _log.Add(new RemoteLogEntry(DateTime.UtcNow, kind, source, text));
            Version++;
        }

        private static string Preview(UdpDatagram datagram)
        {
            string text = System.Text.Encoding.UTF8.GetString(datagram.Data, 0, Math.Min(datagram.Data.Length, PreviewLength));
            var printable = new System.Text.StringBuilder(text.Length + 2);
            printable.Append('"');
            foreach (char c in text)
            {
                printable.Append(char.IsControl(c) ? '?' : c == '<' ? '(' : c == '>' ? ')' : c);
            }

            if (datagram.Data.Length > PreviewLength)
            {
                printable.Append("...");
            }

            return printable.Append('"').ToString();
        }
    }
}
