LiveDB_Update_20261109_114  -  migration 114 (linked items: sub-types of one asset type counted together)
=========================================================================================================
PREPARED ONLY. Nobody but Allan runs these, on live, in SSMS or sqlcmd (NOT the web Sys/Database console).
Nothing here has been run on live. It was applied (source script 004_Migrations/114_AssetSubTypeLink.sql) only to the
LOCAL .\SQLEXPRESS AssetManagementModuleDb dev copy, after a full local backup.

ORDER (stop at the first failure):
  00_BACKUP_COPY_ONLY_LIVE_RUN_BY_ALLAN.sql
      Replace <BACKUP_FOLDER> first. Writes AssetManagementModuleDb_pre114_yyyyMMdd_HHmmss.bak (COPY_ONLY, CHECKSUM,
      verified). Refuses to overwrite.
  01_PRECHECKS_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Continue only if RESULT = READY (ALREADY_APPLIED: skip to 09).
  02_MIGRATION_114_AssetSubTypeLink_LIVE_RUN_BY_ALLAN.sql
      Creates dbo.AssetSubTypeLinkGroup and dbo.AssetSubTypeLinkMember (empty), a unique index
      UX_AssetSubType_Id_Type (Id, AssetTypeId) on dbo.AssetSubType (Id is already unique; no row changes), the
      permission Catalog.LinkItems (granted to every system Company Admin role) and the history row. Idempotent.
      Refuses unless a COPY_ONLY backup finished in the last 2 hours.
  09_VERIFY_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Expect RESULT = OK.
  THEN publish the matching build (needs Allan's UAC OK). Order does not matter for 114: the build checks that the
  link tables exist (until then the Linked items screen says "not available" and reports / search behave as before).

ROLLBACK (only if needed):
  99_ROLLBACK_114_AssetSubTypeLink_DO_NOT_RUN.sql
      sqlcmd -E -S <server> -i 99_ROLLBACK_114_AssetSubTypeLink_DO_NOT_RUN.sql -v DbName="<database>" ConfirmRollback="YES"
      Loses the linked items only (no asset / sub-type / type / category row is touched). AuditLog rows stay.

If something fails:
  00 fails      -> stop; nothing has changed.
  01 STOP_*     -> stop; send the 01 output to the developer. STOP_NO_BACKUP: run 00 again.
  02 fails      -> the transaction rolls back by itself; nothing has changed; send the error text.
  09 NOT_OK     -> do not publish; send the 09 output.

No linked items exist on live after 114. Allan's two examples (chairs, tables) were seeded on the LOCAL database only;
on live they are created on Settings > Linked items by a Company Admin.
