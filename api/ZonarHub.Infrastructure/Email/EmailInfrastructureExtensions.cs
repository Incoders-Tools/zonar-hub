using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Email;

internal static class EmailInfrastructureExtensions
{
    /// <summary>
    /// Binds and validates <see cref="EmailOptions"/> at startup and selects the <see cref="IEmailService"/> by
    /// Email:Provider: "Smtp" (default) or "Resend". Any other provider fails when the service is resolved.
    /// </summary>
    internal static IServiceCollection AddEmailInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();

        services.AddSingleton<ISmtpClientAdapterFactory, MailKitSmtpClientAdapterFactory>();
        services.AddHttpClient<ResendEmailService>();

        services.AddScoped<IEmailService>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
            if (opts.Provider.Equals(EmailOptions.SmtpProvider, StringComparison.OrdinalIgnoreCase))
            {
                return ActivatorUtilities.CreateInstance<SmtpEmailService>(sp);
            }

            if (opts.Provider.Equals(EmailOptions.ResendProvider, StringComparison.OrdinalIgnoreCase))
            {
                return sp.GetRequiredService<ResendEmailService>();
            }

            throw new InvalidOperationException(
                $"Unsupported email provider: '{opts.Provider}'. Supported providers: " +
                $"{EmailOptions.SmtpProvider}, {EmailOptions.ResendProvider}.");
        });

        services.AddScoped<IEmailTemplateComposer, EmailTemplateComposer>();

        return services;
    }
}
