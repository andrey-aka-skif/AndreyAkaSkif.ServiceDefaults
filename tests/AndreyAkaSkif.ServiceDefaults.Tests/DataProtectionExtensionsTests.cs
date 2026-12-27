using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class DataProtectionExtensionsTests
{
    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldPersistKeys_AndRestoreAcrossProviders()
    {
        // Arrange
        using var temp = new TempDirectory();
        var configuration = KeysPathConfiguration(temp.FullPath);

        var firstBuilder = CreateBuilder(Environments.Production, configuration);
        firstBuilder.AddConfiguredDataProtectionKeys("TestApp");
        using var firstApp = firstBuilder.Build();

        // Act
        var dataProtectionOptions = firstApp.Services
            .GetRequiredService<IOptions<Microsoft.AspNetCore.DataProtection.DataProtectionOptions>>()
            .Value;
        var firstProtector = firstApp.Services
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("TestPurpose");
        var protectedValue = firstProtector.Protect("secret");

        // Assert
        Assert.Equal("TestApp", dataProtectionOptions.ApplicationDiscriminator);
        Assert.Equal("secret", firstProtector.Unprotect(protectedValue));
        Assert.NotEmpty(Directory.GetFiles(temp.FullPath, "key-*.xml"));

        var secondBuilder = CreateBuilder(Environments.Production, configuration);
        secondBuilder.AddConfiguredDataProtectionKeys("TestApp");
        using var secondApp = secondBuilder.Build();
        var secondProtector = secondApp.Services
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("TestPurpose");

        Assert.Equal("secret", secondProtector.Unprotect(protectedValue));
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldReadKeysPathFromEnvironmentVariable()
    {
        // Arrange
        using var temp = new TempDirectory();
        const string variableName = "DataProtection__KeysPath";
        var previousValue = Environment.GetEnvironmentVariable(variableName);

        try
        {
            Environment.SetEnvironmentVariable(variableName, temp.FullPath);
            var builder = CreateBuilder(Environments.Production);
            builder.AddConfiguredDataProtectionKeys("TestApp");
            using var app = builder.Build();

            // Act
            var settings = app.Services
                .GetRequiredService<IOptions<DataProtectionAppSettings>>()
                .Value;

            // Assert
            Assert.Equal(temp.FullPath, settings.KeysPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variableName, previousValue);
        }
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldResolveRelativeKeysPathFromContentRoot()
    {
        // Arrange
        using var temp = new TempDirectory();
        var keysDirectory = Directory.CreateDirectory(Path.Combine(temp.FullPath, "keys"));
        var builder = CreateBuilder(
            Environments.Production,
            KeysPathConfiguration("keys"),
            temp.FullPath);
        builder.AddConfiguredDataProtectionKeys("TestApp");
        using var app = builder.Build();

        // Act
        var protector = app.Services
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("TestPurpose");
        var protectedValue = protector.Protect("secret");

        // Assert
        Assert.Equal("secret", protector.Unprotect(protectedValue));
        Assert.NotEmpty(Directory.GetFiles(keysDirectory.FullName, "key-*.xml"));
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldFailOutsideDevelopment_WhenKeysPathIsMissing()
    {
        // Arrange
        var builder = CreateBuilder(Environments.Production);
        builder.AddConfiguredDataProtectionKeys("TestApp");
        using var app = builder.Build();

        // Act
        var exception = Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<DataProtectionAppSettings>>().Value);

        // Assert
        Assert.Contains("DataProtection:KeysPath", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldAllowMissingKeysPathInDevelopment()
    {
        // Arrange
        var builder = CreateBuilder(Environments.Development);
        builder.AddConfiguredDataProtectionKeys("TestApp");
        using var app = builder.Build();

        // Act
        var settings = app.Services.GetRequiredService<IOptions<DataProtectionAppSettings>>().Value;

        // Assert
        Assert.Equal(string.Empty, settings.KeysPath);
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldAllowMissingKeysPathInProduction_WhenRequirementIsDisabled()
    {
        // Arrange
        var builder = CreateBuilder(Environments.Production);
        builder.AddConfiguredDataProtectionKeys("TestApp", requireKeysPath: false);
        using var app = builder.Build();

        // Act
        var settings = app.Services.GetRequiredService<IOptions<DataProtectionAppSettings>>().Value;

        // Assert
        Assert.Equal(string.Empty, settings.KeysPath);
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldFail_WhenKeysPathDoesNotExist()
    {
        // Arrange
        using var temp = new TempDirectory();
        var missingPath = Path.Combine(temp.FullPath, "missing");
        var builder = CreateBuilder(Environments.Production, KeysPathConfiguration(missingPath));
        builder.AddConfiguredDataProtectionKeys("TestApp");
        using var app = builder.Build();

        // Act
        var exception = Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<DataProtectionAppSettings>>().Value);

        // Assert
        Assert.Contains("DataProtection:KeysPath", exception.Message, StringComparison.Ordinal);
        Assert.Contains(missingPath, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddConfiguredDataProtectionKeys_ShouldFail_WhenKeysPathIsFile()
    {
        // Arrange
        using var temp = new TempDirectory();
        var filePath = Path.Combine(temp.FullPath, "keys.txt");
        File.WriteAllText(filePath, "not a directory");
        var builder = CreateBuilder(Environments.Development, KeysPathConfiguration(filePath));
        builder.AddConfiguredDataProtectionKeys("TestApp");
        using var app = builder.Build();

        // Act
        var exception = Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<DataProtectionAppSettings>>().Value);

        // Assert
        Assert.Contains("DataProtection:KeysPath", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AddConfiguredDataProtectionKeys_ShouldThrowArgumentException_WhenApplicationNameIsBlank(
        string applicationName)
    {
        // Arrange
        var builder = CreateBuilder(Environments.Development);

        // Act & Assert
        Assert.Throws<ArgumentException>(
            () => builder.AddConfiguredDataProtectionKeys(applicationName));
    }

    private static Dictionary<string, string?> KeysPathConfiguration(string keysPath)
        => new() { ["DataProtection:KeysPath"] = keysPath };

    private static WebApplicationBuilder CreateBuilder(
        string environmentName,
        Dictionary<string, string?>? configuration = null,
        string? contentRootPath = null)
    {
        var options = contentRootPath is null
            ? new WebApplicationOptions { EnvironmentName = environmentName }
            : new WebApplicationOptions { EnvironmentName = environmentName, ContentRootPath = contentRootPath };

        var builder = WebApplication.CreateBuilder(options);
        if (configuration is not null)
            builder.Configuration.AddInMemoryCollection(configuration);

        return builder;
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            FullPath = Path.Combine(
                Path.GetTempPath(),
                $"ServiceDefaults.DataProtection.Tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(FullPath);
        }

        public string FullPath { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(FullPath, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
