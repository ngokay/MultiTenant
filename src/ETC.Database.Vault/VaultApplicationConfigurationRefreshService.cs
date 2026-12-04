using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ETC.Database.Vault;

public sealed class VaultApplicationConfigurationRefreshService<TConfiguration>(
    IVaultSecretReader secretReader,
    VaultApplicationConfigurationProvider<TConfiguration> configurationProvider,
    VaultApplicationConfigurationRefreshOptions<TConfiguration> options,
    ILogger<VaultApplicationConfigurationRefreshService<TConfiguration>> logger) : BackgroundService
    where TConfiguration : class
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.RefreshInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var configuration = await VaultApplicationConfigurationExtensions.ReadConfigurationAsync<TConfiguration>(
                    secretReader,
                    options.SecretPath,
                    stoppingToken);
                if (configuration is null || !options.IsValid(configuration))
                {
                    logger.LogError("Vault application configuration at {VaultPath} is missing or invalid.", options.SecretPath);
                    continue;
                }

                configurationProvider.Replace(configuration);
                logger.LogInformation("Reloaded application configuration from Vault path {VaultPath}.", options.SecretPath);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Do not log the exception object: client errors can include Vault response details.
                logger.LogError("Could not refresh Vault application configuration from {VaultPath} ({ErrorType}).",
                    options.SecretPath, exception.GetType().Name);
            }
        }
    }
}

public sealed record VaultApplicationConfigurationRefreshOptions<TConfiguration>(
    string SecretPath,
    TimeSpan RefreshInterval,
    Func<TConfiguration, bool> IsValid)
    where TConfiguration : class;
