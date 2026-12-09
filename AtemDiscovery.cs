using System.Net;
using System.Net.Sockets;
using Zeroconf;

namespace ATEMController;

internal sealed record DiscoveredDevice(string Name, string Address)
{
    public override string ToString() => $"{Name} ({Address})";
}

internal static class AtemDiscovery
{
    public static async Task<IReadOnlyList<DiscoveredDevice>> FindAsync(
        string unknownName, CancellationToken cancellationToken)
    {
        var hosts = await ZeroconfResolver.ResolveAsync(
            "_blackmagic._tcp.local.",
            scanTime: TimeSpan.FromSeconds(4),
            cancellationToken: cancellationToken);

        return GetCandidates(hosts, unknownName);
    }

    internal static IReadOnlyList<DiscoveredDevice> GetCandidates(
        IEnumerable<IZeroconfHost> hosts, string unknownName)
    {
        return hosts
            .SelectMany(host => host.IPAddresses
                .Where(address => IPAddress.TryParse(address, out var ip)
                    && ip.AddressFamily == AddressFamily.InterNetwork
                    && !IPAddress.IsLoopback(ip)
                    && !ip.Equals(IPAddress.Any)
                    && !ip.Equals(IPAddress.Broadcast)
                    && ip.GetAddressBytes()[0] < 224)
                .Select(address => new DiscoveredDevice(
                    string.IsNullOrWhiteSpace(host.DisplayName) ? unknownName : host.DisplayName,
                    address)))
            .DistinctBy(device => device.Address)
            .OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(device => device.Address, StringComparer.Ordinal)
            .ToArray();
    }
}
