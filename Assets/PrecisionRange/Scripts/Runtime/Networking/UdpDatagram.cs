using System;
using System.Net;

namespace PrecisionRange.Networking
{
    /// <summary>One received UDP packet, copied off the receive thread.</summary>
    public sealed class UdpDatagram
    {
        public UdpDatagram(int localPort, IPEndPoint sender, byte[] data, DateTime receivedAtUtc)
        {
            LocalPort = localPort;
            Sender = sender;
            Data = data ?? Array.Empty<byte>();
            ReceivedAtUtc = receivedAtUtc;
        }

        /// <summary>The listener port the packet arrived on.</summary>
        public int LocalPort { get; }

        public IPEndPoint Sender { get; }

        public byte[] Data { get; }

        public DateTime ReceivedAtUtc { get; }
    }
}
