-- ============================================================
-- E-Commerce Platform — per-service database creation
-- Target: SQL Server 2022
--
-- Idempotent: safe to re-run. Creates one database per service that
-- owns relational state:
--   AuthDb, UserDb, ProductDb, OrderDb, PaymentDb, NotificationDb
-- (Cart uses Redis; Search uses Elasticsearch; Media uses MinIO.)
--
-- Usage (against a running SQL Server, e.g. the Compose-published
-- instance on host port 1434):
--   sqlcmd -S localhost,1434 -U sa -P <password> -i scripts/init-databases.sql
--
-- Service schemas are created afterwards by EF migrations:
--   bash scripts/migrate-databases.sh
-- ============================================================

IF DB_ID(N'AuthDb') IS NULL
BEGIN
    CREATE DATABASE AuthDb;
    PRINT 'Created AuthDb';
END;

IF DB_ID(N'UserDb') IS NULL
BEGIN
    CREATE DATABASE UserDb;
    PRINT 'Created UserDb';
END;

IF DB_ID(N'ProductDb') IS NULL
BEGIN
    CREATE DATABASE ProductDb;
    PRINT 'Created ProductDb';
END;

IF DB_ID(N'OrderDb') IS NULL
BEGIN
    CREATE DATABASE OrderDb;
    PRINT 'Created OrderDb';
END;

IF DB_ID(N'PaymentDb') IS NULL
BEGIN
    CREATE DATABASE PaymentDb;
    PRINT 'Created PaymentDb';
END;

IF DB_ID(N'NotificationDb') IS NULL
BEGIN
    CREATE DATABASE NotificationDb;
    PRINT 'Created NotificationDb';
END;

PRINT 'All service databases exist.';
