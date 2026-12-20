using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.DependencyInjection;
using ZonarHub.Infrastructure.Email;

namespace ZonarHub.Tests.Infrastructure.Email;

public sealed class EmailInfrastructureExtensionsTests
{
    private const string ApiKey = "re_test_key_never_logged";

    [Fact]
    public void Smtp_IsSelectedByDefault()
    {
        using var services = BuildServices([]);
        using var scope = services.CreateScope();

        Assert.IsType<SmtpEmailService>(scope.ServiceProvider.GetRequiredService<IEmailService>());
    }

    [Theory]
    [InlineData("Smtp")]
    [InlineData("smtp")]
    public void Smtp_IsSelectedByName(string provider)
    {
        using var services = BuildServices(new Dictionary<string, string?> { ["Email:Provider"] = provider });
        using var scope = services.CreateScope();

        Assert.IsType<SmtpEmailService>(scope.ServiceProvider.GetRequiredService<IEmailService>());
    }

    [Theory]
    [InlineData("Resend")]
    [InlineData("resend")]
    public void Resend_IsSelectedByName(string provider)
    {
        using var services = BuildServices(new Dictionary<string, string?>
        {
            ["Email:Provider"] = provider,
            ["Email:Resend:ApiKey"] = ApiKey,
        });
        using var scope = services.CreateScope();

        Assert.IsType<ResendEmailService>(scope.ServiceProvider.GetRequiredService<IEmailService>());
    }

    [Fact]
    public void UnknownProvider_FailsWhenTheEmailServiceIsResolved()
    {
        using var services = BuildServices(new Dictionary<string, string?> { ["Email:Provider"] = "Ses" });
        using var scope = services.CreateScope();

        services.GetRequiredService<IStartupValidator>().Validate();
        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<IEmailService>());

        Assert.Equal("Unsupported email provider: 'Ses'. Supported providers: Smtp, Resend.", exception.Message);
    }

    [Fact]
    public void Resend_WithoutApiKey_FailsStartupValidationNamingTheSetting()
    {
        using var services = BuildServices(new Dictionary<string, string?>
        {
            ["Email:Provider"] = "Resend",
            ["Email:FromAddress"] = "noreply@zonarhub.com",
        });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Equal(
            ["Email:Resend:ApiKey is required when Email:Provider is Resend."],
            exception.Failures);
    }

    [Fact]
    public void Smtp_PassesStartupValidationWithoutResendSettings()
    {
        using var services = BuildServices(new Dictionary<string, string?> { ["Email:Provider"] = "Smtp" });

        services.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void Registers_TheEmailTemplateComposer()
    {
        var services = new ServiceCollection().AddEmailInfrastructure(new ConfigurationBuilder().Build());

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IEmailTemplateComposer));

        Assert.Equal(typeof(EmailTemplateComposer), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void AddInfrastructure_RegistersTheEmailServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Jwt:Secret"] = "test-secret-for-validation-only-0123456789",
                ["ConnectionStrings:ZonarHub"] = "Host=db.example.test;Database=zonarhub;Username=app",
            })
            .Build();
        using var services = new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(configuration)
            .BuildServiceProvider();
        using var scope = services.CreateScope();

        Assert.IsType<SmtpEmailService>(scope.ServiceProvider.GetRequiredService<IEmailService>());
        Assert.Single(services.GetServices<IValidateOptions<EmailOptions>>().OfType<EmailOptionsValidator>());
    }

    private static ServiceProvider BuildServices(Dictionary<string, string?> settings) =>
        new ServiceCollection()
            .AddLogging()
            .AddEmailInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
}
