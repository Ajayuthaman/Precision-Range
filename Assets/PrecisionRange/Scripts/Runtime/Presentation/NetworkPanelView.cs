using System;
using System.Collections.Generic;
using System.Text;
using PrecisionRange.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Live view of the UDP listener, toggled with F2: port status, message counts, the latest messages, and the
    /// current frame time, which shows the game keeps running smoothly while packets arrive.
    /// </summary>
    public sealed class NetworkPanelView : MonoBehaviour
    {
        private const float RefreshInterval = 0.25f;
        private const int VisibleLogLines = 12;

        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _portsText;
        [SerializeField] private TMP_Text _countsText;
        [SerializeField] private TMP_Text _frameText;
        [SerializeField] private TMP_Text _logText;
        [SerializeField] private Button _closeButton;

        [SerializeField] private Color _listeningColor = new Color(0.36f, 0.8f, 0.6f);
        [SerializeField] private Color _problemColor = new Color(0.95f, 0.45f, 0.4f);
        [SerializeField] private Color _warningColor = new Color(0.95f, 0.75f, 0.35f);

        private readonly StringBuilder _builder = new StringBuilder(1024);
        private float _refreshTimer;
        private float _smoothedFrameTime = 1f / 60f;
        private float _worstFrameTime;
        private int _shownVersion = -1;

        public bool IsOpen => _root.activeSelf;

        public void Toggle() => _root.SetActive(!_root.activeSelf);

        public void Render(
            IReadOnlyList<UdpPortStatus> ports,
            string unavailableReason,
            long handled,
            long rejected,
            long malformed,
            long dropped,
            IReadOnlyList<RemoteLogEntry> log,
            int logVersion)
        {
            if (!IsOpen || _refreshTimer > 0f)
            {
                return;
            }

            _refreshTimer = RefreshInterval;
            RenderPorts(ports, unavailableReason);

            long received = 0;
            foreach (UdpPortStatus port in ports)
            {
                received += port.Received;
            }

            _countsText.text = $"Received {received}    Handled {handled}    Rejected {rejected}    Malformed {malformed}    Dropped {dropped}";
            _frameText.text = $"Frame time {_smoothedFrameTime * 1000f:0.0} ms ({1f / Mathf.Max(_smoothedFrameTime, 0.0001f):0} fps), worst {_worstFrameTime * 1000f:0} ms in the last moment";
            _worstFrameTime = 0f;

            if (logVersion != _shownVersion)
            {
                _shownVersion = logVersion;
                RenderLog(log);
            }
        }

        private void OnEnable() => _closeButton.onClick.AddListener(Close);

        private void OnDisable() => _closeButton.onClick.RemoveListener(Close);

        private void Close() => _root.SetActive(false);

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
            {
                Toggle();
                _refreshTimer = 0f;
            }

            float frameTime = Time.unscaledDeltaTime;
            _smoothedFrameTime = Mathf.Lerp(_smoothedFrameTime, frameTime, 0.1f);
            _worstFrameTime = Mathf.Max(_worstFrameTime, frameTime);
            _refreshTimer -= frameTime;
        }

        private void RenderPorts(IReadOnlyList<UdpPortStatus> ports, string unavailableReason)
        {
            _builder.Clear();
            if (!string.IsNullOrEmpty(unavailableReason))
            {
                _builder.Append(Colour(_problemColor, "Listener off: " + unavailableReason));
                _portsText.text = _builder.ToString();
                return;
            }

            foreach (UdpPortStatus port in ports)
            {
                string state = port.Listening ? Colour(_listeningColor, "listening") : Colour(_problemColor, "closed (" + port.Error + ")");
                _builder.Append("<b>").Append(port.Port).Append("</b>  ").Append(state).Append("   ").Append(port.Received).Append(" received\n");
            }

            _portsText.text = _builder.ToString().TrimEnd();
        }

        private void RenderLog(IReadOnlyList<RemoteLogEntry> log)
        {
            _builder.Clear();
            if (log.Count == 0)
            {
                _builder.Append("No messages yet. Send one with Tools\\Send-UdpMessage.ps1, for example:\n    .\\Send-UdpMessage.ps1 -Message \"PR1;PING\"");
            }

            for (int i = log.Count - 1, shown = 0; i >= 0 && shown < VisibleLogLines; i--, shown++)
            {
                RemoteLogEntry entry = log[i];
                // Received text is shown as plain text, never as rich-text tags.
                string line = $"{entry.TimeUtc.ToLocalTime():HH:mm:ss}  {entry.Source}  {entry.Text}".Replace('<', '(').Replace('>', ')');
                switch (entry.Kind)
                {
                    case RemoteLogKind.Handled:
                        _builder.Append(line);
                        break;
                    case RemoteLogKind.Rejected:
                        _builder.Append(Colour(_warningColor, line));
                        break;
                    default:
                        _builder.Append(Colour(_problemColor, line));
                        break;
                }

                _builder.Append('\n');
            }

            _logText.text = _builder.ToString().TrimEnd();
        }

        private static string Colour(Color color, string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
    }
}
