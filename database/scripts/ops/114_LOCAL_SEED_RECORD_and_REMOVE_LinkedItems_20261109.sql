-- LOCAL ONLY seed record for migration 114 (linked items). NOT FOR LIVE.
-- Running this file REMOVES the local seed (see the removal block at the end).
--
-- History
--   2026-11-09 14:06 EAT  first seed (groups 1-4, members 1-8: NIS 2267+2271, 2282+2279; Test-WF 2000+2017, 2012+2016).
--   2026-11-09 14:20 EAT  seed fix (Allan, relayed 14:17 EAT), after backup
--                         AssetManagementModuleDb_pre_seedfix_20261109_141919.bak (COPY_ONLY, CHECKSUM, VERIFYONLY OK):
--                         groups 1-4 and members 1-8 deleted; no chair link; nothing on Test-WF.
--
-- Current seed (marker AssetSubTypeLinkGroup.CreatedById = N'local-seed-20261109'):
--   New sub-type 2800 'Teacher table'  org 21 NIS, type 803 Tables, Brand '', Model 'Teacher table',
--     Sku/Specifications NULL, IsActive 1 (same shape as 2279 'Teachers table'). Audit 59333 AssetSubTypes.Create.
--   Group 5 org 21, type 803, ReportName 'Teachers table'. Audit 59334 AssetSubTypeLinks.Create.
--     Member 13 = 2279 'Teachers table', member 14 = 2800 'Teacher table'.
--   (Member ids 9-12 were used by rolled-back constraint tests, no rows.)
--
-- REMOVE THE SEED (local only). Audit rows are left as history.
SET NOCOUNT ON;
SET XACT_ABORT OFF;
BEGIN TRAN;
DELETE m FROM dbo.AssetSubTypeLinkMember m
  JOIN dbo.AssetSubTypeLinkGroup g ON g.Id = m.GroupId
 WHERE g.CreatedById = N'local-seed-20261109';
DELETE FROM dbo.AssetSubTypeLinkGroup WHERE CreatedById = N'local-seed-20261109';
IF EXISTS (SELECT 1 FROM dbo.AssetSubType WHERE Id = 2800 AND OrganizationId = 21 AND AssetTypeId = 803 AND Name = N'Teacher table')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Asset WHERE AssetSubTypeId = 2800)
        PRINT 'Sub-type 2800 has assets: left as is (not deleted, not deactivated).';
    ELSE
    BEGIN
        BEGIN TRY
            DELETE FROM dbo.AssetSubType WHERE Id = 2800;
            PRINT 'Sub-type 2800 deleted.';
        END TRY
        BEGIN CATCH
            IF XACT_STATE() = -1 BEGIN ROLLBACK; THROW; END
            UPDATE dbo.AssetSubType SET IsActive = 0, UpdatedAt = GETUTCDATE() WHERE Id = 2800;
            PRINT 'Sub-type 2800 is referenced elsewhere: deactivated instead.';
        END CATCH
    END
END
COMMIT;
