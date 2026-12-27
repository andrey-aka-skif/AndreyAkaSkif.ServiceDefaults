using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class ForwardedHeadersAppSettingsValidatorTests
{
    [Theory]
    [InlineData("10.0.0.10")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    public void Validate_ShouldSucceed_WhenKnownProxyIsIpAddress(string proxy)
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings { KnownProxies = [proxy] };

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("proxy.local")]
    [InlineData("10.0.0.10:8080")]
    [InlineData("10.0.0.0/8")]
    public void Validate_ShouldFail_WhenKnownProxyIsNotIpAddress(string proxy)
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings { KnownProxies = [proxy] };

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Failed);
        Assert.Contains(nameof(ForwardedHeadersAppSettings.KnownProxies), result.FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("10.0.0.0/8")]
    [InlineData("192.168.1.0/24")]
    [InlineData("0.0.0.0/0")]
    [InlineData("2001:db8::/32")]
    [InlineData("::/0")]
    public void Validate_ShouldSucceed_WhenKnownNetworkIsCidr(string network)
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings { KnownNetworks = [network] };

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10.0.0.1")]
    [InlineData("10.0.0.0/33")]
    [InlineData("2001:db8::/129")]
    [InlineData("10.0.0.0/-1")]
    [InlineData("10.0.0.0/")]
    [InlineData("/8")]
    [InlineData("10.0.0.0/8/8")]
    [InlineData("invalid/8")]
    [InlineData("10.0.0.0/abc")]
    [InlineData("10.0.0.0/ 8")]
    public void Validate_ShouldFail_WhenKnownNetworkIsNotCidr(string network)
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings { KnownNetworks = [network] };

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Failed);
        Assert.Contains(nameof(ForwardedHeadersAppSettings.KnownNetworks), result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_ShouldSucceed_WhenListsAreEmpty()
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings();

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validate_ShouldReportAllInvalidValues()
    {
        // Arrange
        var settings = new ForwardedHeadersAppSettings
        {
            KnownProxies = ["invalid-proxy"],
            KnownNetworks = ["invalid-network"],
        };

        // Act
        var result = Validate(settings);

        // Assert
        Assert.True(result.Failed);
        Assert.Contains(nameof(ForwardedHeadersAppSettings.KnownProxies), result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains(nameof(ForwardedHeadersAppSettings.KnownNetworks), result.FailureMessage, StringComparison.Ordinal);
    }

    private static ValidateOptionsResult Validate(ForwardedHeadersAppSettings settings)
        => new ForwardedHeadersAppSettingsValidator().Validate(null, settings);
}
