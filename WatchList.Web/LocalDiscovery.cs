using System.Net;
using System.Net.Sockets;
using Makaretu.Dns;

namespace WatchList.Web;

internal sealed class LocalDiscovery(MulticastService multicast, ServiceDiscovery discovery) : IDisposable
{
    public const string HostName = "watchlist.local";
    private ServiceProfile? _profile;

    public static LocalDiscovery? Start(IPAddress address, ushort port, bool useHttps, ILogger logger)
    {
        var multicast = new MulticastService(interfaces => interfaces.Where(network =>
            network.GetIPProperties().UnicastAddresses.Any(binding => binding.Address.Equals(address))));
        multicast.UseIpv6 = false;
        var discovery = new ServiceDiscovery(multicast);
        var registration = new LocalDiscovery(multicast, discovery);
        try
        {
            multicast.Start();
            var scheme = useHttps ? "https" : "http";
            var profile = new ServiceProfile("WatchList", $"_{scheme}._tcp", port, [address])
                          {
                              HostName = HostName
                          };
            if (!discovery.Probe(profile))
            {
                discovery.Advertise(profile);
                registration._profile = profile;
                discovery.Announce(profile);
                logger.LogInformation("Advertising {Scheme}://{HostName}:{Port}/ on the local network.", scheme, HostName, port);
                return registration;
            }

            logger.LogWarning("{HostName} is already in use.", HostName);
        }
        catch (SocketException exception)
        {
            logger.LogWarning(exception, "Local discovery is unavailable.");
        }

        registration.Dispose();
        return null;
    }

    public void Dispose()
    {
        try
        {
            if (_profile is not null)
                discovery.Unadvertise(_profile);
        }
        finally
        {
            discovery.Dispose();
            multicast.Dispose();
        }
    }
}
