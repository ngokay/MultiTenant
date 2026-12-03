# Design notes

## Cache layers

1. **Local data source cache**: stores live `NpgsqlDataSource` instances for fast per-process reuse. Requests use a valid local entry without a Redis call. After its validity window expires, the request checks Redis; a matching version and connection-string fingerprint reuse the existing pool instead of rebuilding it.
2. **Redis configuration cache**: stores tenant configuration as JSON and is shared by API replicas. Cache keys include the selected source (`database` or `vault`).
3. **Selected source on cache miss**: `TenantDatabaseResolution:UseVault` selects the source. Set it to `true` to use HashiCorp Vault KV v2; set it to `false` to use the Master PostgreSQL catalog. The setting is captured when the resolution service starts; restart the API after changing it. The fetched configuration is written to Redis with the configured TTL.

## Concurrency

A per-tenant `SemaphoreSlim` in the application resolution service implements single-flight per process. The data source manager serializes pool creation and rotation behind a short critical section. Each request owns a separate lease; reference counts protect in-flight work during pool rotation and eviction.

Valid local entries avoid Redis calls. After local expiry, Redis hits avoid calls to Vault or the Master catalog. On a Redis miss, same-tenant requests in one API process share a single source lookup; idle per-tenant locks are removed after the last waiter exits. Different API replicas can independently fetch a simultaneous miss; Redis remains the shared cache for subsequent requests.

For Vault mode, configure `DatabaseCore:Vault:Address`, `Token`, `KvMount`, and `PathPrefix`. The token should come from a deployment secret/environment variable, for example `DatabaseCore__Vault__Token`. The provider expects a KV v2 secret at `{KvMount}/{PathPrefix}/{tenantCode}` whose data includes `connectionString` and a monotonically increasing `version`; `isActive` defaults to `true`, and `updatedAt` is optional. Use `https` for Vault except for loopback development.

## Versioning

`version` must be monotonically increased on every connection-string or active-state update. If a local pool has a newer version than the cached Redis record, the resolver discards the Redis record and reloads the Master catalog.

## Scope boundaries

The API owns the request lifecycle and scoped EF Core context. Infrastructure owns Redis, Master PostgreSQL access, local pool management and health reporting. Domain and Application do not reference Npgsql, Redis, or ASP.NET Core middleware types.
