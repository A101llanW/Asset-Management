LIVE DB CONSOLE PACKAGE — Backfill_FromRenameBatches
DO NOT RUN until Allan explicitly approves this exact change.
LOCAL ONLY / STAGED ONLY. Nothing on live until that approval.

Purpose: Fill empty room/class Department.AssetTagPrefix from that room's latest applied (not undone) rename batch. Generic for any company. Test-WF batches 3 and 4 are the motivating case, not a hard filter. Unique per company; mixed-prefix rooms and clashes are skipped. Idempotent.

Run order (paste one file per batch into /NanoAssetSuite/Sys/Database as superadmin):
  1. 01_backup.sql              expected RESULT BACKUP_OK
  2. 01b_backup_check.sql       expected RESULT BACKUP_OK
  3. 02_precheck.sql            expected RESULT READY (or ALREADY_APPLIED: skip 03, run 04)
  4. 03_change.sql              expected RESULT RoomCodeBackfill_OK  (refuses without a fresh COPY_ONLY backup of this DB in the last 2 hours)
  5. 04_verify.sql              expected RESULT ALL_PASS

Stop at any error or any RESULT other than the expected one.

Rollback: stop the site and restore the COPY_ONLY backup taken in 01_backup. That undoes everything done after the backup.

Q1 C-c seam. If Allan picks B, do not run this. If he picks A, run only with his yes as a data change, or use the Tag initials screen instead.

Console rules: no GO, no SET NOEXEC; do not use less-than followed by a letter; do not use ampersand-hash.
