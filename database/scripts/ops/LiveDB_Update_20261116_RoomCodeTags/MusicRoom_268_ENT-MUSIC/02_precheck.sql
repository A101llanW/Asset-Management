-- 02_precheck READ-ONLY. Expected RESULT = READY (or ALREADY_APPLIED: skip 03 and run 04_verify).
-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin).
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: do not use 'less-than' followed by a letter, and do not use ampersand-hash.
-- DO NOT RUN until Allan explicitly approves this exact change.
-- Q2 (i): Test-WF org 13, Music Room 268, proposed code ENT-MUSIC.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'AssetManagementModuleDb%'
BEGIN
    DECLARE @current SYSNAME = DB_NAME();
    RAISERROR(N'02_precheck NOT RUN: connect to the AssetManagementModuleDb database first (current database: %s).', 16, 1, @current);
    RETURN;
END
IF COL_LENGTH(N'dbo.Department', N'AssetTagPrefix') IS NULL
BEGIN
    RAISERROR(N'02_precheck FAIL: Department.AssetTagPrefix is missing (migration 102 is required).', 16, 1);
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

SELECT DB_NAME() AS [database], GETDATE() AS server_time, @org AS expected_org, @room AS music_room_id, @code AS proposed_code,
       @roomOrg AS room_org, @kind AS department_kind, @current AS current_prefix, @active AS is_active, @takenBy AS taken_by_department_id;

DECLARE @result NVARCHAR(40);
IF @kind IS NULL
    SET @result = N'FAIL';
ELSE IF @roomOrg <> @org OR (@kind <> 2 AND @kind <> 4)
    SET @result = N'FAIL';
ELSE IF @takenBy IS NOT NULL AND (@current IS NULL OR @current <> @code)
    SET @result = N'FAIL';
ELSE IF @current = @code
    SET @result = N'ALREADY_APPLIED';
ELSE
    SET @result = N'READY';

SELECT @result AS RESULT, @current AS current_prefix, @takenBy AS taken_by_department_id, DB_NAME() AS [database], GETDATE() AS finished_server_time;
