-- CONSOLE BATCH for nanosoft.africa /NanoAssetSuite/Sys/Database (superadmin). Also runs in SSMS / sqlcmd.
-- Paste this whole file as ONE batch. No GO, no SET NOEXEC, no sqlcmd variables.
-- A failed guard uses RAISERROR + RETURN (or THROW inside the transaction) so nothing below it runs.
-- The console does not show PRINT output; the last statement is a one-row RESULT.
-- Console rules: no 'less-than' followed by a letter, no ampersand-hash; backslashes are built with NCHAR(92).
-- SIM_00_setup  LOCAL SCRATCH COPY ONLY (AssetManagementModuleDb_Scratch116). NEVER on live, never on the dev DB.
-- Recreates the LIVE shape of org 21 on a scratch restore so the live 1614 path (create KG Year, move 8 KG classes,
-- repoint every reference, delete the old Prep Year) can be exercised end to end:
--   * the existing local KG Year 2696 is recoded KG-OLD (live has no KG Year);
--   * 10 Prep rooms (3801-3810, the live codes and parents), Prep G00 (3814) and its 8 KG classes (3816-3823), all Section=1;
--   * references to 3814: one asset, one role, one user, one approval stage, one requisition target.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'AssetManagementModuleDb_Scratch116'
BEGIN
    RAISERROR(N'SIM_00_setup NOT RUN: scratch database only.', 16, 1);
    RETURN;
END
BEGIN TRANSACTION;
UPDATE [dbo].[Department] SET [Code] = N'KG-OLD', [Name] = N'KG old' WHERE [Id] = 2696 AND [OrganizationId] = 21 AND [Code] = N'KG';
SET IDENTITY_INSERT [dbo].[Department] ON;
INSERT INTO [dbo].[Department] ([Id], [Name], [Code], [CreatedAt], [IsActive], [OrganizationId], [ParentDepartmentId], [DepartmentKind], [IsRequisitionTarget], [RequisitionFlowMode], [RoomInheritTarget], [AcademicFlowMode], [UseCustomRequisitionApproval], [Section], [SortOrder])
VALUES
    (3801, N'Prep room 1', N'DINING-PREPLUNCHA', GETUTCDATE(), 1, 21, 1502, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3802, N'Prep room 2', N'ENTERTAIN-PREPMUSICR', GETUTCDATE(), 1, 21, 1496, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3803, N'Prep room 3', N'ENTERTAIN-PREPARTROO', GETUTCDATE(), 1, 21, 1496, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3804, N'Prep room 4', N'SPORTS-PREPSPORTS', GETUTCDATE(), 1, 21, 1503, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3805, N'Prep room 5', N'LS-PREPLEARNI', GETUTCDATE(), 1, 21, 1505, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3806, N'Prep room 6', N'COUNSELL-PREPCOUNSE', GETUTCDATE(), 1, 21, 1504, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3807, N'Prep room 7', N'ADMIN-PREPRECEPT', GETUTCDATE(), 1, 21, 1493, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3808, N'Prep room 8', N'ACADEMICS-PREPLIBRAR', GETUTCDATE(), 1, 21, 1492, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3809, N'Prep room 9', N'SPORTS-PREPFIELD', GETUTCDATE(), 1, 21, 1503, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3810, N'Prep room 10', N'IT-PREPICTLAB', GETUTCDATE(), 1, 21, 1494, 4, 1, 0, 0, 0, 0, 1, NULL),
    (3814, N'Prep', N'G00', GETUTCDATE(), 1, 21, NULL, 1, 1, 0, 0, 0, 0, 1, 0),
    (3816, N'Galaxya', N'GALAXYA', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3817, N'Galaxyb', N'GALAXYB', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3818, N'Galaxyc', N'GALAXYC', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3819, N'Junglea', N'JUNGLEA', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3820, N'Jungleb', N'JUNGLEB', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3821, N'Farma', N'FARMA', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3822, N'Farmb', N'FARMB', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL),
    (3823, N'Rainbow', N'RAINBOW', GETUTCDATE(), 1, 21, 3814, 2, 1, 0, 0, 0, 0, 1, NULL);
SET IDENTITY_INSERT [dbo].[Department] OFF;
UPDATE TOP (1) [dbo].[Asset] SET [DepartmentId] = 3814 WHERE [OrganizationId] = 21 AND [IsActive] = 1 AND [DepartmentId] IS NOT NULL;
INSERT INTO [dbo].[Roles] ([Name], [Description], [IsSystemRole], [CreatedAt], [IsActive], [OrganizationId], [DepartmentId])
VALUES (N'SIM Prep scoped role', N'scratch simulation', 0, GETUTCDATE(), 1, 21, 3814);
UPDATE TOP (1) [dbo].[Users] SET [DepartmentId] = 3814 WHERE [OrganizationId] = 21 AND [IsActive] = 1;
INSERT INTO [dbo].[DepartmentApprovalStage] ([DepartmentId], [StageNumber], [RoleId], [CreatedAt], [IsActive], [OrganizationId])
SELECT 3814, 1, MIN([Id]), GETUTCDATE(), 1, 21 FROM [dbo].[Roles] WHERE [OrganizationId] = 21;
UPDATE TOP (1) [dbo].[PurchaseRequest] SET [TargetDepartmentId] = 3814 WHERE [OrganizationId] = 21;
COMMIT TRANSACTION;
SELECT N'SIM_SETUP_OK' AS RESULT,
    (SELECT COUNT(*) FROM [dbo].[Department] WHERE [OrganizationId] = 21 AND [Section] = 1) AS prep_rows,
    (SELECT COUNT(*) FROM [dbo].[Asset] WHERE [DepartmentId] = 3814) AS assets_on_3814,
    (SELECT COUNT(*) FROM [dbo].[Users] WHERE [DepartmentId] = 3814) AS users_on_3814,
    (SELECT COUNT(*) FROM [dbo].[DepartmentApprovalStage] WHERE [DepartmentId] = 3814) AS stages_on_3814,
    (SELECT COUNT(*) FROM [dbo].[PurchaseRequest] WHERE [TargetDepartmentId] = 3814) AS requisitions_targeting_3814;
