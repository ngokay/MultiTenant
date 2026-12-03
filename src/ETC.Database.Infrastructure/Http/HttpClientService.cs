using System.Diagnostics;
using ETC.Database.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace ETC.Database.Infrastructure.Http;

/// <summary>
/// Default implementation of <see cref="IHttpClientService"/> backed by <see cref="IHttpClientFactory"/>.
/// </summary>
public sealed class HttpClientService(
    IHttpClientFactory httpClientFactory,
    ILogger<HttpClientService> logger) : IHttpClientService
{
    private const string DefaultClientLogName = "<default>";

    public HttpClient CreateClient(string? clientName = null)
    {
        logger.LogDebug("Creating HttpClient for logical client {ClientName}.", ResolveClientLogName(clientName));
        return CreateHttpClient(clientName);
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string? clientName = null,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resolvedClientName = ResolveClientLogName(clientName);
        var requestTarget = SanitizeUri(request.RequestUri);
        var startedAt = Stopwatch.GetTimestamp();

        logger.LogDebug(
            "Sending HTTP {Method} request to {RequestUri} using client {ClientName} ({CompletionOption}).",
            request.Method,
            requestTarget,
            resolvedClientName,
            completionOption);

        try
        {
            var response = await CreateHttpClient(clientName).SendAsync(request, completionOption, cancellationToken);
            var elapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

            if (response.IsSuccessStatusCode)
            {
                logger.LogDebug(
                    "Received HTTP {StatusCode} for {Method} {RequestUri} using client {ClientName} in {ElapsedMs:F2} ms.",
                    (int)response.StatusCode,
                    request.Method,
                    requestTarget,
                    resolvedClientName,
                    elapsedMs);
            }
            else
            {
                logger.LogWarning(
                    "Received non-success HTTP {StatusCode} ({ReasonPhrase}) for {Method} {RequestUri} using client {ClientName} in {ElapsedMs:F2} ms.",
                    (int)response.StatusCode,
                    response.ReasonPhrase,
                    request.Method,
                    requestTarget,
                    resolvedClientName,
                    elapsedMs);
            }

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(
                "HTTP {Method} request to {RequestUri} using client {ClientName} was canceled after {ElapsedMs:F2} ms.",
                request.Method,
                requestTarget,
                resolvedClientName,
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "HTTP {Method} request to {RequestUri} using client {ClientName} failed after {ElapsedMs:F2} ms.",
                request.Method,
                requestTarget,
                resolvedClientName,
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }
    }

    private HttpClient CreateHttpClient(string? clientName) =>
        string.IsNullOrWhiteSpace(clientName)
            ? httpClientFactory.CreateClient()
            : httpClientFactory.CreateClient(clientName);

    private static string ResolveClientLogName(string? clientName) =>
        string.IsNullOrWhiteSpace(clientName) ? DefaultClientLogName : clientName;

    private static string SanitizeUri(Uri? uri)
    {
        if (uri is null)
            return "<null>";

        return uri.IsAbsoluteUri
            ? uri.GetLeftPart(UriPartial.Path)
            : uri.OriginalString.Split('?', 2)[0];
    }
}
