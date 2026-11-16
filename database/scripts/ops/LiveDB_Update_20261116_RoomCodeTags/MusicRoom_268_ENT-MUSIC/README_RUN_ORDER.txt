LIVE DB CONSOLE PACKAGE — MusicRoom_268_ENT-MUSIC
DO NOT RUN until Allan explicitly approves this exact change.
LOCAL ONLY / STAGED ONLY. Nothing on live until that approval.

Purpose: Q2 (i): set Test-WF (org 13) Music Room id 268 Department.AssetTagPrefix to ENT-MUSIC from proposed_room_codes_20261113.csv. Unique per company. Idempotent if already ENT-MUSIC.

Run order (paste one file per batch into /NanoAssetSuite/Sys/Database as superadmin):
  1. 01_backup.sql              expected RESULT BACKUP_OK
  2. 01b_backup_check.sql       expected RESULT BACKUP_OK
  3. 02_precheck.sql            expected RESULT READY (or ALREADY_APPLIED: skip 03, run 04)
  4. 03_change.sql              expected RESULT MusicRoomEntMusic_OK  (refuses without a fresh COPY_ONLY backup of this DB in the last 2 hours)
  5. 04_verify.sql              expected RESULT ALL_PASS

Stop at any error or any RESULT other than the expected one.

Rollback: stop the site and restore the COPY_ONLY backup taken in 01_backup. That undoes everything done after the backup.

If Allan picks (ii), do not run this script (or the optional full CSV script).

Console rules: no GO, no SET NOEXEC; do not use less-than followed by a letter; do not use ampersand-hash.
