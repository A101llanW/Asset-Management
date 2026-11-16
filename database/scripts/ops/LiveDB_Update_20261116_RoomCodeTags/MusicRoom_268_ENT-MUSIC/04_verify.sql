-- 04_verify READ-ONLY. Expected RESULT = ALL_PASS.
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'04_verify NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
IF COL_LENGTH(N'dbo.Department', N'AssetTagPrefix') IS NULL
BEGIN
    RAISERROR(N'04_verify FAIL: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
    RETURN;
END

DECLARE @org INT = 13;
DECLARE @room INT = 268;
DECLARE @code NVARCHAR(20) = N'ENT-MUSIC';
DECLARE @kind INT = NULL;
DECLARE @current NVARCHAR(20) = NULL;
DECLARE @roomOrg INT = NULL;
DECLARE @active BIT = NULL;
DECLARE @takenBy INT = NULL;

SELECT
    @kind = d.[DepartmentKind],
    @current = NULLIF(LTRIM(RTRIM(d.[AssetTagPrefix])), N''),
    @roomOrg = d.[OrganizationId],
    @active = d.[IsActive]
FROM [dbo].[Department] d
WHERE d.[Id] = @room;

SELECT @takenBy = d.[Id]
FROM [dbo].[Department] d
WHERE d.[IsActive] = 1
  AND d.[Id] <> @room
  AND d.[OrganizationId] = @org
  AND d.[AssetTagPrefix] IS NOT NULL
  AND UPPER(LTRIM(RTRIM(d.[AssetTagPrefix]))) = @code;

DECLARE @pass INT = CASE WHEN @roomOrg = @org AND (@kind = 2 OR @kind = 4) AND @current = @code AND @takenBy IS NULL THEN 1 ELSE 0 END;
DECLARE @result NVARCHAR(40) = CASE WHEN @pass = 1 THEN N'ALL_PASS' ELSE N'SOME_FAIL' END;
SELECT @result AS RESULT, @current AS current_prefix, @takenBy AS taken_by_department_id, @roomOrg AS room_org, @kind AS department_kind,
       DB_NAME() AS [database], GETDATE() AS finished_server_time;
