# ETC.Database.MultiTenant (.NET 10)

Demo solution for resolving a tenant PostgreSQL database from the `X-Tenant-Code` request header. It uses **Redis for the tenant configuration cache**, **Master PostgreSQL as the source of truth**, and one long-lived `NpgsqlDataSource` (connection pool) per active tenant and API process.

## Architecture

```text
HTTP request
  X-Tenant-Code + authenticated tenant_code claim
          |
          v
TenantDatabaseMiddleware
          |
          v
TenantDatabaseResolutionService
   | local DataSource cache (valid for 1m)
   | Redis configuration cache (TTL 2m)
   | Master PostgreSQL catalog on Redis miss/error
          |
          v
TenantDataSourceCacheManager
   | one NpgsqlDataSource pool per tenant/version/process
   | ref-counted lease per request
   | safe version rotation + idle LRU eviction + bounded capacity
          |
          v
Scoped CurrentTenantDatabase -> Scoped EF Core DbContext -> PostgreSQL tenant DB
```

### Important connection-pooling behavior

- The application **does not keep one open `NpgsqlConnection` shared across HTTP requests**.
- It retains a singleton `NpgsqlDataSource` per tenant. `NpgsqlDataSource` owns a thread-safe connection pool.
- Each request gets its own scoped `DbContext` and a lease on that tenant's data source. Connections opened by EF Core are returned to the pool when disposed.
- A lease/ref-count prevents a data source from being disposed while a request still uses it. When a tenant's catalog version changes, the old pool is retired and disposed only after its active leases drain.
- Each API replica has its own local data source pools. Redis shares tenant configuration, not live PostgreSQL connections.

## Project structure

```text
src/
  ETC.Database.Domain/          Tenant catalog, Customer, Invoice and InvoiceDetail domain models
  ETC.Database.Application/     CQRS commands/queries/handlers, interfaces, tenant resolution
  ETC.Database.Infrastructure/ Redis, master catalog, Npgsql pool manager, tenant DbContext
  ETC.Database.Api/             Middleware, development auth, thin CQRS API controllers
tests/
  ETC.Database.Infrastructure.Tests/
deploy/postgres/                Master and tenant database initialization SQL
docker-compose.yml              Redis + Master PostgreSQL + two tenant databases
```

## CQRS flow (MediatR)

The API controller does not query `DbContext` directly. It dispatches a command or query through `ISender`:

```text
CustomersController
    |-- sender.Send(new GetCustomersQuery())
    |       `-- GetCustomersQueryHandler -> IApplicationDbContext -> tenant PostgreSQL
    |
    |-- sender.Send(new GetCustomerByIdQuery(id))
    |       `-- GetCustomerByIdQueryHandler -> IApplicationDbContext -> tenant PostgreSQL
    |
    `-- sender.Send(new CreateCustomerCommand(name))
            `-- CreateCustomerCommandHandler -> IApplicationDbContext -> tenant PostgreSQL
```

- **Command** changes tenant data. `CreateCustomerCommand` is handled by `CreateCustomerCommandHandler`.
- **Query** reads data and does not call `SaveChanges`. `GetCustomersQuery` and `GetCustomerByIdQuery` are read-only handlers and use `AsNoTracking`.
- Handlers live in `ETC.Database.Application`; they depend on `IApplicationDbContext`, not on the API project or a concrete tenant `DbContext`.
- `AppDbContext` lives in Infrastructure and is registered as the scoped `IApplicationDbContext` implementation. It receives the current request's `NpgsqlDataSource`, so every handler uses the tenant already resolved by middleware.
- `ISender.Send(..., cancellationToken)` passes the HTTP cancellation token through to EF Core.

To add a feature, add its command/query and handler under `Application/<Feature>/Commands` or `Queries`, then call `sender.Send(...)` from the controller. Do not inject `AppDbContext` into controllers.

## Entity Framework Core integration and migrations

The tenant persistence layer uses **EF Core 10 + Npgsql**:

- `AppDbContext` is registered with `AddDbContext` (scoped), not `AddDbContextPool`. The options contain a tenant-specific `NpgsqlDataSource`; pooling DbContext instances across tenants could reuse options from the wrong tenant.
- `IApplicationDbContext` is the Application-facing persistence abstraction. CQRS handlers use `DbSet<Customer>`, `AsNoTracking()`, LINQ projections, `SingleOrDefaultAsync()` and `SaveChangesAsync()`.
- `CustomerConfiguration` maps the Domain entity to `customers` and keeps SQL table/column/index names in Infrastructure.
- `AppDbContextDesignTimeFactory` is for `dotnet-ef` only. It requires `TENANT_MIGRATION_CONNECTION` explicitly and therefore will not accidentally point tenant migrations at the Master catalog database.
- Each tenant database has its own `__EFMigrationsHistory`. Apply the migration to each tenant database during deployment; do not run migrations on every HTTP request.

