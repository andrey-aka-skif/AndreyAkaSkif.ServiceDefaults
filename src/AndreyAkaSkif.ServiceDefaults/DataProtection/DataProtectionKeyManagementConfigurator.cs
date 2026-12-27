using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.DataProtection;

internal sealed class DataProtectionKeyManagementConfigurator(
    IOptions<DataProtectionAppSettings> settings,
    IHostEnvironment environment,
    ILoggerFactory loggerFactory) : IConfigureOptions<KeyManagementOptions>
{
    public void Configure(KeyManagementOptions options)
    {
        var keysPath = settings.Value.KeysPath;
        if (string.IsNullOrWhiteSpace(keysPath))
            return;

        var directory = new DirectoryInfo(DataProtectionPathResolver.Resolve(environment, keysPath));
        options.XmlRepository = new FileSystemXmlRepository(directory, loggerFactory);
    }
}
