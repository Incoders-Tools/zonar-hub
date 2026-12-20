using System.Text.Json.Serialization;

namespace ZonarHub.Infrastructure.Email;

/// <summary>Resend <c>POST /emails</c> request body (provider contract; see https://resend.com/docs/api-reference).</summary>
internal sealed record ResendSendEmailRequest(
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("to")] IReadOnlyList<string> To,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("html")] string Html);

/// <summary>Resend <c>POST /emails</c> success body.</summary>
internal sealed record ResendSendEmailResponse(
    [property: JsonPropertyName("id")] string? Id);
