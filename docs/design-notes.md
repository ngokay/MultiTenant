# Design notes

## Cache layers

1. **Local data source cache**: stores live `NpgsqlDataSource` instances for fast per-process reuse. Requests use a valid local entry without a Redis call. After its validity window expires, the request checks Redis; a matching version and connection-string fingerprint reuse the existing pool instead of rebuilding it.
2. **Redis configuration cache**: stores tenant configuration as JSON and is shared by API replicas. Cache keys include the selected source (`database` or `vault`).
3. **Selected source on cache miss**: `TenantDatabaseResolution:UseVault` selects the source. Set it to `true` to use HashiCorp Vault KV v2; set it to `false` to use the Master PostgreSQL catalog. The setting is captured when the resolution service starts; restart the API after changing it. The fetched configuration is written to Redis with the configured TTL.

## Concurrency

A per-tenant `SemaphoreSlim` in the application resolution service implements single-flight per process. The data source manager serializes pool creation and rotation behind a short critical section. Each request owns a separate lease; reference counts protect in-flight work during pool rotation and eviction.

Valid local entries avoid Redis calls. After local expiry, Redis hits avoid calls to Vault or the Master catalog. On a Redis miss, same-tenant requests in one API process share a single source lookup; idle per-tenant locks are removed after the last waiter exits. Different API replicas can independently fetch a simultaneous miss; Redis remains the shared cache for subsequent requests.

For Vault mode, the `ETC.Database.Vault` class library uses VaultSharp 1.17.5.1 with token authentication and KV v2. Configure `DatabaseCore:Vault:Address`, `Token`, `KvMount`, and optional `PathPrefix`. The token must come from a deployment secret/environment variable, for example `DatabaseCore__Vault__Token`; it is not checked into appsettings. With an empty prefix, the secret path remains `{tenantCode}` under the configured mount for backward compatibility. The KV v2 secret data must include `connectionString` and a positive, monotonically increasing application `version`; `tenantCode` is optional but is checked when supplied, `isActive` defaults to `true`, and `updatedAt` is optional. Use `https` for Vault except for loopback development. Set `TenantDatabaseResolution:UseVault=true` only when Vault settings and the KV v2 secret are provisioned.

The API invokes `ETC.Database.Vault` to load `DatabaseCore` from KV v2 secret path `DatabaseCore` by default before host startup and poll it every 30 seconds. Secret data may be the DatabaseCore fields directly or a `DatabaseCore` object/string field. The class library owns the configuration provider and refresh hosted service; only Vault bootstrap settings stay outside the payload. A valid change reloads `IOptionsMonitor`; Redis multiplexer and Master/tenant PostgreSQL data sources rotate while draining in-flight uses. See [Vault application config runbook](vault-application-config.md).

`IVaultSecretReader.ReadTenantSecretAsync<T>(path, cancellationToken)` deserializes KV data to the type supplied by the caller. For example, the tenant provider requests `TenantDatabaseVaultSecret`; another consumer can request its own DTO without changing the Vault client implementation.

The VaultSharp client is a lazy singleton: the class library does not contact Vault at application startup, and a client is created on the first Vault read. Token authentication does not renew an expiring token automatically; use a token whose lifetime covers the process or add an approved renewal/authentication method before production rollout. Vault read cancellation stops waiting in the application, but VaultSharp's read API used here does not accept the request cancellation token, so an in-flight network request may continue until its own timeout.

## Versioning

`version` must be monotonically increased on every connection-string or active-state update. If a local pool has a newer version than the cached Redis record, the resolver discards the Redis record and reloads the Master catalog.

## Scope boundaries

The API owns the request lifecycle and scoped EF Core context. Infrastructure owns Redis, Master PostgreSQL access, local pool management and health reporting. Domain and Application do not reference Npgsql, Redis, or ASP.NET Core middleware types.
