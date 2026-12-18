using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace PrecisionRange.Networking
{
    /// <summary>
    /// UDP listener settings, read from <c>network.json</c> in the player's data folder. The file is created with
    /// these defaults on first run and can be edited without opening Unity.
    /// </summary>
    [Serializable]
    public sealed class UdpListenerSettings
    {
        public const int MaxPorts = 8;

        public bool Enabled = true;

        /// <summary>127.0.0.1 accepts messages from this computer only; 0.0.0.0 accepts them from the network.</summary>
        public string BindAddress = "127.0.0.1";

        public int[] Ports = { 5005, 5006, 5007 };

        /// <summary>Answer every message with PR1;OK;... or PR1;ERROR;... so a sender can see what happened.</summary>
        public bool SendReplies = true;

        public IReadOnlyList<string> Validate()
        {
            var problems = new List<string>();
            if (!IPAddress.TryParse(BindAddress ?? string.Empty, out _))
            {
                problems.Add($"BindAddress '{BindAddress}' is not an IP address");
            }

            if (Ports == null || Ports.Length == 0)
            {
                problems.Add("Ports is empty");
                return problems;
            }

            if (Ports.Length > MaxPorts)
            {
                problems.Add($"at most {MaxPorts} ports are allowed");
            }

            foreach (int port in Ports.Where(port => port < 1024 || port > 65535))
            {
                problems.Add($"port {port} is outside 1024-65535");
            }

            if (Ports.Distinct().Count() != Ports.Length)
            {
                problems.Add("Ports contains duplicates");
            }

            return problems;
        }
    }
}
