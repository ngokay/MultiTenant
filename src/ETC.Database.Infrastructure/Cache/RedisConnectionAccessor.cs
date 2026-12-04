using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace ETC.Database.Infrastructure.Cache;

public interface IRedisConnectionAccessor
{
    RedisConnectionLease Acquire();
}

public sealed class RedisConnectionLease : IDisposable
{
    private Action? _release;

    internal RedisConnectionLease(IConnectionMultiplexer multiplexer, Action release)
    {
        Multiplexer = multiplexer;
        Database = multiplexer.GetDatabase();
        _release = release;
    }

    public IConnectionMultiplexer Multiplexer { get; }
    public IDatabase Database { get; }

    public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
}

public sealed class RedisConnectionAccessor : IRedisConnectionAccessor, IDisposable
{
    private readonly object _gate = new();
    private readonly ILogger<RedisConnectionAccessor> _logger;
    private readonly IDisposable? _optionsSubscription;
    private ConnectionHolder? _current;
    private bool _disposed;

    public RedisConnectionAccessor(
        IOptionsMonitor<DatabaseCoreOptions> options,
        ILogger<RedisConnectionAccessor> logger)
    {
        _logger = logger;
        _current = CreateHolder(options.CurrentValue);
        _optionsSubscription = options.OnChange((value, _) => Replace(value));
    }

    public RedisConnectionLease Acquire()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var holder = _current ?? throw new InvalidOperationException("Redis connection is not initialized.");
            holder.LeaseCount++;
            return new RedisConnectionLease(holder.Multiplexer, () => Release(holder));
        }
    }

    private void Replace(DatabaseCoreOptions options)
    {
        lock (_gate)
        {
            if (_disposed || (_current is not null &&
                _current.ConnectionString == options.RedisConnectionString &&
                _current.ConnectTimeoutMilliseconds == options.RedisConnectTimeoutMilliseconds))
                return;
        }

        ConnectionHolder next;
        try
        {
            next = CreateHolder(options);
        }
        catch (Exception exception)
        {
            _logger.LogError("Could not apply updated Redis configuration ({ErrorType}); keeping the current connection.", exception.GetType().Name);
            return;
        }

        IConnectionMultiplexer? dispose = null;
        lock (_gate)
        {
            if (_disposed)
            {
                dispose = next.Multiplexer;
            }
            else
            {
                var previous = _current;
                _current = next;
                if (previous is not null)
                {
                    previous.Retired = true;
                    if (previous.LeaseCount == 0)
                        dispose = previous.Multiplexer;
                }
            }
        }

        dispose?.Dispose();
    }

    private static ConnectionHolder CreateHolder(DatabaseCoreOptions options)
    {
        var redisOptions = ConfigurationOptions.Parse(options.RedisConnectionString);
        redisOptions.AbortOnConnectFail = false;
        redisOptions.ConnectTimeout = options.RedisConnectTimeoutMilliseconds;
        redisOptions.AsyncTimeout = Math.Max(redisOptions.AsyncTimeout, options.RedisConnectTimeoutMilliseconds);
        return new ConnectionHolder(
            options.RedisConnectionString,
            options.RedisConnectTimeoutMilliseconds,
            ConnectionMultiplexer.Connect(redisOptions));
    }

    private void Release(ConnectionHolder holder)
    {
        IConnectionMultiplexer? dispose = null;
        lock (_gate)
        {
            holder.LeaseCount--;
            if (holder.Retired && holder.LeaseCount == 0)
                dispose = holder.Multiplexer;
        }

        dispose?.Dispose();
    }

    public void Dispose()
    {
        IConnectionMultiplexer? dispose = null;
        _optionsSubscription?.Dispose();
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_current is { } current)
            {
                current.Retired = true;
                if (current.LeaseCount == 0)
                    dispose = current.Multiplexer;
                _current = null;
            }
        }

        dispose?.Dispose();
    }

    private sealed class ConnectionHolder(string connectionString, int connectTimeoutMilliseconds, IConnectionMultiplexer multiplexer)
    {
        public string ConnectionString { get; } = connectionString;
        public int ConnectTimeoutMilliseconds { get; } = connectTimeoutMilliseconds;
        public IConnectionMultiplexer Multiplexer { get; } = multiplexer;
        public int LeaseCount { get; set; }
        public bool Retired { get; set; }
    }
}