### Invoice schema

Each tenant database includes `invoices` and `invoice_details`. The invoice primary key is composite (`id`, `issue_date`); invoice details reference that key through (`invoice_id`, `issue_date`). `invoice_details.id` is generated by PostgreSQL identity. Unique indexes protect the idempotency key, lookup code, series/invoice number pair (when the invoice number is assigned), and line number within an invoice. The `SeriesId` column is stored as supplied; an `InvoiceSeries` table is not part of this source base, so no FK to that table is created. Monetary and quantity fields use PostgreSQL `NUMERIC` without an imposed precision/scale to avoid silently narrowing the supplied model.

The new migration `20261130130000_AddInvoices` is applied independently to each tenant database using the same migration command below. It does not run against the Master catalog.

### Apply migrations to local tenant databases

Run these commands from the solution root. On PowerShell:

```powershell
dotnet tool restore

$env:TENANT_MIGRATION_CONNECTION = "Host=localhost;Port=5433;Database=tenant_001;Username=postgres;Password=dev-password"
dotnet ef database update --project src/ETC.Database.Infrastructure/ETC.Database.Infrastructure.csproj --startup-project src/ETC.Database.Api/ETC.Database.Api.csproj --context AppDbContext

$env:TENANT_MIGRATION_CONNECTION = "Host=localhost;Port=5434;Database=tenant_002;Username=postgres;Password=dev-password"
dotnet ef database update --project src/ETC.Database.Infrastructure/ETC.Database.Infrastructure.csproj --startup-project src/ETC.Database.Api/ETC.Database.Api.csproj --context AppDbContext

Remove-Item Env:TENANT_MIGRATION_CONNECTION
```

On Bash:

```bash
dotnet tool restore
export TENANT_MIGRATION_CONNECTION='Host=localhost;Port=5433;Database=tenant_001;Username=postgres;Password=dev-password'
dotnet ef database update --project src/ETC.Database.Infrastructure/ETC.Database.Infrastructure.csproj --startup-project src/ETC.Database.Api/ETC.Database.Api.csproj --context AppDbContext

export TENANT_MIGRATION_CONNECTION='Host=localhost;Port=5434;Database=tenant_002;Username=postgres;Password=dev-password'
dotnet ef database update --project src/ETC.Database.Infrastructure/ETC.Database.Infrastructure.csproj --startup-project src/ETC.Database.Api/ETC.Database.Api.csproj --context AppDbContext
unset TENANT_MIGRATION_CONNECTION
```

The initial migration uses `CREATE TABLE IF NOT EXISTS`, so it can also bootstrap the `customers` table for databases created by the earlier demo SQL script. The invoice migration adds the invoice tables and their indexes/foreign key to each tenant database. The migration history is still recorded by EF Core. For production, run migrations as a controlled deployment job with a migration-specific database identity; do not grant schema-owner permissions to the normal API runtime identity.

To add a future schema change, update the entity configuration and create a migration while `TENANT_MIGRATION_CONNECTION` points to a representative tenant database:

```bash
dotnet ef migrations add AddCustomerEmail --project src/ETC.Database.Infrastructure/ETC.Database.Infrastructure.csproj --startup-project src/ETC.Database.Api/ETC.Database.Api.csproj --context AppDbContext --output-dir Persistence/Migrations
```

Review the generated migration before applying it to every tenant. If tenant schemas are on different migration versions, track and roll out versions explicitly.

## Swagger UI

Swagger is integrated with **Swashbuckle.AspNetCore 11.0.1**. The package supports `net10.0`; the API project generates XML documentation comments for its controller actions and request models.

- Development: `Swagger:Enabled` is `true` in `appsettings.Development.json`; open `http://localhost:5080/swagger`.
- Other environments: Swagger is disabled by default in `appsettings.json`. Set `Swagger:Enabled` to `true` only when you intentionally want to expose the API documentation, and protect it appropriately in production.
- In Development, click **Authorize** and enter `TENANT_001` or `TENANT_002` in the `TenantCode` field. The demo authentication handler uses `X-Tenant-Code` to create the local development identity.
- In Production, the OpenAPI document requires both the `Bearer` JWT and `TenantCode` header. The supplied `X-Tenant-Code` must match a trusted `tenant_code` claim in that JWT; the tenant middleware enforces this check.

The Swagger middleware is placed before tenant resolution. The tenant middleware explicitly bypasses `/swagger`, so viewing the documentation does not require selecting a tenant database.

## Requirements

