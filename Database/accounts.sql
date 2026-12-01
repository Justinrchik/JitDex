SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @lock_result int;
EXEC @lock_result = sys.sp_getapplock
    @Resource = N'JitDex.AccountSchema',
    @LockMode = 'Exclusive',
    @LockOwner = 'Transaction',
    @LockTimeout = 10000;

IF @lock_result < 0
    THROW 50001, 'Could not acquire the account schema lock.', 1;

IF OBJECT_ID(N'dbo.jitdex_accounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.jitdex_accounts (
        id uniqueidentifier NOT NULL PRIMARY KEY,
        email nvarchar(254) COLLATE Latin1_General_100_CI_AS NOT NULL UNIQUE,
        display_name nvarchar(60) NOT NULL,
        password_hash nvarchar(512) NOT NULL
    );
END;

COMMIT TRANSACTION;
