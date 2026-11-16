LIVE DB CONSOLE PACKAGE — Optional_ProposedCsvCodes
DO NOT RUN until Allan explicitly approves this exact change.
LOCAL ONLY / STAGED ONLY. Nothing on live until that approval.

Purpose: Optional. Apply proposed_room_codes_20261113.csv codes to active Test-WF (org 13) rooms/classes that still have no AssetTagPrefix, when the code is unique in the company. Rooms that already have a (different) code are left alone. Idempotent.

NIS org 21 is NOT in this package. Allan's chosen bare codes for NIS are in Optional_NisAllanCodes (use that package instead of the 13 Nov proposed ACA-/ENT- NIS codes).

Run order (paste one file per batch into /NanoAssetSuite/Sys/Database as superadmin):
  1. 01_backup.sql              expected RESULT BACKUP_OK
  2. 01b_backup_check.sql       expected RESULT BACKUP_OK
  3. 02_precheck.sql            expected RESULT READY (or ALREADY_APPLIED: skip 03, run 04)
  4. 03_change.sql              expected RESULT ProposedCsvCodes_OK  (refuses without a fresh COPY_ONLY backup of this DB in the last 2 hours)
  5. 04_verify.sql              expected RESULT ALL_PASS

Stop at any error or any RESULT other than the expected one.

Rollback: stop the site and restore the COPY_ONLY backup taken in 01_backup. That undoes everything done after the backup.

If Allan picks Q2 (ii), do not run this. Music Room 268 is also covered by the smaller MusicRoom_268_ENT-MUSIC package; running both is safe (idempotent).

Console rules: no GO, no SET NOEXEC; do not use less-than followed by a letter; do not use ampersand-hash.