- .NET 10 SDK
- Docker Desktop / Docker Engine with Docker Compose

The package versions are centrally managed in `Directory.Packages.props`.

## Run locally

From the solution root:

```bash
docker compose up -d --wait
dotnet restore ETC.Database.sln
dotnet build ETC.Database.sln -c Release
dotnet test ETC.Database.sln -c Release
# Apply EF Core migrations to each tenant DB (see section above)
dotnet run --project src/ETC.Database.Api/ETC.Database.Api.csproj --launch-profile ETC.Database.Api
# Swagger UI opens at http://localhost:5080/swagger in Development
```

The API listens on `http://localhost:5080`. In Development, the included demo authentication handler accepts `X-Tenant-Code` and creates a matching `tenant_code` claim. This is only for local demonstration; it is **not authentication** and must not be enabled in production.

### Try tenant 1

```bash
curl -i http://localhost:5080/api/customers \
  -H "X-Tenant-Code: TENANT_001"
```

### Try tenant 2

```bash
curl -i http://localhost:5080/api/customers \
  -H "X-Tenant-Code: TENANT_002"
```

### Insert a tenant-specific customer

```bash
curl -i -X POST http://localhost:5080/api/customers \
  -H "Content-Type: application/json" \
  -H "X-Tenant-Code: TENANT_001" \
  -d '{"name":"Customer from tenant 001"}'
```

The response includes `tenantCode` and `databaseVersion`, so you can see which tenant database handled the request. The POST endpoint dispatches `CreateCustomerCommand`; GET endpoints dispatch queries.

## Change a tenant's database configuration

Update the Master catalog and increment `version` whenever its connection string or status changes:

```sql
UPDATE tenant_database_catalog
SET connection_string = 'Host=localhost;Port=5434;Database=tenant_002;Username=postgres;Password=dev-password;Pooling=true',
    version = version + 1,
    updated_at = NOW()
WHERE tenant_code = 'TENANT_001';
```

Delete the corresponding Redis entry so all API replicas refresh on their next lookup:

```bash
docker exec etc-redis redis-cli DEL etc:tenant:database:TENANT_001
```

A local data source entry is revalidated against Redis after `LocalDataSourceCacheValidity` (1 minute by default). If the Redis key is deleted after the catalog update, local replicas converge on the next refresh cycle. If the Redis key is not invalidated, the old catalog value can remain until the Redis TTL expires (2 minutes by default). This demo does not include Redis Pub/Sub invalidation; add a durable invalidation channel if you need faster cross-replica propagation.

## Configuration

`src/ETC.Database.Api/appsettings.json` contains demo defaults:

| Setting | Default | Purpose |
|---|---:|---|
| `DatabaseCore:MaximumDataSources` | 100 | Max cached/retiring tenant pools per API process |
| `DatabaseCore:MaximumPoolSize` | 30 | Max physical connections per tenant pool |
| `DatabaseCore:MinimumPoolSize` | 0 | Min connections per tenant pool |
| `DatabaseCore:IdleTimeout` | 10 minutes | Idle pool eviction threshold |
| `DatabaseCore:CapacityWaitTimeout` | 5 seconds | Maximum wait when all pool slots are leased |
| `DatabaseCore:HealthCheckInterval` | 1 minute | Background `SELECT 1` interval for active tenant pools |
| `DatabaseCore:HealthCheckConcurrency` | 10 | Maximum parallel tenant DB health probes |
| `TenantDatabaseResolution:UseVault` | `false` | `true` reads tenant config from VaultSharp/KV v2; `false` reads from the Master PostgreSQL catalog |
| `TenantDatabaseResolution:RedisCacheExpiration` | 2 minutes | Redis catalog entry TTL |
| `TenantDatabaseResolution:LocalDataSourceCacheValidity` | 1 minute | How long a local tenant resolution can bypass Redis |

The selected configuration source is read when the tenant resolution service starts. Restart the API after changing `UseVault`. The selected source must have valid settings: `DatabaseCore:Vault` when enabled, or `DatabaseCore:MasterConnectionString` when disabled.

Application-wide `DatabaseCore` settings are loaded from Vault KV v2 at startup and polled every 30 seconds by default. Set the Vault bootstrap address and token through environment/deployment secrets; the token cannot be loaded from the Vault it authenticates to. The default secret path is `kv/DatabaseCore`, whose secret data can contain the `DatabaseCore` fields directly. See [Vault application config runbook](docs/vault-application-config.md) for the JSON schema, bootstrap settings, and hot-reload behavior.

To enable Vault mode, provide `DatabaseCore:Vault:Address` and `DatabaseCore:Vault:Token` through deployment configuration/secrets; do not put a Vault token in committed appsettings. In PowerShell, for example:

