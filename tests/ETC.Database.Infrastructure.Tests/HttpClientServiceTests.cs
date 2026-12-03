using System.Net;
using System.Text;
using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using ETC.Database.Infrastructure.DependencyInjection;
using ETC.Database.Infrastructure.Http;
using ETC.Database.Infrastructure.Vault;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ETC.Database.Infrastructure.Tests;

public sealed class HttpClientServiceTests
{
    [Fact]
    public void CreateClient_UsesDefaultClient_WhenNameIsNullOrWhitespace()
    {
        var factory = new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var service = new HttpClientService(factory, NullLogger<HttpClientService>.Instance);

        using var defaultClient = service.CreateClient();
        using var whitespaceClient = service.CreateClient("   ");
        using var namedClient = service.CreateClient("custom-client");

        Assert.NotNull(defaultClient);
        Assert.NotNull(whitespaceClient);
        Assert.NotNull(namedClient);
        Assert.Equal([string.Empty, string.Empty, "custom-client"], factory.RequestedNames);
    }

    [Fact]
    public async Task SendAsync_LogsSuccessAndStripsQueryStringFromUri()
    {
        var factory = new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var logger = new CapturingLogger<HttpClientService>();
        var service = new HttpClientService(factory, logger);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.local/items?token=secret-query");
        using var response = await service.SendAsync(request, "api-client", HttpCompletionOption.ResponseHeadersRead, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["api-client"], factory.RequestedNames);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("https://example.local/items"));
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("secret-query"));
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("Creating HttpClient"));
    }

    [Fact]
    public async Task VaultTenantDatabaseRepository_UsesSharedHttpClientService_AndParsesSecret()
    {
        string? capturedToken = null;
        Uri? capturedUri = null;

        var factory = new StubHttpClientFactory(request =>
        {
            capturedToken = request.Headers.TryGetValues("X-Vault-Token", out var values)
                ? values.FirstOrDefault()
                : null;
            capturedUri = request.RequestUri;

            const string payload = """
                {
                  "data": {
                    "data": {
                      "tenantCode": "TENANT_001",
                      "connectionString": "Host=localhost;Port=5433;Database=tenant_001",
                      "version": 3,
                      "isActive": true,
                      "updatedAt": "2026-12-03T00:00:00Z"
                    }
                  }
                }
                """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        });

        var options = new StaticOptionsMonitor<DatabaseCoreOptions>(new DatabaseCoreOptions
        {
            Vault = new VaultConfigurationOptions
            {
                Address = "https://vault.local:8200/",
                Token = "vault-token-123",
                KvMount = "secret",
                PathPrefix = "tenant-database"
            }
        });

        var httpLogger = new CapturingLogger<HttpClientService>();
        var vaultLogger = new CapturingLogger<VaultTenantDatabaseRepository>();
        var repository = new VaultTenantDatabaseRepository(
            new HttpClientService(factory, httpLogger),
            options,
            vaultLogger);
        var configuration = await repository.GetAsync("TENANT_001", CancellationToken.None);

        Assert.Equal(TenantConfigurationSource.Vault, repository.Source);
        Assert.Equal([VaultTenantDatabaseRepository.HttpClientName], factory.RequestedNames);
        Assert.Equal("vault-token-123", capturedToken);
        Assert.Equal("https://vault.local:8200/v1/secret/data/tenant-database/TENANT_001", capturedUri?.ToString());
        Assert.NotNull(configuration);
        Assert.Equal("TENANT_001", configuration!.TenantCode);
        Assert.Equal(3, configuration.Version);
        Assert.True(configuration.IsActive);

        Assert.Contains(httpLogger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Sending HTTP GET"));
        Assert.Contains(httpLogger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Received HTTP 200"));
        Assert.Contains(vaultLogger.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Loaded Vault configuration for tenant TENANT_001"));
        Assert.DoesNotContain(httpLogger.Entries, entry => entry.Message.Contains("vault-token-123"));
        Assert.DoesNotContain(vaultLogger.Entries, entry => entry.Message.Contains("vault-token-123") || entry.Message.Contains("Database=tenant_001"));
    }

    [Fact]
    public async Task VaultTenantDatabaseRepository_ReturnsNull_WhenVaultReturnsNotFound()
    {
        var factory = new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var options = new StaticOptionsMonitor<DatabaseCoreOptions>(new DatabaseCoreOptions
        {
            Vault = new VaultConfigurationOptions
            {
                Address = "https://vault.local:8200",
                Token = "vault-token-123"
            }
        });

        var httpLogger = new CapturingLogger<HttpClientService>();
        var vaultLogger = new CapturingLogger<VaultTenantDatabaseRepository>();
        var repository = new VaultTenantDatabaseRepository(
            new HttpClientService(factory, httpLogger),
            options,
            vaultLogger);
        var configuration = await repository.GetAsync("MISSING_TENANT", CancellationToken.None);

        Assert.Null(configuration);
        Assert.Contains(httpLogger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("404"));
        Assert.Contains(vaultLogger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("MISSING_TENANT"));
    }

    [Fact]
    public void AddCommonHttpClient_RegistersSingletonHttpClientService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCommonHttpClient();
        services.AddCommonHttpClient();

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<IHttpClientService>();
        var second = provider.GetRequiredService<IHttpClientService>();

        Assert.IsType<HttpClientService>(first);
        Assert.Same(first, second);
    }

    private sealed class StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> responder) : IHttpClientFactory
    {
        public List<string> RequestedNames { get; } = [];

        public HttpClient CreateClient(string name)
        {
            RequestedNames.Add(name);
            return new HttpClient(new StubHttpMessageHandler(responder), disposeHandler: true);
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class StaticOptionsMonitor<T>(T currentValue) : IOptionsMonitor<T>
    {
        public T CurrentValue => currentValue;

        public T Get(string? name) => currentValue;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
