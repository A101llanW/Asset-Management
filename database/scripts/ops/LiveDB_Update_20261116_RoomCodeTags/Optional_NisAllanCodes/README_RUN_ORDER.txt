LIVE DB CONSOLE PACKAGE — Optional_NisAllanCodes
DO NOT RUN until Allan explicitly approves this exact change.
LOCAL ONLY / STAGED ONLY. Nothing on live until that approval. This package is script prep; 03_change has not been run anywhere.

Purpose: Set Department.AssetTagPrefix for 77 NIS (org 21) rooms to the bare codes Allan chose
(allan_choices_NIS.csv: room_id, room_name, chosen_code). Store the codes exactly as written (already uppercase).
No ACA-/ENT- prefix is added. Existing asset tags are never rewritten. Idempotent.

This package is split out of Optional_ProposedCsvCodes so Test-WF (org 13) proposed codes stay in that
package unchanged, and NIS uses Allan's codes instead of the 13 Nov proposed ACA-/ENT- values.

A room that already holds the exact chosen code is ALREADY_APPLIED (not a blocker).
A room that already holds a different non-empty code is a blocker (will not overwrite).
Precheck accepts a stored name "Grade NN" / "Grade NNx" as matching CSV "Year NN" / "YNN" / "Year NNx"
(Senior Dev 116 Grade-to-Year rename) and lists each such case. Other name mismatches block.
Any active department in org 21 with that id is accepted (not only Room/Class): local NIS includes
Administration (Administrative) and six SubDepartments.

Run order (paste one file per batch into /NanoAssetSuite/Sys/Database as superadmin):
  1. 01_backup.sql              expected RESULT BACKUP_OK
  2. 01b_backup_check.sql       expected RESULT BACKUP_OK
  3. 02_precheck.sql            expected RESULT READY (or ALREADY_APPLIED: skip 03, run 04).
                                RESULT NOT_READY means fix or review the per-row reason list; do not run 03.
  4. 03_change.sql              expected RESULT NisAllanCodes_OK
                                (refuses without a fresh COPY_ONLY backup of this DB in the last 2 hours
                                whose file name matches AssetManagementModuleDb_pre_NisAllanCodes_*.bak;
                                also refuses if precheck would be NOT_READY)
  5. 04_verify.sql              expected RESULT ALL_PASS

Stop at any error or any RESULT other than the expected one.

Rollback: stop the site and restore the COPY_ONLY backup taken in 01_backup. That undoes everything done after the backup.

Local precheck note: local SQLEXPRESS AssetManagementModuleDb NIS data dates from 17 Oct / 30 Oct 2026 and may differ from live. Run 02_precheck against live before any live apply.

Console rules: no GO, no SET NOEXEC; do not use less-than followed by a letter; do not use ampersand-hash.
