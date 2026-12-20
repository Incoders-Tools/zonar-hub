using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZonarHub.Application.Abstractions;
using ZonarHub.Infrastructure.Email;

namespace ZonarHub.Tests.Infrastructure.Email;

public sealed class ResendEmailServiceTests
{
    private const string ApiKey = "re_test_key_never_logged";

    private static readonly EmailMessage Message = new("user@test.com", "Subject", "<p>Body</p>");

    [Fact]
    public async Task SendAsync_PostsTheMessageToTheResendEmailsEndpoint()
    {
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, """{"id":"msg_123"}"""));
        var service = CreateService(handler, suppressDeliveryFailures: false, new RecordingLogger());

        await service.SendAsync(Message);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://api.resend.com/emails"), request.Uri);
        Assert.Equal($"Bearer {ApiKey}", request.Authorization);
        Assert.True(Guid.TryParse(request.IdempotencyKey, out _));
        Assert.Equal("application/json", request.ContentType);
        var expected = JsonNode.Parse(
            """{"from":"ZonarHub <noreply@zonarhub.com>","to":["user@test.com"],"subject":"Subject","html":"<p>Body</p>"}""");
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(request.Body)), request.Body);
    }

    [Fact]
    public async Task SendAsync_UsesANewIdempotencyKeyForEachMessage()
    {
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, """{"id":"msg_123"}"""));
        var service = CreateService(handler, suppressDeliveryFailures: false, new RecordingLogger());

        await service.SendAsync(Message);
        await service.SendAsync(Message);

        Assert.NotEqual(handler.Requests[0].IdempotencyKey, handler.Requests[1].IdempotencyKey);
    }

    [Fact]
    public async Task SendAsync_WhenAccepted_LogsTheMessageIdWithoutTheApiKey()
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => Json(HttpStatusCode.OK, """{"id":"msg_123"}""")),
            suppressDeliveryFailures: false,
            logger);

        await service.SendAsync(Message);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("msg_123", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, entry.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("")]
    public async Task SendAsync_WhenAcceptedWithoutAReadableId_LogsAnUnknownMessageId(string body)
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => Json(HttpStatusCode.OK, body)),
            suppressDeliveryFailures: false,
            logger);

        await service.SendAsync(Message);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("(unknown)", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendAsync_WhenRejectedAndSuppressionDisabled_ThrowsWithTheStatusCodeAndLogsTheSummary()
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => Json(
                HttpStatusCode.UnprocessableEntity,
                """{"statusCode":422,"name":"validation_error","message":"Invalid `from` field."}""")),
            suppressDeliveryFailures: false,
            logger);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => service.SendAsync(Message));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, exception.StatusCode);
        Assert.Equal("Resend rejected the email with status 422.", exception.Message);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("422", entry.Message, StringComparison.Ordinal);
        Assert.Contains("validation_error", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendAsync_WhenRejectedAndSuppressionEnabled_LogsAndDoesNotThrow()
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => Json(HttpStatusCode.Unauthorized, """{"name":"missing_api_key"}""")),
            suppressDeliveryFailures: true,
            logger);

        await service.SendAsync(Message);

        Assert.Collection(
            logger.Entries,
            rejected => Assert.Equal(LogLevel.Error, rejected.Level),
            suppressed =>
            {
                Assert.Equal(LogLevel.Warning, suppressed.Level);
                Assert.IsType<HttpRequestException>(suppressed.Exception);
                Assert.Contains("user@test.com", suppressed.Message, StringComparison.Ordinal);
            });
        Assert.All(logger.Entries, entry => Assert.DoesNotContain(ApiKey, entry.Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenRejectedWithALongBody_LogsAShortenedSummary()
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => Json(HttpStatusCode.InternalServerError, new string('x', 1000))),
            suppressDeliveryFailures: true,
            logger);

        await service.SendAsync(Message);

        var rejected = logger.Entries[0];
        Assert.Contains(new string('x', 500) + "…", rejected.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('x', 501), rejected.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendAsync_WhenTheRequestFailsAndSuppressionDisabled_Throws()
    {
        var service = CreateService(
            new RecordingHandler(_ => throw new HttpRequestException("Resend unreachable")),
            suppressDeliveryFailures: false,
            new RecordingLogger());

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => service.SendAsync(Message));

        Assert.Equal("Resend unreachable", exception.Message);
    }

    [Fact]
    public async Task SendAsync_WhenTheRequestFailsAndSuppressionEnabled_LogsAWarningAndDoesNotThrow()
    {
        var logger = new RecordingLogger();
        var service = CreateService(
            new RecordingHandler(_ => throw new HttpRequestException("Resend unreachable")),
            suppressDeliveryFailures: true,
            logger);

        await service.SendAsync(Message);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.IsType<HttpRequestException>(entry.Exception);
    }

    [Fact]
    public async Task SendAsync_WhenCanceled_ThrowsEvenWithSuppressionEnabled()
    {
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, """{"id":"msg_123"}"""));
        var logger = new RecordingLogger();
        var service = CreateService(handler, suppressDeliveryFailures: true, logger);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SendAsync(Message, cancellation.Token));

        Assert.Empty(handler.Requests);
        Assert.Empty(logger.Entries);
    }

    private static ResendEmailService CreateService(
        HttpMessageHandler handler,
        bool suppressDeliveryFailures,
        RecordingLogger logger) =>
        new(
            new HttpClient(handler),
            Options.Create(new EmailOptions
            {
                Provider = EmailOptions.ResendProvider,
                SuppressDeliveryFailures = suppressDeliveryFailures,
                FromAddress = "noreply@zonarhub.com",
                FromName = "ZonarHub",
                Resend = new EmailOptions.ResendSettings { ApiKey = ApiKey },
            }),
            logger);

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record RecordedRequest(
        HttpMethod Method,
        Uri? Uri,
        string? Authorization,
        string? IdempotencyKey,
        string? ContentType,
        string Body);

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri,
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null,
                request.Content?.Headers.ContentType?.MediaType,
                request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            return respond(request);
        }
    }

    private sealed class RecordingLogger : ILogger<ResendEmailService>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception, formatter(state, exception)));
    }
}
