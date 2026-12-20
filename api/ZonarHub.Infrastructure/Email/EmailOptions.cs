namespace ZonarHub.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Provider name that sends through SMTP (<see cref="SmtpEmailService"/>).</summary>
    public const string SmtpProvider = "Smtp";

    /// <summary>Provider name that sends through the Resend HTTPS API (<see cref="ResendEmailService"/>).</summary>
    public const string ResendProvider = "Resend";

    /// <summary>"Smtp" or "Resend", case-insensitive.</summary>
    public string Provider { get; init; } = SmtpProvider;

    /// <summary>
    /// When true, delivery failures are logged and suppressed.
    /// Intended for local development/testing where no SMTP server is running.
    /// </summary>
    public bool SuppressDeliveryFailures { get; init; }

    public string FromAddress { get; init; } = "noreply@zonarhub.com";
    public string FromName { get; init; } = "ZonarHub";

    public SmtpSettings Smtp { get; init; } = new();

    public ResendSettings Resend { get; init; } = new();

    public sealed class SmtpSettings
    {
        public string Host { get; init; } = string.Empty;
        public int Port { get; init; } = 587;
        public bool UseSsl { get; init; } = true;
        public string Username { get; init; } = string.Empty;
        public string Password { get; init; } = string.Empty;
    }

    public sealed class ResendSettings
    {
        /// <summary>Send-only Resend API key. A secret: set it only as an environment variable.</summary>
        public string ApiKey { get; init; } = string.Empty;
    }
}
