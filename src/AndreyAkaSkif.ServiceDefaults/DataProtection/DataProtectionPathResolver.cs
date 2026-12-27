using Microsoft.Extensions.Hosting;

namespace AndreyAkaSkif.ServiceDefaults.DataProtection;

/// <summary>
/// Приводит путь к каталогу ключей Data Protection к полному пути
/// </summary>
internal static class DataProtectionPathResolver
{
    internal static string Resolve(IHostEnvironment environment, string keysPath)
        => Path.IsPathFullyQualified(keysPath)
            ? Path.GetFullPath(keysPath)
            : Path.GetFullPath(keysPath, environment.ContentRootPath);
}
