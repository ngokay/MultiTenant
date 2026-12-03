namespace ETC.Database.Application.Abstractions;

/// <summary>
/// Provides a shared HTTP client service abstraction over <c>IHttpClientFactory</c>.
/// </summary>
public interface IHttpClientService
{
    /// <summary>
    /// Creates an <see cref="HttpClient"/> instance for the specified logical client name, or the default client when omitted.
    /// </summary>
    HttpClient CreateClient(string? clientName = null);

    /// <summary>
    /// Sends an HTTP request using the specified logical client name.
    /// </summary>
    Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string? clientName = null,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead,
        CancellationToken cancellationToken = default);
}
