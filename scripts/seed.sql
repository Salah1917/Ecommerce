-- ============================================================
-- E-Commerce Platform — demo identity seed (development only)
-- Tables: AuthDb.user_identities, UserDb.user_profiles
--
-- Prerequisites: databases created (scripts/init-databases.sql) and
-- EF migrations applied (scripts/migrate-databases.sh).
--
-- Usage:
--   sqlcmd -S localhost,1434 -U sa -P <password> -i scripts/seed.sql
--
-- Demo accounts (BCrypt cost 12 hashes verified against the passwords):
--   admin@example.com    / Admin123!
--   customer@example.com / Customer123!
--
-- Idempotent: re-running does not duplicate rows. The catalog is NOT
-- seeded here — see scripts/seed.sh, which creates categories and
-- products through the admin API so ProductCreated events feed the
-- Search Service index.
-- ============================================================

USE AuthDb;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.user_identities WHERE email = N'admin@example.com')
BEGIN
    INSERT INTO dbo.user_identities
        (id, email, password_hash, full_name, role, status,
         failed_login_attempts, lockout_until, created_at, updated_at, last_login_at)
    VALUES
        (N'00000000-0000-4000-8000-000000000001', N'admin@example.com',
         N'$2a$12$TsXXJ0JzlaaZHQ6Kc4yo/uO2e/Ty6IfDEKrNSsca5F9XUSoRSrNiW',
         N'Store Admin', N'admin', N'Active',
         0, NULL, SYSUTCDATETIME(), SYSUTCDATETIME(), NULL);
    PRINT 'Seeded admin identity';
END;

IF NOT EXISTS (SELECT 1 FROM dbo.user_identities WHERE email = N'customer@example.com')
BEGIN
    INSERT INTO dbo.user_identities
        (id, email, password_hash, full_name, role, status,
         failed_login_attempts, lockout_until, created_at, updated_at, last_login_at)
    VALUES
        (N'00000000-0000-4000-8000-000000000002', N'customer@example.com',
         N'$2a$12$Z8W8d8QVvH5YNP3.NoFDX.P8mEt.CE4BGAbBrPxSTTpwh4Meeh5cC',
         N'Demo Customer', N'customer', N'Active',
         0, NULL, SYSUTCDATETIME(), SYSUTCDATETIME(), NULL);
    PRINT 'Seeded customer identity';
END;
GO

USE UserDb;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.user_profiles WHERE email = N'admin@example.com')
BEGIN
    INSERT INTO dbo.user_profiles
        (id, email, full_name, role, status, phone, avatar_url, created_at, updated_at)
    VALUES
        (N'00000000-0000-4000-8000-000000000001', N'admin@example.com',
         N'Store Admin', N'admin', N'Active', NULL, NULL,
         SYSUTCDATETIME(), SYSUTCDATETIME());
    PRINT 'Seeded admin profile';
END;

IF NOT EXISTS (SELECT 1 FROM dbo.user_profiles WHERE email = N'customer@example.com')
BEGIN
    INSERT INTO dbo.user_profiles
        (id, email, full_name, role, status, phone, avatar_url, created_at, updated_at)
    VALUES
        (N'00000000-0000-4000-8000-000000000002', N'customer@example.com',
         N'Demo Customer', N'customer', N'Active', NULL, NULL,
         SYSUTCDATETIME(), SYSUTCDATETIME());
    PRINT 'Seeded customer profile';
END;
GO

PRINT 'Identity seed complete.';
