using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class VersionsEndpointIntegrationTests
{
    [Fact]
    public async Task MapVersionsEndpoint_ShouldServeAnonymousVersions_UnderPathBase()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = CreateBuilder(requireAuthorization: true);
        builder.AddVersionsEndpoint();
        builder.Services.AddScoped<IVersionComponentSource>(_ => new DelegateVersionSource(
            "demo",
            (context, _) => Task.FromResult<VersionComponent?>(
                new VersionComponent(
                    "1.2.3+abc",
                    new Dictionary<string, string?>
                    {
                        ["pathBase"] = context.Request.PathBase.ToString(),
                    }))));
        builder.Services.AddScoped<IVersionComponentSource>(_ => new DelegateVersionSource(
            "failing",
            async (_, _) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("Источник недоступен");
            }));
        await using var app = builder.Build();

        app.UsePathBase("/api");
        app.UseAuthorization();
        app.MapVersionsEndpoint();

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            // Act
            using var response = await client.GetAsync("/api/versions", cancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var payload = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken);
            var root = payload!.RootElement;
            var expectedVersion = typeof(VersionsEndpointIntegrationTests).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;

            Assert.Equal(expectedVersion, root.GetProperty("server").GetProperty("fullVersion").GetString());
            Assert.Equal(
                "1.2.3",
                root.GetProperty("components").GetProperty("demo").GetProperty("version").GetString());
            Assert.Equal(
                "1.2.3+abc",
                root.GetProperty("components").GetProperty("demo").GetProperty("fullVersion").GetString());
            Assert.Equal(
                "/api",
                root.GetProperty("components")
                    .GetProperty("demo")
                    .GetProperty("details")
                    .GetProperty("pathBase")
                    .GetString());
            Assert.Equal(
                JsonValueKind.Null,
                root.GetProperty("components").GetProperty("failing").ValueKind);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task MapVersionsEndpoint_ShouldCancelSources_WhenClientAbortsRequest()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sourceCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new DelegateVersionSource(
            "slow",
            async (_, token) =>
            {
                started.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                    return null;
                }
                catch (OperationCanceledException)
                {
                    sourceCanceled.TrySetResult();
                    throw;
                }
            });
        var builder = CreateBuilder();
        builder.AddVersionsEndpoint(options => options.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.AddSingleton<IVersionComponentSource>(source);
        await using var app = builder.Build();

        app.MapVersionsEndpoint();

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };
            using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // Act
            var requestTask = client.GetAsync("/versions", requestCts.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            requestCts.Cancel();

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => requestTask);
            await sourceCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task MapVersionsEndpoint_ShouldDescribeResponseWithoutVersionValues_InOpenApi()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = CreateBuilder();
        builder.AddVersionsEndpoint();
        builder.Services.AddOpenApi();
        await using var app = builder.Build();

        app.MapVersionsEndpoint();
        app.MapOpenApi();

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            // Act
            using var response = await client.GetAsync("/openapi/v1.json", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            // Assert
            Assert.True(
                response.StatusCode == HttpStatusCode.OK,
                $"Ответ {response.StatusCode}: {body}");

            var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            Assert.True(root.GetProperty("paths").TryGetProperty("/versions", out var path));
            Assert.True(path.GetProperty("get").TryGetProperty("responses", out _));
            Assert.Equal(
                "Versions",
                path.GetProperty("get").GetProperty("tags")[0].GetString());

            var schemas = root.GetProperty("components").GetProperty("schemas");
            var responseSchema = schemas.GetProperty("VersionsResponse");
            Assert.True(responseSchema.GetProperty("properties").TryGetProperty("server", out _));
            Assert.True(responseSchema.GetProperty("properties").TryGetProperty("components", out _));

            var componentSchema = schemas.GetProperty("VersionComponent");
            var componentProperties = componentSchema.GetProperty("properties");
            Assert.True(componentProperties.TryGetProperty("version", out var versionSchema));
            Assert.True(componentProperties.TryGetProperty("fullVersion", out var fullVersionSchema));
            Assert.False(versionSchema.TryGetProperty("const", out _));
            Assert.False(versionSchema.TryGetProperty("example", out _));
            Assert.False(fullVersionSchema.TryGetProperty("const", out _));
            Assert.False(fullVersionSchema.TryGetProperty("example", out _));
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static WebApplicationBuilder CreateBuilder(bool requireAuthorization = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(VersionsEndpointIntegrationTests).Assembly.GetName().Name,
            EnvironmentName = Environments.Development,
        });

        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        if (requireAuthorization)
        {
            builder.Services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build());
        }

        return builder;
    }

    private static Uri GetAddress(WebApplication app)
    {
        var addresses = app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses;

        return new Uri(addresses.Single());
    }

    private sealed class DelegateVersionSource(
        string name,
        Func<HttpContext, CancellationToken, Task<VersionComponent?>> getAsync)
        : IVersionComponentSource
    {
        public string Name { get; } = name;

        public Task<VersionComponent?> GetAsync(
            HttpContext context,
            CancellationToken cancellationToken)
            => getAsync(context, cancellationToken);
    }
}
