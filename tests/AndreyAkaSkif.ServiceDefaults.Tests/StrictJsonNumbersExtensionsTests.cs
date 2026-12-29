using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using MvcJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class StrictJsonNumbersExtensionsTests
{
    [Fact]
    public void AddStrictJsonNumbers_ShouldThrowArgumentNullException_WhenBuilderIsNull()
    {
        // Arrange
        IHostApplicationBuilder builder = null!;

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => builder.AddStrictJsonNumbers());
    }

    [Fact]
    public void AddStrictJsonNumbers_ShouldConfigureHttpAndMvcJsonOptions()
    {
        // Arrange
        var builder = WebApplication.CreateSlimBuilder();

        // Act
        var returned = builder.AddStrictJsonNumbers();
        using var app = builder.Build();

        // Assert
        Assert.Same(builder, returned);

        var httpOptions = app.Services.GetRequiredService<IOptions<HttpJsonOptions>>().Value;
        var mvcOptions = app.Services.GetRequiredService<IOptions<MvcJsonOptions>>().Value;

        Assert.Equal(JsonNumberHandling.Strict, httpOptions.SerializerOptions.NumberHandling);
        Assert.Equal(JsonNumberHandling.Strict, mvcOptions.JsonSerializerOptions.NumberHandling);
    }

    [Fact]
    public async Task AddStrictJsonNumbers_ShouldAcceptNumbersAndRejectStrings_InControllerAndMinimalApi()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = CreateBuilder();
        builder.AddStrictJsonNumbers();
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(StrictJsonNumbersTestController).Assembly);

        await using var app = builder.Build();
        app.MapControllers();
        app.MapPost("/minimal/numbers", (StrictNumbersPayload payload) => Results.Ok(payload));

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            // Act & Assert — числа принимаются и контроллером, и минимальным API
            using var controllerOk = await PostRawJsonAsync(
                client,
                "/controller/numbers",
                """{"count":5,"ratio":1.5}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, controllerOk.StatusCode);
            var echoed = await controllerOk.Content.ReadFromJsonAsync<StrictNumbersPayload>(cancellationToken);
            Assert.Equal(new StrictNumbersPayload(5, 1.5), echoed);

            using var minimalOk = await PostRawJsonAsync(
                client,
                "/minimal/numbers",
                """{"count":5,"ratio":1.5}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, minimalOk.StatusCode);

            // Act & Assert — строка вместо числа отклоняется с кодом 400
            using var controllerStringInt = await PostRawJsonAsync(
                client,
                "/controller/numbers",
                """{"count":"5","ratio":1.5}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, controllerStringInt.StatusCode);

            using var controllerStringDouble = await PostRawJsonAsync(
                client,
                "/controller/numbers",
                """{"count":5,"ratio":"1.5"}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, controllerStringDouble.StatusCode);

            using var minimalStringInt = await PostRawJsonAsync(
                client,
                "/minimal/numbers",
                """{"count":"5","ratio":1.5}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, minimalStringInt.StatusCode);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Controller_ShouldAcceptNumberAsString_WhenAddStrictJsonNumbersIsNotCalled()
    {
        // Arrange — контрольная проверка исходного поведения JsonSerializerDefaults.Web
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = CreateBuilder();
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(StrictJsonNumbersTestController).Assembly);

        await using var app = builder.Build();
        app.MapControllers();

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            // Act
            using var response = await PostRawJsonAsync(
                client,
                "/controller/numbers",
                """{"count":"5","ratio":"1.5"}""",
                cancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var echoed = await response.Content.ReadFromJsonAsync<StrictNumbersPayload>(cancellationToken);
            Assert.Equal(new StrictNumbersPayload(5, 1.5), echoed);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task AddStrictJsonNumbers_ShouldEmitPureNumericTypesWithoutStringUnion_InOpenApiDocument()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = CreateBuilder();
        builder.AddStrictJsonNumbers();
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(StrictJsonNumbersTestController).Assembly);
        builder.Services.AddOpenApi();

        await using var app = builder.Build();
        app.MapControllers();
        app.MapPost("/minimal/numbers", (StrictNumbersPayload payload) => Results.Ok(payload));
        app.MapOpenApi();

        await app.StartAsync(cancellationToken);
        try
        {
            using var client = new HttpClient { BaseAddress = GetAddress(app) };

            // Act
            using var response = await client.GetAsync("/openapi/v1.json", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            // Assert
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Ответ {response.StatusCode}: {body}");

            using var document = JsonDocument.Parse(body);
            var properties = document.RootElement
                .GetProperty("components")
                .GetProperty("schemas")
                .GetProperty(nameof(StrictNumbersPayload))
                .GetProperty("properties");

            var countSchema = properties.GetProperty("count");
            Assert.Equal(JsonValueKind.String, countSchema.GetProperty("type").ValueKind);
            Assert.Equal("integer", countSchema.GetProperty("type").GetString());
            Assert.False(countSchema.TryGetProperty("pattern", out _));

            var ratioSchema = properties.GetProperty("ratio");
            Assert.Equal(JsonValueKind.String, ratioSchema.GetProperty("type").ValueKind);
            Assert.Equal("number", ratioSchema.GetProperty("type").GetString());
            Assert.False(ratioSchema.TryGetProperty("pattern", out _));
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static Task<HttpResponseMessage> PostRawJsonAsync(
        HttpClient client,
        string requestUri,
        string json,
        CancellationToken cancellationToken)
        => client.PostAsync(
            requestUri,
            new StringContent(json, Encoding.UTF8, "application/json"),
            cancellationToken);

    private static WebApplicationBuilder CreateBuilder()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(StrictJsonNumbersExtensionsTests).Assembly.GetName().Name,
            EnvironmentName = Environments.Development,
        });

        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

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
}

public sealed record StrictNumbersPayload(int Count, double Ratio);

[ApiController]
[Route("controller/numbers")]
public sealed class StrictJsonNumbersTestController : ControllerBase
{
    [HttpPost]
    public ActionResult<StrictNumbersPayload> Post([FromBody] StrictNumbersPayload payload)
        => Ok(payload);
}
