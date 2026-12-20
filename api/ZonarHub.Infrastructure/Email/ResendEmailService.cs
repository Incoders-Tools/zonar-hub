using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZonarHub.Application.Abstractions;

namespace ZonarHub.Infrastructure.Email;

/// <summary>
/// Sends email through the Resend HTTPS API. Activate by setting Email:Provider = "Resend" and Email:Resend:ApiKey.
/// Each message carries its own Idempotency-Key, so a retried request (resilience handler) never sends it twice.
/// </summary>
internal sealed class ResendEmailService : IEmailService
{
    internal static readonly Uri EmailsEndpoint = new("https://api.resend.com/emails");

    private const int MaxLoggedBodyLength = 500;

    private readonly HttpClient _httpClient;
    private readonly EmailOptions _options;
    private readonly ILogger<ResendEmailService> _logger;

    public ResendEmailService(
        HttpClient httpClient,
        IOptions<EmailOptions> options,
        ILogger<ResendEmailService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var body = new ResendSendEmailRequest(
            $"{_options.FromName} <{_options.FromAddress}>",
            [message.To],
            message.Subject,
            message.HtmlBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, EmailsEndpoint)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Resend.ApiKey);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Resend accepted the email for recipient {Recipient} with message id {MessageId}.",
                    message.To,
                    ReadMessageId(responseBody) ?? "(unknown)");
                return;
            }

            var statusCode = (int)response.StatusCode;
            _logger.LogError(
                "Resend rejected the email for recipient {Recipient} with status {StatusCode}: {ResponseSummary}",
                message.To,
                statusCode,
                Summarize(responseBody));
            throw new HttpRequestException(
                $"Resend rejected the email with status {statusCode}.",
                inner: null,
                response.StatusCode);
        }
        catch (Exception ex) when (_options.SuppressDeliveryFailures && ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Resend delivery failed and was suppressed for recipient {Recipient}.",
                message.To);
        }
    }

    private static string? ReadMessageId(string responseBody)
    {
        try
        {
            return JsonSerializer.Deserialize<ResendSendEmailResponse>(responseBody)?.Id;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Summarize(string responseBody) =>
        responseBody.Length <= MaxLoggedBodyLength ? responseBody : string.Concat(responseBody.AsSpan(0, MaxLoggedBodyLength), "…");
}
