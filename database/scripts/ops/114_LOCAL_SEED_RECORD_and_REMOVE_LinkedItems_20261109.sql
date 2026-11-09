-- LOCAL ONLY seed record for migration 114 (linked items). NOT FOR LIVE.
-- Applied 2026-11-09 14:06 EAT on .\SQLEXPRESS AssetManagementModuleDb, after backup
-- AssetManagementModuleDb_pre114_20261109_140526.bak (COPY_ONLY, CHECKSUM, VERIFYONLY OK).
-- Marker: AssetSubTypeLinkGroup.CreatedById = N'local-seed-20261109'.
--
-- Inserted (no asset or sub-type was retyped; every pair is the same type):
--   Group 1  org 21 NIS     type 800 Chairs  'Student chair'  members 1 (sub-type 2267 Student chair), 2 (2271 Assistant teacher chair)
--   Group 2  org 21 NIS     type 803 Tables  'Student table'  members 3 (2282 Student table), 4 (2279 Teachers table)
--   Group 3  org 13 Test-WF type 593 Chairs  'Student chair'  members 5 (2000 Student chair), 6 (2017 Teacher chair)
--   Group 4  org 13 Test-WF type 597 Tables  'Student table'  members 7 (2012 Student table), 8 (2016 Teacher table)
-- Note: NIS has no sub-type named 'Student chair (Plastic)'; 2267 'Student chair' (882 assets) stands in.
--   Other plastic candidates in type 800: 2472 'Blue plastic chair', 2538 'student''s blue chairs'.
--
-- REMOVE THE SEED (local only):
SET XACT_ABORT ON;
BEGIN TRAN;
DELETE m FROM dbo.AssetSubTypeLinkMember m
  JOIN dbo.AssetSubTypeLinkGroup g ON g.Id = m.GroupId
 WHERE g.CreatedById = N'local-seed-20261109';
DELETE FROM dbo.AssetSubTypeLinkGroup WHERE CreatedById = N'local-seed-20261109';
COMMIT;
