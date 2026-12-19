using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;

namespace PrecisionRange.Networking
{
    public sealed class UdpPortStatus
    {
        public UdpPortStatus(int port, bool listening, string error, long received)
        {
            Port = port;
            Listening = listening;
            Error = error;
            Received = received;
        }

        public int Port { get; }

        public bool Listening { get; }

        public string Error { get; }

        public long Received { get; }
    }

    /// <summary>
    /// Runs one <see cref="UdpPortReceiver"/> per configured port. Receive threads only copy packets into a
    /// thread-safe queue; the main thread takes them out with <see cref="Drain"/>, so nothing on the receive
    /// threads touches Unity objects. The queue is capped, so a flood of packets drops the excess instead of
    /// growing memory without limit.
    /// </summary>
    public sealed class UdpListenerService : IDisposable
    {
        public const int QueueLimit = 1000;

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly IPAddress _address;
        private readonly List<UdpPortReceiver> _receivers = new List<UdpPortReceiver>();
        private readonly ConcurrentQueue<UdpDatagram> _received = new ConcurrentQueue<UdpDatagram>();
        private readonly ConcurrentQueue<string> _errors = new ConcurrentQueue<string>();
        private readonly ConcurrentDictionary<int, long> _receivedByPort = new ConcurrentDictionary<int, long>();
        private int _queued;
        private long _dropped;
        private bool _started;

        public UdpListenerService(UdpListenerSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            IReadOnlyList<string> problems = settings.Validate();
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join("; ", problems), nameof(settings));
            }

            _address = IPAddress.Parse(settings.BindAddress);
            foreach (int port in settings.Ports)
            {
                _receivers.Add(new UdpPortReceiver(port, OnReceived, OnError));
            }
        }

        public bool IsRunning => _started;

        public long DroppedCount => Interlocked.Read(ref _dropped);

        public void Start()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            foreach (UdpPortReceiver receiver in _receivers)
            {
                receiver.Start(_address);
            }
        }

        public IReadOnlyList<UdpPortStatus> GetPortStatus()
        {
            var statuses = new List<UdpPortStatus>(_receivers.Count);
            foreach (UdpPortReceiver receiver in _receivers)
            {
                _receivedByPort.TryGetValue(receiver.Port, out long received);
                statuses.Add(new UdpPortStatus(receiver.Port, receiver.IsListening, receiver.StartError, received));
            }

            return statuses;
        }

        /// <summary>Moves up to <paramref name="max"/> received packets into <paramref name="into"/>, oldest first.</summary>
        public int Drain(List<UdpDatagram> into, int max)
        {
            int count = 0;
            while (count < max && _received.TryDequeue(out UdpDatagram datagram))
            {
                Interlocked.Decrement(ref _queued);
                into.Add(datagram);
                count++;
            }

            return count;
        }

        public bool TryTakeError(out string error) => _errors.TryDequeue(out error);

        /// <summary>Answers a packet from the port it arrived on.</summary>
        public bool Reply(UdpDatagram to, string text)
        {
            if (to == null || string.IsNullOrEmpty(text))
            {
                return false;
            }

            byte[] data = Utf8.GetBytes(text);
            foreach (UdpPortReceiver receiver in _receivers)
            {
                if (receiver.Port == to.LocalPort)
                {
                    return receiver.TrySend(data, to.Sender);
                }
            }

            return false;
        }

        public void Dispose()
        {
            if (!_started)
            {
                return;
            }

            foreach (UdpPortReceiver receiver in _receivers)
            {
                receiver.Stop();
            }

            while (_received.TryDequeue(out _))
            {
            }

            _started = false;
        }

        // Runs on a receive thread.
        private void OnReceived(UdpDatagram datagram)
        {
            _receivedByPort.AddOrUpdate(datagram.LocalPort, 1, (_, count) => count + 1);
            if (Interlocked.Increment(ref _queued) > QueueLimit)
            {
                Interlocked.Decrement(ref _queued);
                Interlocked.Increment(ref _dropped);
                return;
            }

            _received.Enqueue(datagram);
        }

        // Runs on a receive thread.
        private void OnError(int port, string message)
        {
            if (_errors.Count < 50)
            {
                _errors.Enqueue($"port {port}: {message}");
            }
        }
    }
}
