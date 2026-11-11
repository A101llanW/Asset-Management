LiveDB_Update_20261111_115  -  migration 115 (printed-label report permission + approval reminder sent-log)
===========================================================================================================
PREPARED ONLY. Nobody but Allan runs these, on live, in SSMS or sqlcmd (NOT the web Sys/Database console).
Nothing here has been run on live. It was applied (source script 004_Migrations/115_...) only to the LOCAL
.\SQLEXPRESS AssetManagementModuleDb dev copy, after a full local backup.

ORDER (stop at the first failure):
  00_BACKUP_COPY_ONLY_LIVE_RUN_BY_ALLAN.sql
      Replace <BACKUP_FOLDER> first. Writes AssetManagementModuleDb_pre115_yyyyMMdd_HHmmss.bak (COPY_ONLY, CHECKSUM,
      verified). Refuses to overwrite.
  01_PRECHECKS_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Continue only if RESULT = READY (ALREADY_APPLIED: skip to 09).
  02_MIGRATION_115_LabelPrintReportAndApprovalReminders_LIVE_RUN_BY_ALLAN.sql
      Adds Permission Reports.LabelPrints (granted to system Company Admin roles) and table
      dbo.ApprovalReminderSentLog, plus the history row. No existing row is changed. Idempotent.
      Refuses unless a COPY_ONLY backup finished in the last 2 hours.
      094 (company SMTP) and 105 (label print batch log) are not required for 115 itself, but the
      printed-label counter and reminder emails need those features (and their earlier live kits)
      to be useful on live.
  09_VERIFY_READ_ONLY_LIVE_RUN_BY_ALLAN.sql
      SELECTs only. Expect RESULT = OK.
  THEN publish the matching build (needs Allan's UAC OK). 115 should be on the database before or
  with the build: the app tolerates a missing sent-log table (reminders are skipped) and a missing
  permission (the printed-label page is forbidden until the grant exists).

ROLLBACK (only if needed, and only AFTER the previous build is live again):
  99_ROLLBACK_115_LabelPrintReportAndApprovalReminders_DO_NOT_RUN.sql
      sqlcmd -E -S <server> -i 99_ROLLBACK_115_LabelPrintReportAndApprovalReminders_DO_NOT_RUN.sql -v DbName="<database>" ConfirmRollback="YES"
      Drops ApprovalReminderSentLog (reminder history is lost; AuditLog print rows and SMTP settings stay)
      and removes Reports.LabelPrints grants.

If something fails:
  00 fails      -> stop; nothing has changed.
  01 STOP_*     -> stop; send the 01 output to the developer. STOP_NO_BACKUP: run 00 again.
  02 fails      -> the transaction rolls back by itself; nothing has changed; send the error text.
  09 NOT_OK     -> do not publish; send the 09 output.