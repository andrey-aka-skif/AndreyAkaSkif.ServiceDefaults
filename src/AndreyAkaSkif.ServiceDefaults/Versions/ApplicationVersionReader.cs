using System.Reflection;
using Microsoft.Extensions.Hosting;

namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Читает версию сборки приложения
/// </summary>
/// <remarks>
/// Версия берётся из <see cref="AssemblyInformationalVersionAttribute"/> сборки
/// приложения, имя которой задано в <see cref="IHostEnvironment.ApplicationName"/>.
/// <see cref="Assembly.GetEntryAssembly"/> не используется: при генерации документа
/// OpenAPI входной сборкой оказывается служебная сборка инструмента.
/// </remarks>
internal static class ApplicationVersionReader
{
    public static string? ReadFullVersion(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        try
        {
            var assemblyName = new AssemblyName(environment.ApplicationName);
            var assembly = Assembly.Load(assemblyName);

            return ReadFullVersion(assembly);
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            FileLoadException or
            FileNotFoundException or
            BadImageFormatException)
        {
            return null;
        }
    }

    internal static string? ReadFullVersion(Assembly assembly)
        => assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
}
