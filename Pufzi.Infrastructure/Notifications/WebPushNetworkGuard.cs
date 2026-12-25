using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Pufzi.Infrastructure.Notifications;

internal static class WebPushNetworkGuard
{
    private static readonly IPNetwork[] BlockedIpv4Networks =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.0.2.0/24"),
        IPNetwork.Parse("192.88.99.0/24"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("198.51.100.0/24"),
        IPNetwork.Parse("203.0.113.0/24"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("240.0.0.0/4")
    ];

    private static readonly IPNetwork GlobalIpv6Network =
        IPNetwork.Parse("2000::/3");

    private static readonly IPNetwork[] BlockedIpv6Networks =
    [
        IPNetwork.Parse("2001::/23"),
        IPNetwork.Parse("2001:db8::/32"),
        IPNetwork.Parse("2002::/16"),
        IPNetwork.Parse("3fff::/20")
    ];

    public static bool IsPublicAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily ==
            AddressFamily.InterNetwork)
        {
            return !BlockedIpv4Networks.Any(
                network => network.Contains(address));
        }

        if (address.AddressFamily ==
            AddressFamily.InterNetworkV6)
        {
            return
                GlobalIpv6Network.Contains(address) &&
                !BlockedIpv6Networks.Any(
                    network => network.Contains(address));
        }

        return false;
    }

    public static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var endpoint = context.DnsEndPoint;

        if (endpoint.Port != 443 ||
            !WebPushInputValidator.IsAllowedEndpoint(
                context.InitialRequestMessage
                    .RequestUri?.AbsoluteUri))
        {
            throw new HttpRequestException(
                "Web Push destination is not allowed.");
        }

        var addresses =
            await Dns.GetHostAddressesAsync(
                endpoint.Host,
                cancellationToken);

        if (addresses.Length == 0 ||
            addresses.Any(
                address => !IsPublicAddress(address)))
        {
            throw new HttpRequestException(
                "Web Push destination resolved to an invalid IP address.");
        }

        var socket = new Socket(
            SocketType.Stream,
            ProtocolType.Tcp)
        {
            NoDelay = true
        };

        try
        {
            await socket.ConnectAsync(
                addresses,
                endpoint.Port,
                cancellationToken);

            return new NetworkStream(
                socket,
                ownsSocket: true);
        }
        catch
        {
            socket.Dispose();

            throw;
        }
    }
}