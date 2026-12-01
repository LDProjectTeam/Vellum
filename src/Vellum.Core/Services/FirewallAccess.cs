using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Vellum.Core.Services
{
    /// <summary>
    /// Read-only view of Windows Firewall rules.
    ///
    /// Windows shows the "allow public and private networks" popup for every executable
    /// path that has no inbound program rule, even when a port-only rule already allows
    /// the traffic. The popup cannot be suppressed from user code without administrator
    /// rights, so the downloader checks this class first and falls back to a loopback-only
    /// listener with DHT disabled when no rule is present. That mode cannot trigger the
    /// popup. The setup adds program-scoped rules so installed copies keep full peer
    /// discovery and incoming connections.
    /// </summary>
    internal static class FirewallAccess
    {
        private const int RuleDirectionInbound = 1;   // NET_FW_RULE_DIR_IN
        private const int RuleActionAllow = 1;        // NET_FW_ACTION_ALLOW
        private const int ProtocolTcp = 6;            // NET_FW_IP_PROTOCOL_TCP
        private const int ProtocolUdp = 17;           // NET_FW_IP_PROTOCOL_UDP
        private const int ProtocolAny = 256;          // NET_FW_IP_PROTOCOL_ANY

        /// <summary>
        /// True when an enabled inbound allow rule for <paramref name="exePath"/> covers
        /// <paramref name="port"/> on at least one of the currently active network profiles.
        /// Both TCP and UDP must be covered, because the torrent engine listens on both.
        /// </summary>
        public static bool IsIncomingAllowed(string exePath, int port)
        {
            if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(exePath) || port <= 0)
                return false;

            try
            {
                var policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (policyType == null)
                    return false;

                var policyObject = Activator.CreateInstance(policyType);
                if (policyObject == null)
                    return false;

                try
                {
                    dynamic policy = policyObject;
                    var currentProfiles = (int)policy.CurrentProfileTypes;
                    if (currentProfiles == 0)
                        return false;

                    var tcpAllowed = false;
                    var udpAllowed = false;

                    foreach (dynamic rule in policy.Rules)
                    {
                        try
                        {
                            var info = new FirewallRuleInfo(
                                (string?)rule.ApplicationName,
                                (int)rule.Direction,
                                (int)rule.Action,
                                (bool)rule.Enabled,
                                (int)rule.Profiles,
                                (int)rule.Protocol,
                                (string?)rule.LocalPorts);

                            if (!Matches(info, exePath, port, currentProfiles))
                                continue;

                            if (info.Protocol is ProtocolTcp or ProtocolAny)
                                tcpAllowed = true;
                            if (info.Protocol is ProtocolUdp or ProtocolAny)
                                udpAllowed = true;

                            if (tcpAllowed && udpAllowed)
                                return true;
                        }
                        catch
                        {
                            // Some rule types (for example ICMP) do not expose every property.
                        }
                    }

                    return false;
                }
                finally
                {
                    try
                    {
                        if (Marshal.IsComObject(policyObject))
                            Marshal.FinalReleaseComObject(policyObject);
                    }
                    catch
                    {
                        // Best effort only.
                    }
                }
            }
            catch
            {
                // COM or the firewall service is unavailable. Treat the engine as
                // unauthorized so it starts in outgoing-only mode instead of risking
                // an interactive firewall popup.
                return false;
            }
        }

        internal static bool Matches(FirewallRuleInfo rule, string exePath, int port, int currentProfiles)
        {
            if (!rule.Enabled || rule.Direction != RuleDirectionInbound || rule.Action != RuleActionAllow)
                return false;
            if (rule.Profiles == 0 || (rule.Profiles & currentProfiles) == 0)
                return false;
            if (string.IsNullOrWhiteSpace(rule.ApplicationName))
                return false;
            if (!string.Equals(NormalizePath(rule.ApplicationName), NormalizePath(exePath),
                    StringComparison.OrdinalIgnoreCase))
                return false;
            if (rule.Protocol is not (ProtocolTcp or ProtocolUdp or ProtocolAny))
                return false;

            return PortCovers(rule.LocalPorts, port);
        }

        private static string NormalizePath(string path)
        {
            var trimmed = path.Trim().Trim('"');
            try
            {
                return Path.GetFullPath(trimmed);
            }
            catch
            {
                return trimmed;
            }
        }

        private static bool PortCovers(string? localPorts, int port)
        {
            if (string.IsNullOrWhiteSpace(localPorts))
                return true;

            var value = localPorts.Trim();
            if (value == "*" || value.Equals("Any", StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var token in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token == "*")
                    return true;

                var dash = token.IndexOf('-');
                if (dash < 0)
                {
                    if (int.TryParse(token, out var single) && single == port)
                        return true;
                }
                else if (int.TryParse(token.AsSpan(0, dash), out var from) &&
                         int.TryParse(token.AsSpan(dash + 1), out var to) &&
                         port >= from && port <= to)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal readonly record struct FirewallRuleInfo(
        string? ApplicationName,
        int Direction,
        int Action,
        bool Enabled,
        int Profiles,
        int Protocol,
        string? LocalPorts);
}
