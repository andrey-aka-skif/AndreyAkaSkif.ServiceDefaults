using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.ForwardedHeaders;

internal sealed class ForwardedHeadersAppSettingsValidator : IValidateOptions<ForwardedHeadersAppSettings>
{
    public ValidateOptionsResult Validate(string? name, ForwardedHeadersAppSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        foreach (var proxy in options.KnownProxies ?? [])
        {
            if (!ForwardedHeadersValueParser.TryParseProxy(proxy, out _))
                failures.Add(
                    $"Некорректный IP-адрес в {nameof(ForwardedHeadersAppSettings)}:" +
                    $"{nameof(ForwardedHeadersAppSettings.KnownProxies)}: '{proxy}'");
        }

        foreach (var network in options.KnownNetworks ?? [])
        {
            if (!ForwardedHeadersValueParser.TryParseNetwork(network, out _, out _))
                failures.Add(
                    $"Некорректная сеть в {nameof(ForwardedHeadersAppSettings)}:" +
                    $"{nameof(ForwardedHeadersAppSettings.KnownNetworks)}: '{network}'. " +
                    "Ожидается адрес и длина префикса через слеш, например 10.0.0.0/8");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