```powershell
$env:DatabaseCore__Vault__Address = "https://vault.example.internal"
$env:DatabaseCore__Vault__Token = "<injected-token>"
```

Configure `KvMount` and optional `PathPrefix` as well. `ETC.Database.Vault` reads KV v2 data containing `connectionString` and a positive, monotonically increasing application `version`. See [design notes](docs/design-notes.md) for path and token-lifetime behavior.

Pool capacity is per process. For example, 3 API replicas × 100 tenant pools × 30 connections is a theoretical upper bound of 9,000 tenant connections. Set these values based on PostgreSQL `max_connections`, tenant activity, and replica count.

## Production checklist

1. Replace the Development header authentication handler with JWT/OIDC authentication. The JWT must contain trusted `tenant_code` claims. Middleware checks that the requested header matches one of those claims.
2. Do not store plaintext database passwords in Redis in production. Store secret references or use a managed secret store; restrict Redis access with TLS/ACL and private networking.
3. Keep connection strings and tokens out of logs. This sample logs tenant codes and pool lifecycle events only.
4. Increment the catalog version on every connection-string or active-state change. Invalidate the Redis key or publish a cross-replica invalidation event.
5. Budget maximum pool size across **all** API replicas and tenants. A data source pool is process-local.
6. Use database credentials with least privilege, TLS to PostgreSQL, and a migration process for each tenant database.
7. Add distributed coordination only if the master catalog load across replicas requires it. The current single-flight lock prevents stampedes within one API process; a cold start can still cause one master lookup per replica.

## Health endpoints

- `GET /health/live`: process liveness only.
- `GET /health/ready`: checks Redis connectivity and reports local pool cache statistics. It does not open a connection to every tenant database on every health probe.
- `TenantDatabaseHealthMonitor`: background worker periodically runs `SELECT 1` against active tenant pools with bounded concurrency. Failures are written to application logs; health probes do not keep otherwise-idle pools warm.

## Reset local demo databases

This removes all local Docker volumes and re-runs the init scripts:

```bash
docker compose down -v
docker compose up -d --wait
```

## Build note

The source package was assembled in an environment without the .NET SDK, so the `dotnet build` and test commands above are provided for local verification and have not been executed here. If your first build reports an error, share the full build output and the failing file/line for a targeted fix.

## Invoice API

The API provides invoice listing, invoice detail lookup and invoice creation. All endpoints use the tenant database selected by `X-Tenant-Code` middleware; invoice data is never queried from the master catalog database.

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/invoices?page=1&pageSize=50` | List invoices with their detail lines (page size max 200) |
| GET | `/api/invoices/{id}?issueDate=2026-11-30T00:00:00Z` | Get one invoice using the composite key `Id + IssueDate` |
| POST | `/api/invoices` | Create an invoice and all detail lines in one EF Core save operation |

### Create invoice example

```http
POST /api/invoices
X-Tenant-Code: TENANT_001
Content-Type: application/json
```

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "seriesId": 1,
  "issueDate": "2026-11-30T00:00:00Z",
  "idempotencyKey": "ORDER-2026-000001",
  "partnerRef": "PARTNER-REF-001",
  "orderNumber": "ORDER-000001",
  "sellerName": "Cong ty ABC",
  "sellerTaxCode": "0101234567",
  "sellerAddress": "Ha Noi, Viet Nam",
  "sellerPhone": "0241234567",
  "sellerEmail": "invoice@example.com",
  "sellerBankAccount": "0123456789",
  "sellerBankName": "Ngan hang ABC",
  "buyerTaxCode": "0107654321",
  "buyerName": "Cong ty XYZ",
  "totalAmount": 1080000,
  "vatAmount": 80000,
  "currencyCode": "VND",
  "details": [
    {
      "no": 1,
      "itemCode": "SP001",
      "itemName": "Dich vu phan mem",
      "unit": "Goi",
      "quantity": 1,
      "unitPrice": 1000000,
      "amount": 1000000,
      "vatRate": "8%",
      "vatAmount": 80000
    }
  ]
}
```

The API generates the UUIDv7 invoice ID and lookup code. `InvoiceNo` remains null until the sequence service assigns it. Signing, tax-submission and invoice statuses are initialized to `1`; `CreatedBy` is taken from the authenticated user (or `api` in the development authentication scheme). `IdempotencyKey` is used to return the existing invoice when the same request key is submitted again. The invoice and its details are saved together.

The `GET /api/invoices/{id}` endpoint requires `issueDate` because the invoice primary key is composite (`Id`, `IssueDate`), and `IssueDate` is also the partition key. Send timestamps in UTC (with `Z`).
