-- TODO
-- ABSTRACT 95 PERCENTAGES (ufn_SKBFuzzySearchPartialRatio & ufn_SKBFuzzySearchRatio)
-- USE PartialRatio & lower custom parameter percentage for CompanyName
-- UNCOMMENT DatabaseInstanceOfCustomerCheckerData FOR VALUE 1 IN TEMP TABLES CREATION
-- EF index attributes for key attributes (OriginalX)

-------------------------------------------------------------
----------------- STORED PROCEDURE CREATION -----------------
-------------------------------------------------------------
USE [CustomerCheckerApp] -- important, since CREATE/ALTER/DROP PROCEDURE does not allow specifying the database name as a prefix to the object name.
GO
------------------------------------
---- DROP all Stored Procedures ----
------------------------------------

-- DROP User Stored Procedure if needed (usp_DoFuzzyMatchPartial)
IF OBJECT_ID('dbo.usp_DoFuzzyMatchPartial', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_DoFuzzyMatchPartial;
GO
-- DROP User Stored Procedures if needed (usp_DoFuzzyMatchComplete)
IF OBJECT_ID('dbo.usp_DoFuzzyMatchComplete', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_DoFuzzyMatchComplete;
GO
-- DROP User Stored Procedure if needed (usp_ExtractFuzzyMatchCustomersFullData)
IF OBJECT_ID('dbo.usp_ExtractFuzzyMatchCustomersFullData', 'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_ExtractFuzzyMatchCustomersFullData;
GO

----------------------------------------
---- CREATE usp_DoFuzzyMatchPartial ----
----------------------------------------
-- CREATE User Stored Procedure (usp_DoFuzzyMatchPartial)
--
-- DO NOT CALL THIS PROCEDURE DIRECTLY OUTSIDE usp_DoFuzzyMatchComplete
-- usp_DoFuzzyMatchPartial is called from usp_DoFuzzyMatchComplete
--
-- Funcitonalities:
-- TODO
--
-- NOTES:
--  1. Temporary Tables are used because: A. They are indexed (unlike Table Variables) B. They are scoped/scope-bound (per-session/per-connection basis) within the scope of the creating/calling Stored Procedure, so no thrading/shared-state issues should arise. C. They are automatically dropped at the end of their lifetime/scope/session/connection (but we are dropping them manually anyways:)
-- TODO
CREATE PROCEDURE dbo.usp_DoFuzzyMatchPartial
    @DatabaseInstanceOfCustomerCheckerData TINYINT = 1, -- 1 or 2: specify which instance of CustomerCheckerData database to use (CustomerCheckerData1 or CustomerCheckerData2)
    @FuzzyMatchThreshold SMALLINT = 95, -- 0-100: percentage of FuzzyMatch threshold. Highly recommended not to change this flag from its default value (95). If changed from the last full re-scan, then `DatabaseInstanceOfCustomerCheckerData` should be set to TRUE to do a full re-scan.
    @MatchOnlyNewBankCustomers BIT = 0, -- true: match new BankCustomers that are unvisited (FuzzyMatched is FALSE) and UPDATE FuzzyMatched to TRUE
    @MatchOnlyNewDecisions BIT = 0, -- true: match new decisions (Person, Passports, LegalPeople) that are unvisited (FuzzyMatched is FALSE) and UPDATE FuzzyMatched to TRUE
    @CustomerRowsNumberToUse INT = NULL, -- NULL OR [0~SELECT COUNT(BankCustomers)]: null or constant number representing of BankCustomers rows to iterate. Useful when doing partial cumulative matching. Use NULL as * (iterating over all rows)
    @FuzzyMatchOperationGUID uniqueidentifier = NULL -- GUID/UniqueIdentifier used for logging, goal is to group logs of usp_DoFuzzyMatchComplete & usp_DoFuzzyMatchPartial that were generated from the same initial invokation of usp_DoFuzzyMatchComplete. Should be initialized from outside Stored Proc
--WITH RECOMPILE -- https://docs.microsoft.com/en-us/sql/t-sql/statements/create-procedure-transact-sql?view=sql-server-ver15#Recompile
AS
    -- Performance enhancement: we are not interested in knowing how many "x rows effected" in results tab output
    SET NOCOUNT ON;

    DECLARE @log_guid uniqueidentifier ;
    SET @log_guid = CONVERT(uniqueidentifier, @FuzzyMatchOperationGUID);

    -- DROP TempX Tables if needed before creation
    IF (SELECT OBJECT_ID('TempDB..#TempCustomer')) IS NOT NULL
        DROP TABLE #TempCustomer;
    IF (SELECT OBJECT_ID('TempDB..#TempPerson')) IS NOT NULL
        DROP TABLE #TempPerson;
    IF (SELECT OBJECT_ID('TempDB..#TempPersonUnique')) IS NOT NULL
        DROP TABLE #TempPersonUnique;
    IF (SELECT OBJECT_ID('TempDB..#TempPassport')) IS NOT NULL
        DROP TABLE #TempPassport;
    IF (SELECT OBJECT_ID('TempDB..#TempCompany')) IS NOT NULL
        DROP TABLE #TempCompany;
    IF (SELECT OBJECT_ID('TempDB..#TempFuzzyMatchedCustomers')) IS NOT NULL
        DROP TABLE #TempFuzzyMatchedCustomers;

    -- CREATE TempX Tables
    -- NOTES:
    --        Temporary tables are used to do more conditioning on input tables & allow delayed insertion
    --        #Local_Temporary_Table are used to denote local temporary table (session/connection) and not global with two hashtags ##Global_Temporary_Table
    --
    -- Temp.1 INPUT TEMP TABLES CREATION
    -----------------------
    -- CREATE #TempCustomer without data (since we can't have two "SELECT INTO" on the same temp table even if they are separated by if-else conditional)
    SELECT
            AgentNumber, BasicFileNumber, AgentName, NationalNumber, FamilyNumber, TemporaryCardNumber, PassportNumber, CompanyName, CompanyRecord
    INTO #TempCustomer
        FROM [CustomerCheckerApp].[dbo].[BankCustomers] as bc
        WHERE 1 = 0;
    -- UPDATE #TempCustomer with data ("INSERT INTO")
    IF(@CustomerRowsNumberToUse IS NOT NULL AND @CustomerRowsNumberToUse >= 0)
    BEGIN
        -- Grab specific number of BankCustomer rows (SELECT TOP(number) FROM BankCustomers)
        INSERT INTO #TempCustomer (AgentNumber, BasicFileNumber, AgentName, NationalNumber, FamilyNumber, TemporaryCardNumber, PassportNumber, CompanyName, CompanyRecord)
        SELECT TOP(@CustomerRowsNumberToUse) AgentNumber, BasicFileNumber, AgentName, NationalNumber, FamilyNumber, TemporaryCardNumber, PassportNumber, CompanyName, CompanyRecord
        FROM [CustomerCheckerApp].[dbo].[BankCustomers] as bc
        WHERE bc.FuzzyMatched = IIF(@MatchOnlyNewBankCustomers = 1, 0, bc.FuzzyMatched); -- @MatchOnlyNewBankCustomers: TRUE implies visiting non-matched customer rows (newly added thus unmatched). FALSE implies visiting all customer rows (required when checking new decisions against ALL customer rows)
    END
    ELSE
    BEGIN
        -- Grab all BankCustomer rows (SELECT * FROM BankCustomers)
        INSERT INTO #TempCustomer (AgentNumber, BasicFileNumber, AgentName, NationalNumber, FamilyNumber, TemporaryCardNumber, PassportNumber, CompanyName, CompanyRecord)
        SELECT AgentNumber, BasicFileNumber, AgentName, NationalNumber, FamilyNumber, TemporaryCardNumber, PassportNumber, CompanyName, CompanyRecord
        FROM [CustomerCheckerApp].[dbo].[BankCustomers] as bc
        WHERE bc.FuzzyMatched = IIF(@MatchOnlyNewBankCustomers = 1, 0, bc.FuzzyMatched); -- @MatchOnlyNewBankCustomers: TRUE implies visiting non-matched customer rows (newly added thus unmatched). FALSE implies visiting all customer rows (required when checking new decisions against ALL customer rows)
    END

    -- #CustomerCheckerData instance chooser using DatabaseInstanceOfCustomerCheckerData (#CustomerCheckerData1 OR CustomerCheckerData2?)
    IF (@DatabaseInstanceOfCustomerCheckerData = 1)
    BEGIN
        -- TODO uncomment CustomerCheckerData1 block after migration of new fields from CustomerCheckerData2
        print(N'[WARNING]: missing implementation of Temp Tables within `usp_DoFuzzyMatchPartial`');
        /*
        -- #TempPerson
        SELECT OriginalPersonId, FullName, NationalNumber, FamilyNumber, TemporaryCardNumber, FuzzyMatched
        INTO #TempPerson
        FROM
            [CustomerCheckerData1].[dbo].[Person] as p
        WHERE p.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, p.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
        -- #TempPersonUnique
        SELECT DISTINCT(OriginalPersonId), FullName, NationalNumber, FamilyNumber, TemporaryCardNumber
        INTO #TempPersonUnique
        FROM #TempPerson; -- no need to check FuzzyMatched (already checked by TempPerson)
        -- #TempPassport
        SELECT OriginalPassportId, PassportNumber
        INTO #TempPassport
        FROM [CustomerCheckerData1].[dbo].[Passports] as p
        WHERE p.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, p.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
        -- #TempCompany
        SELECT OriginalLegalPersonId, Name, CompanyRecord
        INTO #TempCompany
        FROM [CustomerCheckerData1].[dbo].[LegalPeople] as lp
        WHERE lp.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, lp.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
        */
    END
    ELSE IF (@DatabaseInstanceOfCustomerCheckerData = 2)
    BEGIN
        -- #TempPerson
        SELECT OriginalPersonId, FullName, NationalNumber, FamilyNumber, TemporaryCardNumber, FuzzyMatched
        INTO #TempPerson
        FROM
            [CustomerCheckerData2].[dbo].[Person] as p
        WHERE p.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, p.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
        -- #TempPersonUnique
        SELECT DISTINCT(OriginalPersonId), FullName, NationalNumber, FamilyNumber, TemporaryCardNumber
        INTO #TempPersonUnique
        FROM #TempPerson; -- no need to check FuzzyMatched (already checked by TempPerson)
        -- #TempPassport
        SELECT OriginalPassportId, PassportNumber
        INTO #TempPassport
        FROM [CustomerCheckerData2].[dbo].[Passports] as p
        WHERE p.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, p.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
        -- #TempCompany
        SELECT OriginalLegalPersonId, Name, CompanyRecord
        INTO #TempCompany
        FROM [CustomerCheckerData2].[dbo].[LegalPeople] as lp
        WHERE lp.FuzzyMatched = IIF(@MatchOnlyNewDecisions = 1, 0, lp.FuzzyMatched); -- @MatchOnlyNewDecisions: TRUE implies visiting non-matched decision rows. FALSE implies visiting all decision rows
    END -- #CustomerCheckerData instance chooser END
    -- Temp.2 OUTPUT TEMP TABLES CREATION
    ------------------------
    CREATE TABLE #TempFuzzyMatchedCustomers(
        -- PK
        Id INT IDENTITY(1,1) PRIMARY KEY,
        -- BankCustomer
        OriginalBankCustomerAgentNumber NVARCHAR(512),
        OriginalBankCustomerBasicFileNumber NVARCHAR(512),
        -- DecisionTables
        OriginalLegalPersonId INT NULL,
        OriginalPassportId INT NULL,
        OriginalPersonId INT NULL,
        -- Matching specifier
        MatchedName BIT NULL,
        MatchedNationalNumber BIT NULL,
        MatchedFamilyNumber BIT NULL,
        MatchedTemporaryCardNumber BIT NULL,
        MatchedPassportNumber BIT NULL,
        MatchedCompanyName BIT NULL,
        MatchedCompanyRecord BIT NULL,
    );

    -----------------------------------
    ---- ACTUAL MATCHING GOES HERE ----
    -----------------------------------

    BEGIN -- PHASE 1 MATCH Decisions
    -- MATCH / SELECT: customers, person, passport, legalperson
    -- CACHE MATCHES / INSERT INTO TEMP TABLES: #FuzzyMatchedCustomers to indicate matches (also include SP parameters)

        BEGIN -- #Partial.1 #FullName #Person
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, OriginalPersonId, MatchedName)
            SELECT
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                P.OriginalPersonId,
                1 -- MatchedName TRUE
            FROM #TempPersonUnique P
            CROSS APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
            ) BC
            WHERE
                [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchPartialRatio(P.FullName, BC.AgentName, @FuzzyMatchThreshold) = 1;
        END

        BEGIN -- #Partial.2 #NationalNumber #Person
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, OriginalPersonId, MatchedNationalNumber)
            SELECT
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                P.OriginalPersonId,
                1 -- MatchedNationalNumber TRUE
            FROM #TempPersonUnique P
            CROSS APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.NationalNumber IS NOT NULL
                    AND LEN(BCInner.NationalNumber) > 2
            ) BC
            WHERE
                P.NationalNumber IS NOT NULL
                AND LEN(P.NationalNumber) > 2
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchRatio(P.NationalNumber, BC.NationalNumber, 95) = 1
        END

        BEGIN -- #Partial.3 #TemporaryCardNumber #Person
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, OriginalPersonId, MatchedTemporaryCardNumber)
            SELECT
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                P.OriginalPersonId,
                1 -- MatchedTemporaryCardNumber TRUE
            FROM #TempPersonUnique P
            CROSS APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.TemporaryCardNumber IS NOT NULL
            ) BC
            WHERE
                P.TemporaryCardNumber IS NOT NULL
                AND LEN(P.TemporaryCardNumber) > 2
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchRatio(P.TemporaryCardNumber, BC.TemporaryCardNumber, 95) = 1;
        END

        BEGIN -- #Partial.4 #FamilyNumber #Person
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, OriginalPersonId, MatchedFamilyNumber)
            SELECT
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                P.OriginalPersonId,
                1 -- MatchedFamilyNumber TRUE
            FROM #TempPersonUnique P
            OUTER APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.FamilyNumber IS NOT NULL
            ) BC
            WHERE
                P.FamilyNumber IS NOT NULL
                AND LEN(P.FamilyNumber) > 2
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchRatio(P.FamilyNumber, BC.FamilyNumber, 95) = 1;
        END

        BEGIN -- #Partial.5 #PassportNumber #Passport
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalPassportId, OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, MatchedPassportNumber)
            SELECT
                DISTINCT(P.OriginalPassportId),
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                1 -- MatchedPassportNumber TRUE
            FROM #TempPassport P
            OUTER APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.PassportNumber IS NOT NULL
                    AND LEN(BCInner.PassportNumber) > 2
            ) BC
            WHERE
                P.PassportNumber IS NOT NULL
                AND LEN(P.PassportNumber) > 2
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchRatio(P.PassportNumber, BC.PassportNumber, 95) = 1;
        END

        BEGIN -- #Partial.6 #CompanyName #LegalPerson
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalLegalPersonId, OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, MatchedCompanyName)
            SELECT
                DISTINCT(Comp.OriginalLegalPersonId),
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                1 -- MatchedCompanyName TRUE
            FROM #TempCompany Comp
            OUTER APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.CompanyName IS NOT NULL
            ) BC
            WHERE
                Comp.Name IS NOT NULL
                AND LEN(Comp.Name) > 2
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchPartialRatio(Comp.Name, BC.CompanyName, 95) = 1;
        END

        BEGIN -- #Partial.7 #CompanyRecord #LegalPerson
            INSERT INTO #TempFuzzyMatchedCustomers (OriginalLegalPersonId, OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber, MatchedCompanyRecord)
            SELECT
                DISTINCT(Comp.OriginalLegalPersonId),
                BC.AgentNumber AS CustomerAgentNumber,
                BC.BasicFileNumber AS CustomerBasicFileNumber,
                1 -- MatchedCompanyRecord TRUE
            FROM #TempCompany Comp
            OUTER APPLY
            (
                SELECT *
                FROM #TempCustomer BCInner
                WHERE
                    BCInner.CompanyRecord IS NOT NULL
            ) BC
            WHERE
                Comp.CompanyRecord IS NOT NULL
                AND [CustomerCheckerApp].[dbo].ufn_SKBFuzzySearchRatio(Comp.CompanyRecord, BC.CompanyRecord, 95) = 1;
        END

    END -- PHASE 1 END


    BEGIN -- PHASE 2 INSERT Matches [CustomerCheckerApp.FuzzyMatchedCustomers]

    INSERT INTO [CustomerCheckerApp].[dbo].[FuzzyMatchedCustomers]
    (
        -- ID's
        OriginalBankCustomerAgentNumber,
        OriginalBankCustomerBasicFileNumber,
        -- Matching Specifiers
        MatchedName,
        MatchedNationalNumber,
        MatchedFamilyNumber,
        MatchedTemporaryCardNumber,
        MatchedPassportNumber,
        MatchedCompanyName,
        MatchedCompanyRecord,
        -- FuzzyMatchThreshold
        MatchingThresholdUsed,
        -- MatchingDateTime
        MatchingDateTime
    )
    SELECT
        -- ID's
        BC.OriginalBankCustomerAgentNumber,
        BC.OriginalBankCustomerBasicFileNumber,
        -- Matching Specifiers
        BC.MatchedName,
        BC.MatchedNationalNumber,
        BC.MatchedFamilyNumber,
        BC.MatchedTemporaryCardNumber,
        BC.MatchedPassportNumber,
        BC.MatchedCompanyName,
        BC.MatchedCompanyRecord,
        -- FuzzyMatchThreshold
        @FuzzyMatchThreshold,
        -- MatchingDateTime
        GETDATE()
    FROM #TempFuzzyMatchedCustomers AS BC;

    END -- PHASE 2 END


    BEGIN -- PHASE 3 UPDATE Customers FuzzyMatched flag [CustomerCheckerApp.BankCustomers]. Essentially marking specified BankCustomers as visited/matched so we don't go over them again.

    UPDATE [CustomerCheckerApp].[dbo].[BankCustomers]
    SET
        FuzzyMatched = 1
        FROM [CustomerCheckerApp].[dbo].[BankCustomers] BC
        INNER JOIN #TempCustomer TempBC
        ON BC.AgentNumber = TempBC.AgentNumber AND BC.BasicFileNumber = TempBC.BasicFileNumber;

    END -- PHASE 3 END


    BEGIN -- PHASE 4 UPDATE Decisions FuzzyMatched flag [CustomerCheckerData1] or [CustomerCheckerData1]. Essentially marking specified Person/Passports/LegalPeople as visited/matched so we don't go over them again.

    -- CustomerCheckerData1 OR CustomerCheckerData2?
    IF (@DatabaseInstanceOfCustomerCheckerData = 1)
    BEGIN
        -- TODO uncomment CustomerCheckerData1 block after migration of new fields from CustomerCheckerData2
        print(N'[WARNING]: PHASE 4 UPDATE migrate CustomerCheckerData1 to be like CustomerCheckerData2 fields (FuzzyMathced is missing)');
        /*
        -- 4.1 Person: FullName, NationalNumber, TemporaryCardNumber, FamilyNumber
        UPDATE [CustomerCheckerData1].[dbo].[Person]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData1].[dbo].[Person] P
            INNER JOIN #TempPerson TempP
            ON P.OriginalPersonId = TempP.OriginalPersonId;

        -- 4.2 Passport: PassportNumber
        UPDATE [CustomerCheckerData1].[dbo].[Passports]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData1].[dbo].[Passports] P
            INNER JOIN #TempPassport TempP
            ON P.OriginalPassportId = TempP.OriginalPassportId;

        -- 4.3 LegalPerson: CompanyName, CompanyRecord
        UPDATE [CustomerCheckerData1].[dbo].[LegalPeople]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData1].[dbo].[LegalPeople] LP
            INNER JOIN #TempCompany TempC
            ON LP.OriginalLegalPersonId = TempC.OriginalLegalPersonId;
        */
    END
    ELSE IF (@DatabaseInstanceOfCustomerCheckerData = 2)
    BEGIN
        -- 4.1 Person: FullName, NationalNumber, TemporaryCardNumber, FamilyNumber
        UPDATE [CustomerCheckerData2].[dbo].[Person]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData2].[dbo].[Person] P
            INNER JOIN #TempPerson TempP
            ON P.OriginalPersonId = TempP.OriginalPersonId;

        -- 4.2 Passport: PassportNumber
        UPDATE [CustomerCheckerData2].[dbo].[Passports]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData2].[dbo].[Passports] P
            INNER JOIN #TempPassport TempP
            ON P.OriginalPassportId = TempP.OriginalPassportId;

        -- 4.3 LegalPerson: CompanyName, CompanyRecord
        UPDATE [CustomerCheckerData2].[dbo].[LegalPeople]
        SET
            FuzzyMatched = 1
            FROM [CustomerCheckerData2].[dbo].[LegalPeople] LP
            INNER JOIN #TempCompany TempC
            ON LP.OriginalLegalPersonId = TempC.OriginalLegalPersonId;
    END

    END -- PHASE 4 END
    -----------------------------------
    ---- ACTUAL MATCHING ENDS HERE ----
    -----------------------------------

    -- #LOGGING with FuzzyMatchingLog (usp_DoFuzzyMatchPartial)
    INSERT INTO
    [CustomerCheckerApp].[dbo].[FuzzyMatchingLogs] (
        FuzzyMatchOperationGUID,
        -- common params
        DatabaseInstanceOfCustomerCheckerData,
        FuzzyMatchThreshold,
        CustomerRowsNumberToUse,
        -- partial proc params
        MatchOnlyNewBankCustomers,
        MatchOnlyNewDecisions,
        -- TempTables Stats
        MatchingStatsTempCustomerCount,
        MatchingStatsTempPersonCount,
        MatchingStatsTempPersonUniqueCount,
        MatchingStatsTempPassportCount,
        MatchingStatsTempCompanyCount,
        MatchingStatsTempFuzzyMatchedCustomersCount
    )
    VALUES
    (
        @FuzzyMatchOperationGUID,
        -- common params
        @DatabaseInstanceOfCustomerCheckerData,
        @FuzzyMatchThreshold,
        @CustomerRowsNumberToUse,
        -- partial proc params
        @MatchOnlyNewBankCustomers,
        @MatchOnlyNewDecisions,
        -- TempTables Stats
        (SELECT COUNT(*) FROM #TempCustomer),
        (SELECT COUNT(*) FROM #TempPerson),
        (SELECT COUNT(*) FROM #TempPersonUnique),
        (SELECT COUNT(*) FROM #TempPassport),
        (SELECT COUNT(*) FROM #TempCompany),
        (SELECT COUNT(*) FROM #TempFuzzyMatchedCustomer)
    );

    -- DROP TempX Tables
    DROP TABLE #TempCustomer;
    DROP TABLE #TempPerson;
    DROP TABLE #TempPersonUnique;
    DROP TABLE #TempPassport;
    DROP TABLE #TempCompany;
    DROP TABLE #TempFuzzyMatchedCustomers;
GO

-----------------------------------------
---- CREATE usp_DoFuzzyMatchComplete ----
-----------------------------------------
-- CREATE User Stored Procedure (usp_DoFuzzyMatchComplete)
--
-- usp_DoFuzzyMatchComplete: is a wrapper for usp_DoFuzzyMatchPartial
--
-- Functionalities:
--  1. Visits [CustomerCheckerApp.BankCustomers], updating every row that is not visited/matched where row's FuzzyMatched flag is FALSE, and sets its to TRUE.
--  2. Visits the following DecisionTables ([CustomerCheckerData1] or [CustomerCheckerData2] depending on supplied parameter), updating every row that is not visited/matched where the row's FuzzyMatched flag is FALSE, and sets its to TRUE.
--      2.1 [Person]
--      2.2 [Passports]
--      2.3 [LegalPeople]
--  3. OPTIONAL: Resets FuzzyMatched flag (thus, forces a full re-scan) by settings `ResetCustomersFuzzyMatchedFlag` to TRUE
CREATE PROCEDURE dbo.usp_DoFuzzyMatchComplete
    @DatabaseInstanceOfCustomerCheckerData TINYINT = 2, -- 1 or 2: specify which instance of CustomerCheckerData database to use (CustomerCheckerData1 or CustomerCheckerData2)
    @FuzzyMatchThreshold SMALLINT = 95, -- 0-100: percentage of FuzzyMatch threshold. Highly recommended NOT to change this flag from its default value (95). If changed from the last full re-scan threshold value, then `DatabaseInstanceOfCustomerCheckerData` MUST be set to TRUE also to do a full re-scan and have a consistent DB state.
    @CustomerRowsNumberToUse INT = NULL, -- NULL OR [0~SELECT COUNT(BankCustomers)]: null or constant number representing of BankCustomers rows to iterate. Useful when doing partial cumulative matching. Use NULL as * (iterating over all rows)
    @BilateralCustomerDecisionCheck BIT = 1, -- true: check Customers against all Decisions then Decisions against all Customers. false: check ONLY Customers against all decisions
    @ResetCustomersFuzzyMatchedFlag BIT = 0, -- true: reset all FuzzyMatched flag on all customers & decisions rows (full re-scan), may also TRUNCATE & resets FuzzyMatchedCustomers
    @FuzzyMatchOperationGUID uniqueidentifier = NULL -- GUID/UniqueIdentifier used for logging, goal is to group logs of usp_DoFuzzyMatchComplete & usp_DoFuzzyMatchPartial that were generated from the same initial invokation of usp_DoFuzzyMatchComplete. Should be initialized from outside Stored Proc
--WITH RECOMPILE -- https://docs.microsoft.com/en-us/sql/t-sql/statements/create-procedure-transact-sql?view=sql-server-ver15#Recompile
AS
    -- Performance enhancement: we are not interested in knowing how many "x rows effected" in results tab output
    SET NOCOUNT ON;

    DECLARE @log_guid uniqueidentifier ;
    SET @log_guid = CONVERT(uniqueidentifier, @FuzzyMatchOperationGUID);

    -- #LOGGING with FuzzyMatchingLog (usp_DoFuzzyMatchComplete)
    INSERT INTO
    [CustomerCheckerApp].[dbo].[FuzzyMatchingLogs] (
        FuzzyMatchOperationGUID,
        -- common params
        DatabaseInstanceOfCustomerCheckerData,
        FuzzyMatchThreshold,
        CustomerRowsNumberToUse,
        -- complete proc params
        BilateralCustomerDecisionCheck,
        ResetCustomersFuzzyMatchedFlag
    )
    VALUES
    (
        @log_guid,
        -- common params
        @DatabaseInstanceOfCustomerCheckerData,
        @FuzzyMatchThreshold,
        @CustomerRowsNumberToUse,
        -- partial proc params
        @BilateralCustomerDecisionCheck,
        @ResetCustomersFuzzyMatchedFlag
    );

    -- Reset Customers FuzzyMatched flag
    IF(@ResetCustomersFuzzyMatchedFlag IS NOT NULL AND @ResetCustomersFuzzyMatchedFlag = 1)
    BEGIN
        -- #Reset.1: UPDATE FuzzyMatched to FALSE on BankCustomers
        UPDATE [CustomerCheckerApp].[dbo].[BankCustomers]
        SET FuzzyMatched = 0;

        -- #Reset.2: UPDATE FuzzyMatched to FALSE on DecisionTables (Person, Passports, LegalPeople)
        IF (@DatabaseInstanceOfCustomerCheckerData = 1)
        BEGIN
            -- TODO uncomment CustomerCheckerData1 block after migration of new fields from CustomerCheckerData2
            print(N'[WARNING]: #Reset.2 UPDATE FuzzyMatched to FALSE on DecisionTables (Person, Passports, LegalPeople) -- MIGRATE CustomerCheckerData1');
            /*
            UPDATE [CustomerCheckerData1].[dbo].[Person]
            SET FuzzyMatched = 0;

            UPDATE [CustomerCheckerData1].[dbo].[Passports]
            SET FuzzyMatched = 0;

            UPDATE [CustomerCheckerData1].[dbo].[LegalPeople]
            SET FuzzyMatched = 0;
            */
        END
        ELSE IF (@DatabaseInstanceOfCustomerCheckerData = 1)
        BEGIN
            UPDATE [CustomerCheckerData2].[dbo].[Person]
            SET FuzzyMatched = 0;

            UPDATE [CustomerCheckerData2].[dbo].[Passports]
            SET FuzzyMatched = 0;

            UPDATE [CustomerCheckerData2].[dbo].[LegalPeople]
            SET FuzzyMatched = 0;
        END

        -- #Reset.3: TRUNCATE FuzzyMatchedCustomers deleting all its rows and resetting its identity
        TRUNCATE TABLE [CustomerCheckerApp].[dbo].[FuzzyMatchedCustomers];
    END

    -- EXEC usp_DoFuzzyMatchPartial
    IF(@BilateralCustomerDecisionCheck IS NOT NULL AND @BilateralCustomerDecisionCheck = 1)
    BEGIN
        -- Complete.A.1: usp_DoFuzzyMatchPartial with UPDATE of Customers FuzzyMatched flag. This ensures all NEW `BankCustomers` are visited/matched against all decisions.
        EXEC CustomerCheckerApp.dbo.usp_DoFuzzyMatchPartial
            @DatabaseInstanceOfCustomerCheckerData = @DatabaseInstanceOfCustomerCheckerData
            , @FuzzyMatchThreshold = @FuzzyMatchThreshold
            , @MatchOnlyNewBankCustomers = 1
            , @MatchOnlyNewDecisions = 0
            , @CustomerRowsNumberToUse = NULL -- @CustomerRowsNumberToUse MUST NOT be used with @BilateralCustomerDecisionCheck, produces inconsistent state in DecisionModels
            , @FuzzyMatchOperationGUID = @log_guid;

        -- Complete.A.2: usp_DoFuzzyMatchPartial with UPDATE of DecisionTables FuzzyMatched flag. This ensures all NEW `Decisions(Person,Passports,LegalPeople)` are visited/matched against all customers.
        EXEC CustomerCheckerApp.dbo.usp_DoFuzzyMatchPartial
            @DatabaseInstanceOfCustomerCheckerData = @DatabaseInstanceOfCustomerCheckerData
            , @FuzzyMatchThreshold = @FuzzyMatchThreshold
            , @MatchOnlyNewBankCustomers = 0
            , @MatchOnlyNewDecisions = 1
            , @CustomerRowsNumberToUse = NULL -- @CustomerRowsNumberToUse MUST NOT be used with @BilateralCustomerDecisionCheck, produces inconsistent state in DecisionModels
            , @FuzzyMatchOperationGUID = @log_guid;
    END
    ELSE
    BEGIN
        -- Complete.B: usp_DoFuzzyMatchPartial with UPDATE of BOTH Customers & DecisionTables FuzzyMatched flag. We are doing a full re-scan, thus all customers and all decisions are conidered new. It's resource-intensive to do Complete.A.1 & Complete.A.2 in this case and call usp_DoFuzzyMatchPartial TWICE. Thus we only need to EXEC usp_DoFuzzyMatchPartial ONCE.
        EXEC CustomerCheckerApp.dbo.usp_DoFuzzyMatchPartial
            @DatabaseInstanceOfCustomerCheckerData = @DatabaseInstanceOfCustomerCheckerData
            , @FuzzyMatchThreshold = @FuzzyMatchThreshold
            , @MatchOnlyNewBankCustomers = 1
            , @MatchOnlyNewDecisions = 0
            , @CustomerRowsNumberToUse = @CustomerRowsNumberToUse
            , @FuzzyMatchOperationGUID = @log_guid;
    END
GO

CREATE PROCEDURE dbo.usp_ExtractFuzzyMatchCustomersFullData
AS
    SELECT
        -- BankCustomer fields (original)
        fuzzyCust.OriginalBankCustomerAgentNumber AS AgentNumber
        , fuzzyCust.OriginalBankCustomerBasicFileNumber AS BasicFileNumber
        , bankCust.AgentName
        , bankCust.AgentCategory
        , bankCust.CompanyRecord
        , bankCust.DWH
        , bankCust.FatherName
        , bankCust.MotherName
        , bankCust.BirthDate
        , bankCust.BirthPlace
        , bankCust.CompanyRecordDate
        , bankCust.Nationality
        , bankCust.NationalNumber
        , bankCust.DocumentNumber
        , bankCust.DocumentType
        , bankCust.AgentOccupation
        , bankCust.AgentAddress
        -- Computed fields
        , ISNULL(bankCust.CompanyName, 'NotFound') AS CompanyName
        , ISNULL(bankCust.FamilyNumber, 'NotFound') AS FamilyNumber
        , ISNULL(bankCust.PassportNumber, 'NotFound') AS PassportNumber
        , ISNULL(bankCust.TemporaryCardNumber, 'NotFound') AS TemporaryCardNumber
        , ISNULL(bankCust.BankCustomerInsertDateString, 'NotFound') AS BankCustomerInsertDateString
        -- IsMatched fields
        , ISNULL(fuzzyCust.MatchingDateTime, NULL) AS MatchingDateTime
        , ISNULL(fuzzyCust.IsMatched_Name, 0)  AS MatchedName
        , ISNULL(fuzzyCust.IsMatched_NationalNumber, 0) AS MatchedNationalNumber
        , ISNULL(fuzzyCust.IsMatched_FamilyNumber, 0) AS MatchedFamilyNumber
        , ISNULL(fuzzyCust.IsMatched_TemporaryCardNumber, 0) AS MatchedTemporaryCardNumber
        , ISNULL(fuzzyCust.IsMatched_PassportNumber, 0) AS MatchedPassportNumber
        , ISNULL(fuzzyCust.IsMatched_CompanyName, 0) AS MatchedCompanyName
        , ISNULL(fuzzyCust.IsMatched_CompanyRecord, 0) AS MatchedCompanyRecord
        , (
            ISNULL(fuzzyCust.IsMatched_Name, 0)
            + ISNULL(fuzzyCust.IsMatched_NationalNumber, 0)
            + ISNULL(fuzzyCust.IsMatched_FamilyNumber, 0)
            + ISNULL(fuzzyCust.IsMatched_TemporaryCardNumber, 0)
            + ISNULL(fuzzyCust.IsMatched_PassportNumber, 0)
            + ISNULL(fuzzyCust.IsMatched_CompanyName, 0)
            + ISNULL(fuzzyCust.IsMatched_CompanyRecord, 0)
        ) AS Cumulative_Matches
    FROM (
        SELECT
            MIN(Id) AS FuzzyCustMinId,
            OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber
            , MAX(CONVERT(TINYINT, MatchedName)) AS IsMatched_Name
            , MAX(CONVERT(TINYINT, MatchedNationalNumber)) AS IsMatched_NationalNumber
            , MAX(CONVERT(TINYINT, MatchedFamilyNumber)) AS IsMatched_FamilyNumber
            , MAX(CONVERT(TINYINT, MatchedTemporaryCardNumber)) AS IsMatched_TemporaryCardNumber
            , MAX(CONVERT(TINYINT, MatchedPassportNumber)) AS IsMatched_PassportNumber
            , MAX(CONVERT(TINYINT, MatchedCompanyName)) AS IsMatched_CompanyName
            , MAX(CONVERT(TINYINT, MatchedCompanyRecord)) AS IsMatched_CompanyRecord
            , MAX(CONVERT(DATETIME2, MatchingDateTime)) AS MatchingDateTime
        FROM FuzzyMatchedCustomers
        GROUP BY OriginalBankCustomerAgentNumber, OriginalBankCustomerBasicFileNumber
    ) AS fuzzyCust
    INNER JOIN (
        SELECT *
        FROM BankCustomers
    ) AS bankCust
    ON fuzzyCust.OriginalBankCustomerAgentNumber = bankCust.AgentNumber AND fuzzyCust.OriginalBankCustomerBasicFileNumber = bankCust.BasicFileNumber
    ORDER BY Cumulative_Matches DESC, fuzzyCust.FuzzyCustMinId ASC;
    --ORDER BY fuzzyCust.FuzzyCustMinId ASC; -- ORDER BY FuzzyMatchedCustomer matching precedence, produces an effect similar to chronological ordering of fuzzy matches (oldest match gets shown first)
    --ORDER BY bankCust.BankCustomerId ASC; -- ORDER BY BankCustomerId, produces an effect similar to chronological ordering of BankCustomer insertions (oldest insertion gets shown first)
GO

-- END END END -------------------------------------------------------------------------
----------------------------------------------------------------------------------------
----------------------------------------------------------------------------------------








-- EXECUTION SAMPLE 1
--/*
-- while loop iterations number MAX
DECLARE @usp_exec_count_max INT = 5;

-- while loop iterations number variable (DO NOT EDIT THIS)
DECLARE @usp_exec_count INT = 0;

-- duration timekeeping
DECLARE @usp_exec_duration_total BIGINT = 0;
DECLARE @usp_exec_duration_sub BIGINT = 0;

PRINT CONCAT('STARTING... Total #: ', @usp_exec_count_max);

WHILE @usp_exec_count < @usp_exec_count_max
BEGIN
    -- increment loop var
    SET @usp_exec_count = @usp_exec_count + 1;

    -- print loop var @usp_exec_count
    PRINT CONCAT('Iteration # ', @usp_exec_count);

    -- DATETIME elapsed_ms BEGIN
    DECLARE @t1 DATETIME;
    DECLARE @t2 DATETIME;
    SET @t1 = GETDATE();
    PRINT @t1

    EXEC CustomerCheckerApp.dbo.usp_DoFuzzyMatchComplete
        @DatabaseInstanceOfCustomerCheckerData = 2
        , @FuzzyMatchThreshold = 95
        , @CustomerRowsNumberToUse = 1000
        , @BilateralCustomerDecisionCheck = 0
        , @ResetCustomersFuzzyMatchedFlag = 0;

    -- DATETIME elapsed_ms END
    SET @t2 = GETDATE();
    SET @usp_exec_duration_sub = DATEDIFF(MILLISECOND,@t1,@t2);
    SET @usp_exec_duration_total = @usp_exec_duration_total + @usp_exec_duration_sub;
    PRINT CONCAT(@usp_exec_duration_sub, ' MS');
    PRINT @t2
END;

PRINT CONCAT('ALL DONE! Total #: ', @usp_exec_count_max);
PRINT CONCAT('Finished in ', @usp_exec_duration_total, ' MS');
--*/
-- EXECUTION SAMPLE 1 END

----------------------------------------------------------------------------------------
----------------------------------------------------------------------------------------

-- EXECUTION SAMPLE 2
EXEC CustomerCheckerApp.dbo.usp_ExtractFuzzyMatchCustomersFullData;
-- EXECUTION SAMPLE 2 END


-- STATS QUERY: BankCustomers
-- SELECT COUNT(*) FROM [CustomerCheckerApp].[dbo].[BankCustomers] WHERE FuzzyMatched != 1
-- SELECT COUNT(*) FROM [CustomerCheckerApp].[dbo].[BankCustomers]
-- SELECT COUNT(*) FROM [CustomerCheckerApp].[dbo].[FuzzyMatchedCustomers]

-- STATS QUERY: Decisions
-- THIS SHOULD BE ZERO -- it indicates number of decisions that haven't been fuzzy matched
SELECT
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[Person] WHERE FuzzyMatched != 1)
+
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[Passports] WHERE FuzzyMatched != 1)
+
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[LegalPeople] WHERE FuzzyMatched != 1)
--
SELECT
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[Person])
+
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[Passports])
+
(SELECT COUNT(*) FROM [CustomerCheckerData2].[dbo].[LegalPeople])
-- 2021-02-24 0233PM: 585666


-- END END END -------------------------------------------------------------------------
----------------------------------------------------------------------------------------
----------------------------------------------------------------------------------------

