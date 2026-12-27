using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ForwardedHeadersValues = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class ForwardedHeadersExtensionsTests
{
    private static readonly Dictionary<string, string?> ValidConfiguration = new()
    {
        ["ForwardedHeadersAppSettings:KnownProxies:0"] = "10.0.0.10",
        ["ForwardedHeadersAppSettings:KnownNetworks:0"] = "10.0.0.0/8",
    };

    [Fact]
    public void AddConfiguredForwardedHeaders_ShouldBindSettings_WhenConfigurationIsValid()
    {
        // Arrange
        var builder = CreateBuilderWith(ValidConfiguration);

        // Act
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        // Assert
        var settings = app.Services.GetRequiredService<IOptions<ForwardedHeadersAppSettings>>().Value;
        Assert.Equal(["10.0.0.10"], settings.KnownProxies);
        Assert.Equal(["10.0.0.0/8"], settings.KnownNetworks);
    }

    [Fact]
    public void AddConfiguredForwardedHeaders_ShouldThrowOptionsValidationException_WhenConfigurationIsInvalid()
    {
        // Arrange
        var builder = CreateBuilderWith(new Dictionary<string, string?>
        {
            ["ForwardedHeadersAppSettings:KnownProxies:0"] = "not-an-ip",
        });

        // Act
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        // Assert
        Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<ForwardedHeadersAppSettings>>().Value);
    }

    [Fact]
    public void AddConfiguredForwardedHeaders_ShouldRegisterHeadersAndTrustedValues()
    {
        // Arrange
        var builder = CreateBuilderWith(ValidConfiguration);
        var defaults = new ForwardedHeadersOptions();

        // Act
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        // Assert
        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(
            ForwardedHeadersValues.XForwardedFor | ForwardedHeadersValues.XForwardedProto,
            options.ForwardedHeaders);
        Assert.Contains(IPAddress.Parse("10.0.0.10"), options.KnownProxies);
        Assert.Equal(defaults.KnownProxies.Count + 1, options.KnownProxies.Count);
        Assert.Equal(GetKnownNetworksCount(defaults) + 1, GetKnownNetworksCount(options));
    }

    [Fact]
    public void AddConfiguredForwardedHeaders_ShouldKeepBuiltInAllowlist_WhenSectionIsMissing()
    {
        // Arrange
        var builder = CreateBuilderWith();
        var defaults = new ForwardedHeadersOptions();

        // Act
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        // Assert
        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(defaults.KnownProxies.Count, options.KnownProxies.Count);
        Assert.Equal(GetKnownNetworksCount(defaults), GetKnownNetworksCount(options));
    }

    [Fact]
    public async Task ConfiguredForwardedHeaders_ShouldApplyHeaders_WhenProxyIsTrustedByAddress()
    {
        // Arrange
        var options = GetConfiguredOptions(ValidConfiguration);

        // Act
        var result = await InvokeAsync(options, "10.0.0.10");

        // Assert
        Assert.Equal("https", result.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), result.RemoteIpAddress);
    }

    [Fact]
    public async Task ConfiguredForwardedHeaders_ShouldApplyHeaders_WhenProxyIsTrustedByNetwork()
    {
        // Arrange
        var options = GetConfiguredOptions(new Dictionary<string, string?>
        {
            ["ForwardedHeadersAppSettings:KnownNetworks:0"] = "10.0.0.0/8",
        });

        // Act
        var result = await InvokeAsync(options, "10.20.30.40");

        // Assert
        Assert.Equal("https", result.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), result.RemoteIpAddress);
    }

    [Fact]
    public async Task ConfiguredForwardedHeaders_ShouldApplyHeaders_FromLoopback()
    {
        // Arrange
        var options = GetConfiguredOptions();

        // Act
        var result = await InvokeAsync(options, "127.0.0.1");

        // Assert
        Assert.Equal("https", result.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), result.RemoteIpAddress);
    }

    [Fact]
    public async Task ConfiguredForwardedHeaders_ShouldIgnoreHeaders_WhenProxyIsNotTrusted()
    {
        // Arrange
        var options = GetConfiguredOptions(ValidConfiguration);

        // Act
        var result = await InvokeAsync(options, "192.0.2.10");

        // Assert
        Assert.Equal("http", result.Scheme);
        Assert.Equal(IPAddress.Parse("192.0.2.10"), result.RemoteIpAddress);
    }

    [Fact]
    public void AddPermissiveForwardedHeaders_ShouldClearTrustedListsAndRegisterHeaders()
    {
        // Arrange
        var builder = CreateBuilderWith();

        // Act
        builder.AddPermissiveForwardedHeaders();
        using var app = builder.Build();

        // Assert
        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(
            ForwardedHeadersValues.XForwardedFor | ForwardedHeadersValues.XForwardedProto,
            options.ForwardedHeaders);
        Assert.Empty(options.KnownProxies);
        Assert.Equal(0, GetKnownNetworksCount(options));
    }

    [Fact]
    public async Task PermissiveForwardedHeaders_ShouldApplyHeaders_FromAnyAddress()
    {
        // Arrange
        var options = GetPermissiveOptions();

        // Act
        var result = await InvokeAsync(options, "192.0.2.10");

        // Assert
        Assert.Equal("https", result.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), result.RemoteIpAddress);
    }

    [Fact]
    public void UseConfiguredForwardedHeaders_ShouldNotThrow_WhenAddWasCalled()
    {
        // Arrange
        var builder = CreateBuilderWith(ValidConfiguration);
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        // Act & Assert
        Assert.Same(app, app.UseConfiguredForwardedHeaders());
    }

    [Fact]
    public async Task UseConfiguredForwardedHeaders_ShouldApplyHeadersBeforeNextMiddleware()
    {
        // Arrange
        var builder = CreateBuilderWith(ValidConfiguration);
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();
        app.UseConfiguredForwardedHeaders();

        string? scheme = null;
        IPAddress? remoteIpAddress = null;
        app.Run(context =>
        {
            scheme = context.Request.Scheme;
            remoteIpAddress = context.Connection.RemoteIpAddress;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext { RequestServices = app.Services };
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.10");
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        // Act
        await ((IApplicationBuilder)app).Build()(context);

        // Assert
        Assert.Equal("https", scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.7"), remoteIpAddress);
    }

    [Fact]
    public void UseConfiguredForwardedHeaders_ShouldThrowInvalidOperationException_WhenAddWasNotCalled()
    {
        // Arrange
        var builder = CreateBuilderWith();
        using var app = builder.Build();

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => app.UseConfiguredForwardedHeaders());
    }

    [Fact]
    public void UsePermissiveForwardedHeaders_ShouldNotThrow_WhenAddWasCalled()
    {
        // Arrange
        var builder = CreateBuilderWith();
        builder.AddPermissiveForwardedHeaders();
        using var app = builder.Build();

        // Act & Assert
        Assert.Same(app, app.UsePermissiveForwardedHeaders());
    }

    [Fact]
    public void UsePermissiveForwardedHeaders_ShouldThrowInvalidOperationException_WhenAddWasNotCalled()
    {
        // Arrange
        var builder = CreateBuilderWith();
        using var app = builder.Build();

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => app.UsePermissiveForwardedHeaders());
    }

    private static ForwardedHeadersOptions GetConfiguredOptions(
        Dictionary<string, string?>? configuration = null)
    {
        var builder = CreateBuilderWith(configuration);
        builder.AddConfiguredForwardedHeaders();
        using var app = builder.Build();

        return app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }

    private static ForwardedHeadersOptions GetPermissiveOptions()
    {
        var builder = CreateBuilderWith();
        builder.AddPermissiveForwardedHeaders();
        using var app = builder.Build();

        return app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }

    private static async Task<ForwardedRequestResult> InvokeAsync(
        ForwardedHeadersOptions options,
        string remoteIpAddress)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var builder = new ApplicationBuilder(services);
        builder.UseForwardedHeaders(options);

        var result = new ForwardedRequestResult();
        builder.Run(context =>
        {
            result.Scheme = context.Request.Scheme;
            result.RemoteIpAddress = context.Connection.RemoteIpAddress;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext { RequestServices = services };
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIpAddress);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        await builder.Build()(context);

        return result;
    }

    private static int GetKnownNetworksCount(ForwardedHeadersOptions options)
    {
#if NET10_0_OR_GREATER
        return options.KnownIPNetworks.Count;
#else
        return options.KnownNetworks.Count;
#endif
    }

    private static WebApplicationBuilder CreateBuilderWith(
        Dictionary<string, string?>? configuration = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        if (configuration is not null)
            builder.Configuration.AddInMemoryCollection(configuration);

        return builder;
    }

    private sealed class ForwardedRequestResult
    {
        public string Scheme { get; set; } = string.Empty;
        public IPAddress? RemoteIpAddress { get; set; }
    }
}
