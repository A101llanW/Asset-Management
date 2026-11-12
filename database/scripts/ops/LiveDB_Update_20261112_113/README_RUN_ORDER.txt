LiveDB_Update_20261112_113  -  migration 113 (SystemSetting platform rows for the SuperAdmin GA4 setting)
=========================================================================================================
NOT RUN. PREPARED ONLY. Nobody but Allan runs these, on live, in SSMS or sqlcmd (NOT the web Sys/Database console).
Nothing here has been run on live. The source script (004_Migrations/113_SystemSettingPlatformNull.sql) was applied
only to the LOCAL .\SQLEXPRESS AssetManagementModuleDb dev copy on 2026-11-12 after a COPY_ONLY backup
(AssetManagementModuleDb_pre_113_20261112.bak), and run twice to prove it is idempotent.

ORDER (stop at the first failure):
  00_BACKUP_COPY_ONLY_LIVE_RUN_BY_ALLAN.sql
      Replace <BACKUP_FOLDER> first. Writes AssetManagementModuleDb_pre113_yyyyMMdd_HHmmss.bak (COPY_ONLY, CHECKSUM,
      verified). Refuses to overwrite.
  01_PRECHECKS_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Continue only if RESULT = READY (ALREADY_APPLIED: skip to 09; STOP_*: send the output).
  02_MIGRATION_113_SystemSettingPlatformNull_LIVE_RUN_BY_ALLAN.sql
      Makes dbo.SystemSetting.OrganizationId NULLable. To do that it drops FK_SystemSetting_Organization and
      IX_SystemSetting_OrganizationId, alters the column, and re-creates both exactly (FK WITH CHECK). History row.
      No row is changed and nothing is seeded. One transaction, idempotent.
      Refuses unless a COPY_ONLY backup finished in the last 2 hours. Short schema lock on SystemSetting: quiet period.
  09_VERIFY_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Expect RESULT = OK.

WHEN, RELATIVE TO THE SITE FILES:
  113 is NOT required before the site files. The build reads GA4 settings safely without it (no platform rows ->
  Web.config Ga4MeasurementId is used, exactly as today). 113 is only needed before a SuperAdmin presses Save on
  Platform > GA4 Analytics (or Platform > Email Settings); without it that Save shows an error and nothing changes.
  Running it before or with the publish is simplest.

ROLLBACK (only if needed, and only AFTER a build without this feature is live again):
  99_ROLLBACK_113_SystemSettingPlatformNull_DO_NOT_RUN.sql   (set @Confirm = N'YES' inside the file)
      Refuses while any platform row (OrganizationId IS NULL) exists: delete those rows first (GA4 then falls back to
      Web.config). Restores NOT NULL and the same index/FK.

If something fails:
  00 fails      -> stop; nothing has changed.
  01 STOP_*     -> stop; send the 01 output to the developer.
  02 fails      -> the transaction rolls back by itself; nothing has changed; send the error text.
  09 NOT_OK     -> send the 09 output.
