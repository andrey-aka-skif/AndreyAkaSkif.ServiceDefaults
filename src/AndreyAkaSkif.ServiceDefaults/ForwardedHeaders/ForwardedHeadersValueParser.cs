using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace AndreyAkaSkif.ServiceDefaults.ForwardedHeaders;

/// <summary>
/// Разбирает адреса прокси и сети в формате CIDR из настроек forwarded headers
/// </summary>
internal static class ForwardedHeadersValueParser
{
    internal static bool TryParseProxy(string? value, out IPAddress address)
    {
        address = IPAddress.None;

        if (string.IsNullOrWhiteSpace(value) || value.Contains('/'))
            return false;

        return TryParseAddress(value, out address);
    }

    internal static bool TryParseNetwork(string? value, out IPAddress address, out int prefixLength)
    {
        address = IPAddress.None;
        prefixLength = 0;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var slashIndex = value.IndexOf('/');
        if (slashIndex <= 0 || slashIndex != value.LastIndexOf('/'))
            return false;

        var addressPart = value[..slashIndex];
        var prefixPart = value[(slashIndex + 1)..];

        if (!TryParseAddress(addressPart, out address))
            return false;

        if (!int.TryParse(
                prefixPart,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedPrefix))
            return false;

        var maxPrefixLength = address.AddressFamily switch
        {
            AddressFamily.InterNetwork => 32,
            AddressFamily.InterNetworkV6 => 128,
            _ => -1,
        };

        if (maxPrefixLength < 0 || parsedPrefix > maxPrefixLength)
            return false;

        prefixLength = parsedPrefix;
        return true;
    }

    private static bool TryParseAddress(string value, out IPAddress address)
    {
        address = IPAddress.None;

        if (!IPAddress.TryParse(value, out var parsed))
            return false;

        if (parsed.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
            return false;

        address = parsed;
        return true;
    }
}
