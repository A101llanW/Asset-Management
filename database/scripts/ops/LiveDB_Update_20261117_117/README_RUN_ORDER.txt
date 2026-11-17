Migration 117 - Departments.EditRoomCode (own Roles-page right to change room/class codes)
STAGED - NOT RUN ON LIVE
=====================================================================================
Package: database/scripts/ops/LiveDB_Update_20261117_117
Source migration: database/scripts/004_Migrations/117_DepartmentsEditRoomCode.sql
Nothing in this folder has been run on live. Run only when Allan approves the
publish window, via the app console /Sys/Database (skill live-db-console-script-run).

SCOPE
  Additive, idempotent permission seed only. No table, column, index, asset tag,
  print history or existing role grant (other than the missing Company Admin grant)
  is changed.
  - Inserts Permission Departments.EditRoomCode ("Edit room and class codes"),
    module Departments, if missing.
  - Grants it to every system "Company Admin" role if missing. Company Admin already
    bypasses tenant permissions; the grant keeps the Roles matrix truthful so other
    roles can be given the right later on the Roles page.
  - Writes SchemaMigrationHistory row 117_DepartmentsEditRoomCode.sql if missing.
  - Not granted to Platform Admin. Not tied to Departments.Edit or Settings.Manage.
  - Does not require migration 116 (OrganizationSection). 116 is a separate kit:
    database/scripts/ops/LiveDB_Update_20261116_116 (also STAGED, not run on live).

RUN ORDER (one file per batch, stop on any error or unexpected RESULT)
  01_backup.sql
      Expected RESULT: BACKUP_OK
      COPY_ONLY WITH CHECKSUM, file name AssetManagementModuleDb_pre_117_yyyyMMdd_HHmmss.bak
  01b_backup_check.sql
      Expected RESULT: BACKUP_OK
      Read-only msdb check of that pre_117 backup (copy-only, checksum, not damaged, last 2 hours).
  02_precheck.sql
      Expected RESULT: READY
      If ALREADY_APPLIED: skip 03 and run 04_verify only.
      If STOP_*: do not continue.
  03_117_DepartmentsEditRoomCode.sql
      Expected RESULT: 117_OK
      One transaction, XACT_ABORT ON. Refuses unless a pre_117 COPY_ONLY backup
      finished in the last 2 hours. Harmless no-op if already fully applied (still 117_OK).
  04_verify.sql
      Expected RESULT: ALL_PASS
      Permission present and active, every system Company Admin granted, no Platform Admin grant, history row present.

ROLLBACK
  Preferred: stop the site and restore the pre_117 COPY_ONLY backup. That undoes
  everything done after the backup (including any later work).
  Optional script (only after redeploying a build without this feature):
    rollback/99_ROLLBACK_117_DepartmentsEditRoomCode_DO_NOT_RUN.sql
    Expected RESULT if used: 117_ROLLED_BACK, PermissionRows=0, HistoryRows=0.

CONSOLE RULES
  No GO, no SET NOEXEC, no sqlcmd variables. Do not use 'less-than' followed by a letter,
  and do not use ampersand-hash. Each file is one batch; last row is a one-row RESULT.
