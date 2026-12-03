CREATE TABLE IF NOT EXISTS tenant_database_catalog
(
    tenant_code       VARCHAR(100) PRIMARY KEY,
    connection_string TEXT NOT NULL,
    version           BIGINT NOT NULL CHECK (version > 0),
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Demo only: connection strings are stored in the catalog and cached in Redis.
-- Production systems should prefer secret references or an encrypted secret store.
INSERT INTO tenant_database_catalog
    (tenant_code, connection_string, version, is_active, updated_at)
VALUES
    ('TENANT_001', 'Host=localhost;Port=5433;Database=tenant_001;Username=postgres;Password=dev-password;Pooling=true', 1, TRUE, NOW()),
    ('TENANT_002', 'Host=localhost;Port=5434;Database=tenant_002;Username=postgres;Password=dev-password;Pooling=true', 1, TRUE, NOW())
ON CONFLICT (tenant_code) DO NOTHING;
