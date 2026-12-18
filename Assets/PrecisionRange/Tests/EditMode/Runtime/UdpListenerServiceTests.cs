using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;
using PrecisionRange.Networking;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class UdpListenerServiceTests
    {
        private readonly List<UdpListenerService> _services = new List<UdpListenerService>();
        private readonly List<UdpClient> _clients = new List<UdpClient>();

        [TearDown]
        public void TearDown()
        {
            _services.ForEach(service => service.Dispose());
            _clients.ForEach(client => client.Close());
            _services.Clear();
            _clients.Clear();
        }

        [Test]
        public void Settings_DefaultsAreValid()
        {
            Assert.That(new UdpListenerSettings().Validate(), Is.Empty);
        }

        [Test]
        public void Settings_RejectBadValues()
        {
            var settings = new UdpListenerSettings { BindAddress = "nowhere", Ports = new[] { 80, 6000, 6000 } };

            Assert.That(settings.Validate().Count, Is.EqualTo(3));
        }

        [Test]
        public void ReceivesOnEveryConfiguredPort()
        {
            int[] ports = FreePorts(3);
            UdpListenerService service = StartService(ports);

            foreach (int port in ports)
            {
                Send(port, "PR1;PING;" + port);
            }

            List<UdpDatagram> received = DrainUntil(service, 3);

            Assert.That(received.Select(datagram => datagram.LocalPort), Is.EquivalentTo(ports));
            Assert.That(service.GetPortStatus().All(status => status.Listening && status.Received == 1), Is.True);
        }

        [Test]
        public void Reply_ReachesTheSender()
        {
            int[] ports = FreePorts(1);
            UdpListenerService service = StartService(ports);
            UdpClient client = NewClient();
            client.Client.ReceiveTimeout = 2000;
            byte[] ping = Encoding.UTF8.GetBytes("PR1;PING");
            client.Send(ping, ping.Length, new IPEndPoint(IPAddress.Loopback, ports[0]));

            UdpDatagram datagram = DrainUntil(service, 1)[0];
            Assert.That(service.Reply(datagram, "PR1;OK;PING"), Is.True);

            var from = new IPEndPoint(IPAddress.Any, 0);
            Assert.That(Encoding.UTF8.GetString(client.Receive(ref from)), Is.EqualTo("PR1;OK;PING"));
        }

        [Test]
        public void PortInUse_IsReportedAndOtherPortsStillListen()
        {
            int[] ports = FreePorts(2);
            UdpClient blocker = NewClient(ports[0]);
            UdpListenerService service = StartService(ports);

            IReadOnlyList<UdpPortStatus> status = service.GetPortStatus();

            Assert.That(blocker.Client.IsBound, Is.True);
            Assert.That(status[0].Listening, Is.False);
            Assert.That(status[0].Error, Is.Not.Null.And.Not.Empty);
            Assert.That(status[1].Listening, Is.True);
        }

        [Test]
        public void Dispose_ReleasesThePorts()
        {
            int[] ports = FreePorts(2);
            StartService(ports).Dispose();

            UdpListenerService again = StartService(ports);

            Assert.That(again.GetPortStatus().All(status => status.Listening), Is.True);
        }

        [Test]
        public void Flood_IsCappedAndCounted()
        {
            int[] ports = FreePorts(1);
            UdpListenerService service = StartService(ports);
            UdpClient client = NewClient();
            byte[] data = Encoding.UTF8.GetBytes("PR1;PING");
            var target = new IPEndPoint(IPAddress.Loopback, ports[0]);
            const int sent = UdpListenerService.QueueLimit + 300;
            for (int i = 0; i < sent; i++)
            {
                client.Send(data, data.Length, target);
            }

            var timer = Stopwatch.StartNew();
            while (service.GetPortStatus()[0].Received < sent && timer.ElapsedMilliseconds < 3000)
            {
                Thread.Sleep(10);
            }

            var drained = new List<UdpDatagram>();
            service.Drain(drained, int.MaxValue);

            // The local socket buffer may itself drop a few packets, so check the cap rather than exact totals.
            Assert.That(drained.Count, Is.LessThanOrEqualTo(UdpListenerService.QueueLimit));
            Assert.That(drained.Count + service.DroppedCount, Is.EqualTo(service.GetPortStatus()[0].Received));
        }

        [Test]
        public void Drain_TakesAtMostTheRequestedNumber()
        {
            int[] ports = FreePorts(1);
            UdpListenerService service = StartService(ports);
            for (int i = 0; i < 5; i++)
            {
                Send(ports[0], "PR1;PING");
            }

            var timer = Stopwatch.StartNew();
            while (service.GetPortStatus()[0].Received < 5 && timer.ElapsedMilliseconds < 2000)
            {
                Thread.Sleep(5);
            }

            var batch = new List<UdpDatagram>();
            Assert.That(service.Drain(batch, 2), Is.EqualTo(2));
            Assert.That(service.Drain(batch, 10), Is.EqualTo(3));
        }

        private UdpListenerService StartService(int[] ports)
        {
            var service = new UdpListenerService(new UdpListenerSettings { BindAddress = "127.0.0.1", Ports = ports });
            _services.Add(service);
            service.Start();
            return service;
        }

        private UdpClient NewClient(int port = 0)
        {
            var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            _clients.Add(client);
            return client;
        }

        private void Send(int port, string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            NewClient().Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, port));
        }

        private static List<UdpDatagram> DrainUntil(UdpListenerService service, int count)
        {
            var received = new List<UdpDatagram>();
            var timer = Stopwatch.StartNew();
            while (received.Count < count && timer.ElapsedMilliseconds < 3000)
            {
                service.Drain(received, 64);
                Thread.Sleep(5);
            }

            return received;
        }

        private static int[] FreePorts(int count)
        {
            // Ask the system for free ports, then release them for the listener to take.
            var holders = new List<UdpClient>();
            try
            {
                var ports = new List<int>();
                while (ports.Count < count)
                {
                    var holder = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                    holders.Add(holder);
                    int port = ((IPEndPoint)holder.Client.LocalEndPoint).Port;
                    if (port >= 1024)
                    {
                        ports.Add(port);
                    }
                }

                return ports.ToArray();
            }
            finally
            {
                holders.ForEach(holder => holder.Close());
            }
        }
    }
}
