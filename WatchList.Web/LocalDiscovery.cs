using System.Net;
using System.Net.Sockets;
using Makaretu.Dns;

namespace WatchList.Web;

internal sealed class LocalDiscovery(MulticastService multicast, ServiceDiscovery discovery) : IDisposable
{
    public const string HostName = "watchlist.local";
    private ServiceProfile? _profile;

    public static LocalDiscovery? Start(IPAddress address, ushort port, uint interfaceIndex, ILogger logger)
    {
        var multicast = new MulticastService(interfaces => interfaces.Where(network =>
            network.GetIPProperties().GetIPv4Properties()?.Index == interfaceIndex));
        multicast.UseIpv6 = false;
        var discovery = new ServiceDiscovery(multicast);
        var registration = new LocalDiscovery(multicast, discovery);
        try
        {
            multicast.Start();
            var profile = new ServiceProfile("WatchList", "_http._tcp", port, [address])
                          {
                              HostName = HostName
                          };
            if (!discovery.Probe(profile))
            {
                discovery.Advertise(profile);
                registration._profile = profile;
                discovery.Announce(profile);
                logger.LogInformation("Advertising http://{HostName}:{Port}/ on the local network.", HostName, port);
                return registration;
            }

            logger.LogWarning("{HostName} is already in use. Open WatchList using its IP address.", HostName);
        }
        catch (SocketException exception)
        {
            logger.LogWarning(exception, "Local discovery is unavailable. Open WatchList using its IP address.");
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
