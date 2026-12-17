BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'Source') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [Source] nvarchar(50) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'FilePath') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [FilePath] nvarchar(1000) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'ImportAttempts') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [ImportAttempts] int NOT NULL CONSTRAINT [DF_SequesterFileLogs_ImportAttempts] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'SkippedExistingCount') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [SkippedExistingCount] bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_SkippedExistingCount] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'AddedDetailsCount') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [AddedDetailsCount] bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_AddedDetailsCount] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'LastError') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [LastError] nvarchar(2000) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[FuzzyMatchedCustomers]', N'MatchedDecisionName') IS NULL EXEC(N'ALTER TABLE [dbo].[FuzzyMatchedCustomers] ADD [MatchedDecisionName] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[FuzzyMatchedCustomers]', N'MatchedDecisionNumbers') IS NULL EXEC(N'ALTER TABLE [dbo].[FuzzyMatchedCustomers] ADD [MatchedDecisionNumbers] nvarchar(1000) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[FuzzyMatchedCustomers]', N'MatchReason') IS NULL EXEC(N'ALTER TABLE [dbo].[FuzzyMatchedCustomers] ADD [MatchReason] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[FuzzyMatchedCustomers]', N'MatchScore') IS NULL EXEC(N'ALTER TABLE [dbo].[FuzzyMatchedCustomers] ADD [MatchScore] int NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BankCustomers_NotMatched' AND object_id = OBJECT_ID(N'[dbo].[BankCustomers]')) EXEC(N'CREATE INDEX [IX_BankCustomers_NotMatched] ON [dbo].[BankCustomers] ([FuzzyMatched]) WHERE [FuzzyMatched] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ExecutedDecisions_ProvisionallySeizedEntityOriginalId' AND object_id = OBJECT_ID(N'[dbo].[ExecutedDecisions]')) EXEC(N'CREATE INDEX [IX_ExecutedDecisions_ProvisionallySeizedEntityOriginalId] ON [dbo].[ExecutedDecisions] ([ProvisionallySeizedEntityOriginalId])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151308_Dec2026SearchImportMatching'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217151308_Dec2026SearchImportMatching', N'10.0.16');
END;

COMMIT;
GO

