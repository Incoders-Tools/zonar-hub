using Microsoft.Extensions.Options;

namespace ZonarHub.Infrastructure.Email;

/// <summary>
/// Validates the settings the selected provider needs at startup. Failures name the setting, never its value.
/// Unknown providers pass here and fail when <see cref="ZonarHub.Application.Abstractions.IEmailService"/> is resolved.
/// </summary>
internal sealed class EmailOptionsValidator : IValidateOptions<EmailOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailOptions options)
    {
        if (!options.Provider.Equals(EmailOptions.ResendProvider, StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Success;
        }

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Resend.ApiKey))
        {
            failures.Add(RequiredForResend($"{EmailOptions.SectionName}:Resend:ApiKey"));
        }

        if (string.IsNullOrWhiteSpace(options.FromAddress))
        {
            failures.Add(RequiredForResend($"{EmailOptions.SectionName}:FromAddress"));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static string RequiredForResend(string setting) =>
        $"{setting} is required when {EmailOptions.SectionName}:Provider is {EmailOptions.ResendProvider}.";
}
