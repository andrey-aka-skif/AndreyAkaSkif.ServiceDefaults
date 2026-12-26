using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class PathBaseMiddlewareTests
{
    [Theory]
    [InlineData("/api/health", "/health", "/api")]
    [InlineData("/api/auth/me", "/auth/me", "/api")]
    [InlineData("/api/admin/users", "/admin/users", "/api")]
    [InlineData("/API/health", "/health", "/API")]
    [InlineData("/api", "", "/api")]
    public async Task Strict_ShouldPassPrefixedRequest_AndStripPrefix(
        string requestPath,
        string expectedPath,
        string expectedPathBase)
    {
        // Arrange & Act
        var result = await InvokeAsync(requestPath, allowUnprefixed: false);

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.True(result.NextCalled);
        Assert.Equal(expectedPathBase, result.PathBase);
        Assert.Equal(expectedPath, result.Path);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/health")]
    [InlineData("/auth/me")]
    [InlineData("/admin/users")]
    [InlineData("/api2/health")]
    public async Task Strict_ShouldReturnEmpty404_WhenPathHasNoConfiguredPrefix(string requestPath)
    {
        // Arrange & Act
        var result = await InvokeAsync(requestPath, allowUnprefixed: false);

        // Assert
        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.False(result.NextCalled);
        Assert.Equal(0, result.BodyLength);
    }

    [Fact]
    public async Task Strict_ShouldReject_WhenPathBaseWasSetBeforeMiddleware()
    {
        // Arrange
        // так выглядит запрос, прошедший обработку X-Forwarded-Prefix или другой
        // UsePathBase: PathBase уже заполнен, но настроенного префикса в пути нет
        var result = await InvokeAsync(
            "/health",
            allowUnprefixed: false,
            initialPathBase: "/api");

        // Act & Assert
        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.False(result.NextCalled);
    }

    [Fact]
    public async Task Strict_ShouldAcceptPrefixedRequest_WhenConfiguredPathHasTrailingSlash()
    {
        // Arrange & Act
        var result = await InvokeAsync(
            "/api/health",
            allowUnprefixed: false,
            configuredPath: "/api/");

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.True(result.NextCalled);
        Assert.Equal("/api", result.PathBase);
        Assert.Equal("/health", result.Path);
    }

    [Fact]
    public async Task Optional_ShouldPassRequestsWithAndWithoutPrefix()
    {
        // Arrange & Act
        var prefixed = await InvokeAsync("/api/health", allowUnprefixed: true);
        var unprefixed = await InvokeAsync("/health", allowUnprefixed: true);

        // Assert
        Assert.Equal(StatusCodes.Status200OK, prefixed.StatusCode);
        Assert.True(prefixed.NextCalled);
        Assert.Equal("/api", prefixed.PathBase);
        Assert.Equal("/health", prefixed.Path);

        Assert.Equal(StatusCodes.Status200OK, unprefixed.StatusCode);
        Assert.True(unprefixed.NextCalled);
        Assert.Equal(string.Empty, unprefixed.PathBase);
        Assert.Equal("/health", unprefixed.Path);
    }

    private static async Task<PipelineResult> InvokeAsync(
        string requestPath,
        bool allowUnprefixed,
        string configuredPath = "/api",
        string? initialPathBase = null)
    {
        var settings = new PathBaseAppSettings
        {
            Path = configuredPath,
            AllowUnprefixed = allowUnprefixed,
        };

        var builder = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        builder.UseConfiguredPathBase(settings);

        var result = new PipelineResult();
        builder.Run(context =>
        {
            result.NextCalled = true;
            result.Path = context.Request.Path.Value ?? string.Empty;
            result.PathBase = context.Request.PathBase.Value ?? string.Empty;
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });

        var pipeline = builder.Build();
        var responseBody = new MemoryStream();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = requestPath;
        httpContext.Response.Body = responseBody;

        if (initialPathBase is not null)
            httpContext.Request.PathBase = initialPathBase;

        await pipeline(httpContext);

        result.StatusCode = httpContext.Response.StatusCode;
        result.BodyLength = responseBody.Length;
        return result;
    }

    private sealed class PipelineResult
    {
        public int StatusCode { get; set; }
        public bool NextCalled { get; set; }
        public string Path { get; set; } = string.Empty;
        public string PathBase { get; set; } = string.Empty;
        public long BodyLength { get; set; }
    }
}
