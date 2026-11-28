-- The API connects as adledger_app: data and execute rights only, so the
-- security policy applies to it. The migrator keeps using the owner login.
-- Password comes from the migrator's configuration ($AppPassword$).

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'adledger_app')
BEGIN
    CREATE LOGIN adledger_app WITH PASSWORD = N'$AppPassword$', CHECK_POLICY = OFF;
END
ELSE
BEGIN
    ALTER LOGIN adledger_app WITH PASSWORD = N'$AppPassword$';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'adledger_app')
BEGIN
    CREATE USER adledger_app FOR LOGIN adledger_app;
END
GO

ALTER ROLE db_datareader ADD MEMBER adledger_app;
ALTER ROLE db_datawriter ADD MEMBER adledger_app;
GRANT EXECUTE TO adledger_app;
GO
