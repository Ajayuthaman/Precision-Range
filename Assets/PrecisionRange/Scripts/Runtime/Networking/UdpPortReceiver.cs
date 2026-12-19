using System;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace PrecisionRange.Networking
{
    /// <summary>
    /// Listens on one UDP port with its own background thread. The thread blocks in <c>Receive</c>, so waiting
    /// for packets never touches the Unity main thread; closing the socket wakes it up to stop.
    /// </summary>
    internal sealed class UdpPortReceiver
    {
        // Windows reports an earlier reply that could not be delivered as an error on the next Receive;
        // this socket option (SIO_UDP_CONNRESET) turns that off.
        private const int SioUdpConnReset = -1744830452;
        private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(1);

        private readonly Action<UdpDatagram> _onReceived;
        private readonly Action<int, string> _onError;
        private UdpClient _client;
        private Thread _thread;
        private volatile bool _stopping;

        public UdpPortReceiver(int port, Action<UdpDatagram> onReceived, Action<int, string> onError)
        {
            Port = port;
            _onReceived = onReceived ?? throw new ArgumentNullException(nameof(onReceived));
            _onError = onError ?? throw new ArgumentNullException(nameof(onError));
        }

        public int Port { get; }

        private volatile bool _isListening;

        public bool IsListening => _isListening;

        /// <summary>Why the port could not be opened; null while listening.</summary>
        public string StartError { get; private set; }

        public void Start(IPAddress address)
        {
            try
            {
                // Bind exclusively, so another program already using the port is reported instead of sharing it.
                _client = new UdpClient(AddressFamily.InterNetwork);
                _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    _client.Client.ExclusiveAddressUse = true;
                }

                _client.Client.Bind(new IPEndPoint(address, Port));
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    try
                    {
                        _client.Client.IOControl(SioUdpConnReset, new byte[] { 0, 0, 0, 0 }, null);
                    }
                    catch (Exception exception) when (exception is SocketException || exception is NotSupportedException || exception is PlatformNotSupportedException)
                    {
                        // Not fatal: a failed reply then shows up as one logged receive error.
                    }
                }
            }
            catch (SocketException exception)
            {
                _client?.Close();
                _client = null;
                StartError = exception.SocketErrorCode == SocketError.AddressAlreadyInUse
                    ? "port already in use"
                    : exception.Message;
                return;
            }

            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = $"UDP {Port}" };
            _isListening = true;
            _thread.Start();
        }

        /// <summary>Sends a reply from this port. Safe to call while the thread is waiting in Receive.</summary>
        public bool TrySend(byte[] data, IPEndPoint target)
        {
            UdpClient client = _client;
            if (client == null)
            {
                return false;
            }

            try
            {
                client.Send(data, data.Length, target);
                return true;
            }
            catch (Exception exception) when (exception is SocketException || exception is ObjectDisposedException)
            {
                return false;
            }
        }

        public void Stop()
        {
            if (_client == null)
            {
                return;
            }

            _stopping = true;
            _client.Close();
            _thread?.Join(StopTimeout);
            _client = null;
            _isListening = false;
        }

        private void ReceiveLoop()
        {
            while (!_stopping)
            {
                try
                {
                    var sender = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _client.Receive(ref sender);
                    _onReceived(new UdpDatagram(Port, sender, data, DateTime.UtcNow));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException exception)
                {
                    if (_stopping)
                    {
                        break;
                    }

                    // A bad packet or a transient network error must not end the listener.
                    _onError(Port, exception.Message);
                    Thread.Sleep(50);
                }
            }
        }
    }
}
