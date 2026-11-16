LIVE DB CONSOLE PACKAGES — 2026-11-16 room-code-tags data scripts
DO NOT RUN any of these until Allan explicitly approves that exact change.
STAGED ONLY. Not run on local Test-WF, not run on live.

Four independent packages (each has its own 01_backup .. 04_verify):

  1) Backfill_FromRenameBatches
     Q1 C-c. Fill empty room/class tag initials from the latest applied rename batch.
     Generic for any company (Test-WF batches 3 and 4 are the motivating case).

  2) MusicRoom_268_ENT-MUSIC
     Q2 (i). Test-WF org 13, Music Room id 268 = ENT-MUSIC.

  3) Optional_ProposedCsvCodes
     Optional. Apply the 13 Nov proposed CSV codes to empty unique active Test-WF (org 13) rooms only.
     NIS org 21 rows were removed from this package.

  4) Optional_NisAllanCodes
     Optional. Apply Allan's 77 chosen bare room codes (no ACA-/ENT- prefix) to NIS org 21.
     Source: allan_choices_NIS.csv. A room that already holds a different non-empty code is a blocker (will not overwrite).

If more than one package will be run, take a fresh 01_backup for each package (the 03_change guard requires a COPY_ONLY backup of this database in the last 2 hours; Optional_NisAllanCodes also requires the backup file name to match AssetManagementModuleDb_pre_NisAllanCodes_*.bak). Prefer 2 then 1 then 3 and/or 4, depending on Allan's answers.

Rollback for a package: stop the site and restore that package's COPY_ONLY backup. That undoes everything done after that backup.

Adjust later:
  Q1 A — do not rely on backfill unless Allan wants it as the data change; no runtime history fallback.
  Q1 B — do not run 1, 3, or 4 (no data change).
  Q2 (ii) — do not run 2 or 3. Package 4 (NIS Allan codes) is independent of the Music Room Q2 question.
