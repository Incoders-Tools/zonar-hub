using ZonarHub.Infrastructure.Email;

namespace ZonarHub.Tests.Infrastructure.Email;

public sealed class EmailOptionsValidatorTests
{
    private const string ApiKey = "re_test_key_never_logged";

    private readonly EmailOptionsValidator _validator = new();

    [Theory]
    [InlineData("Resend")]
    [InlineData("RESEND")]
    public void Resend_WithApiKeyAndFromAddress_Succeeds(string provider)
    {
        var result = _validator.Validate(null, Resend(provider, ApiKey, "noreply@zonarhub.com"));

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Resend_WithoutApiKey_FailsNamingTheSetting(string apiKey)
    {
        var result = _validator.Validate(null, Resend("Resend", apiKey, "noreply@zonarhub.com"));

        Assert.True(result.Failed);
        Assert.Equal(["Email:Resend:ApiKey is required when Email:Provider is Resend."], result.Failures);
    }

    [Fact]
    public void Resend_WithoutFromAddress_FailsNamingTheSetting()
    {
        var result = _validator.Validate(null, Resend("Resend", ApiKey, " "));

        Assert.True(result.Failed);
        Assert.Equal(["Email:FromAddress is required when Email:Provider is Resend."], result.Failures);
        Assert.DoesNotContain(ApiKey, result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Resend_WithoutApiKeyAndFromAddress_ReportsBothSettings()
    {
        var result = _validator.Validate(null, Resend("Resend", string.Empty, string.Empty));

        Assert.Equal(
            [
                "Email:Resend:ApiKey is required when Email:Provider is Resend.",
                "Email:FromAddress is required when Email:Provider is Resend.",
            ],
            result.Failures);
    }

    [Theory]
    [InlineData("Smtp")]
    [InlineData("Ses")]
    public void OtherProviders_DoNotRequireResendSettings(string provider)
    {
        var result = _validator.Validate(null, Resend(provider, string.Empty, string.Empty));

        Assert.True(result.Succeeded);
    }

    private static EmailOptions Resend(string provider, string apiKey, string fromAddress) => new()
    {
        Provider = provider,
        FromAddress = fromAddress,
        Resend = new EmailOptions.ResendSettings { ApiKey = apiKey },
    };
}
