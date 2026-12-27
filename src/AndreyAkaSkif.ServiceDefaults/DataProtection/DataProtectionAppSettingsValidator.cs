using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.DataProtection;

internal sealed class DataProtectionAppSettingsValidator(
    IHostEnvironment environment,
    DataProtectionRecipeOptions recipeOptions) : IValidateOptions<DataProtectionAppSettings>
{
    public ValidateOptionsResult Validate(string? name, DataProtectionAppSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var keysPath = options.KeysPath;

        if (string.IsNullOrWhiteSpace(keysPath))
        {
            if (recipeOptions.RequireKeysPath && !environment.IsDevelopment())
                failures.Add(
                    $"Требуется {DataProtectionDefaults.SectionName}:{nameof(DataProtectionAppSettings.KeysPath)} " +
                    $"вне среды {Environments.Development}: без постоянного каталога ключи Data Protection " +
                    "теряются при перезапуске. Для CLI-сценария отключите требование параметром " +
                    "requireKeysPath: false");
        }
        else
        {
            var resolvedPath = DataProtectionPathResolver.Resolve(environment, keysPath);
            if (!Directory.Exists(resolvedPath))
                failures.Add(
                    $"Каталог ключей Data Protection {DataProtectionDefaults.SectionName}:" +
                    $"{nameof(DataProtectionAppSettings.KeysPath)} '{keysPath}' не найден: '{resolvedPath}'");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
