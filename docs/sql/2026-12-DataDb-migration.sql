BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'Source') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [Source] nvarchar(50) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'FilePath') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [FilePath] nvarchar(1000) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'ImportAttempts') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [ImportAttempts] int NOT NULL CONSTRAINT [DF_SequesterFileLogs_ImportAttempts] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'SkippedExistingCount') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [SkippedExistingCount] bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_SkippedExistingCount] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'AddedDetailsCount') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [AddedDetailsCount] bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_AddedDetailsCount] DEFAULT 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[SequesterFileLogs]', N'LastError') IS NULL EXEC(N'ALTER TABLE [dbo].[SequesterFileLogs] ADD [LastError] nvarchar(2000) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchFullName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchFullName] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchFullNameCompact') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchFullNameCompact] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchFirstName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchFirstName] nvarchar(200) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchFatherName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchFatherName] nvarchar(200) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchLastName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchLastName] nvarchar(200) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchMotherName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchMotherName] nvarchar(200) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchNationalNumber') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchNationalNumber] nvarchar(200) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'SearchIndexVersion') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [SearchIndexVersion] tinyint NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[LegalPeople]', N'SearchName') IS NULL EXEC(N'ALTER TABLE [dbo].[LegalPeople] ADD [SearchName] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[LegalPeople]', N'SearchNameCompact') IS NULL EXEC(N'ALTER TABLE [dbo].[LegalPeople] ADD [SearchNameCompact] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[LegalPeople]', N'SearchIndexVersion') IS NULL EXEC(N'ALTER TABLE [dbo].[LegalPeople] ADD [SearchIndexVersion] tinyint NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[provisionallySeizedEntities]', N'SearchNumbers') IS NULL EXEC(N'ALTER TABLE [dbo].[provisionallySeizedEntities] ADD [SearchNumbers] nvarchar(400) NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[provisionallySeizedEntities]', N'SearchIndexVersion') IS NULL EXEC(N'ALTER TABLE [dbo].[provisionallySeizedEntities] ADD [SearchIndexVersion] tinyint NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Person]', N'FirstLastName') IS NULL EXEC(N'ALTER TABLE [dbo].[Person] ADD [FirstLastName] AS LTRIM(RTRIM(CONCAT(FirstName, Space(1), LastName))) PERSISTED');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_provisionallySeizedEntities_ProvisionallySeizedEntityOriginalId' AND object_id = OBJECT_ID(N'[dbo].[provisionallySeizedEntities]')) EXEC(N'CREATE INDEX [IX_provisionallySeizedEntities_ProvisionallySeizedEntityOriginalId] ON [dbo].[provisionallySeizedEntities] ([ProvisionallySeizedEntityOriginalId])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DesisionSequesterDetailsElements_OriginalDesisionSequesterDetailsElementId' AND object_id = OBJECT_ID(N'[dbo].[DesisionSequesterDetailsElements]')) EXEC(N'CREATE INDEX [IX_DesisionSequesterDetailsElements_OriginalDesisionSequesterDetailsElementId] ON [dbo].[DesisionSequesterDetailsElements] ([OriginalDesisionSequesterDetailsElementId])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Person_OriginalPersonId' AND object_id = OBJECT_ID(N'[dbo].[Person]')) EXEC(N'CREATE INDEX [IX_Person_OriginalPersonId] ON [dbo].[Person] ([OriginalPersonId])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Person_NotMatched' AND object_id = OBJECT_ID(N'[dbo].[Person]')) EXEC(N'CREATE INDEX [IX_Person_NotMatched] ON [dbo].[Person] ([FuzzyMatched]) WHERE [FuzzyMatched] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Passports_NotMatched' AND object_id = OBJECT_ID(N'[dbo].[Passports]')) EXEC(N'CREATE INDEX [IX_Passports_NotMatched] ON [dbo].[Passports] ([FuzzyMatched]) WHERE [FuzzyMatched] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LegalPeople_NotMatched' AND object_id = OBJECT_ID(N'[dbo].[LegalPeople]')) EXEC(N'CREATE INDEX [IX_LegalPeople_NotMatched] ON [dbo].[LegalPeople] ([FuzzyMatched]) WHERE [FuzzyMatched] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Person_SearchFullNameCompact' AND object_id = OBJECT_ID(N'[dbo].[Person]')) EXEC(N'CREATE INDEX [IX_Person_SearchFullNameCompact] ON [dbo].[Person] ([SearchFullNameCompact])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Person_SearchNationalNumber' AND object_id = OBJECT_ID(N'[dbo].[Person]')) EXEC(N'CREATE INDEX [IX_Person_SearchNationalNumber] ON [dbo].[Person] ([SearchNationalNumber])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LegalPeople_SearchNameCompact' AND object_id = OBJECT_ID(N'[dbo].[LegalPeople]')) EXEC(N'CREATE INDEX [IX_LegalPeople_SearchNameCompact] ON [dbo].[LegalPeople] ([SearchNameCompact])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_provisionallySeizedEntities_SearchNumbers' AND object_id = OBJECT_ID(N'[dbo].[provisionallySeizedEntities]')) EXEC(N'CREATE INDEX [IX_provisionallySeizedEntities_SearchNumbers] ON [dbo].[provisionallySeizedEntities] ([SearchNumbers])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151303_Dec2026SearchImportMatching'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217151303_Dec2026SearchImportMatching', N'10.0.16');
END;

COMMIT;
GO

