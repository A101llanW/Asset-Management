Migration 116 - company-managed Sections (NIS org 21)          STAGED - NOT RUN ON LIVE
=====================================================================================
Branch feature/company-sections. Built and validated LOCALLY on .\SQLEXPRESS only
(16 Nov 2026). Nothing here has been run on live. Run only when Allan approves the
publish window, via the app console /Sys/Database (skill live-db-console-script-run).

SCOPE
  03a  Schema (whole DB, additive, idempotent): new table OrganizationSection,
       new nullable Department.SectionId (+ composite FK to OrganizationSection on
       (SectionId, OrganizationId)), indexes, SchemaMigrationHistory row 116.
       Old columns (Department.Section, *HeadUserId) are left in place, unused by code.
  03b  Data for ONE company: NIS, OrganizationId 21, matched by Id (not by name).
       - creates sections KG, Prep, Middle School, Senior School; sub-groups
         O levels and A levels under Senior School (one level deep)
       - creates a KG Year (code KG) from unit 1614's settings (live has no KG Year)
       - moves the 8 classes 1616-1623 (GALAXYA..RAINBOW) under the KG Year and
         repoints EVERY reference to 1614 (all FKs to Department + all int
         *DepartmentId columns) to the KG Year; THROWs and rolls back if any remain
       - deletes old unit 1614 'Prep' (G00)
       - assigns Years 2-6 + their homerooms -> Prep; the 10 Prep rooms 1582-1591 -> Prep;
         Years 7-9 -> Middle School; Years 10-11 -> O levels; Years 12-13 -> A levels;
         everything else (Bursary, Transport, Admin, shared rooms) -> school-wide (NULL)
       - renames stored 'Grade N' -> 'Year N' and 'Grade N homerooms' -> 'Year N homerooms'
         (codes G02..G13 unchanged); creates stage roles 'Section Head' and
         'Section Head (incl. person requests)' (not placed in any approval flow)
       - asset tags, print history and requisitions are NOT touched; a before/after
         snapshot (tag checksum, print counts, open requisitions) must match or it THROWs
  Heads/deputies, visibility flags, approval mode and tag prefixes are set afterwards
  in the app (Settings > Sections). Nothing is set by default (flags off).

RUN ORDER (one file per console run; each ends in a one-row RESULT)
  1. Stop nothing yet. Run 01_backup.sql                     -> BACKUP_OK  (note the .bak path)
  2. 01b_backup_check.sql                                    -> BACKUP_OK  (copy_only, checksum, <2h)
  3. 02_precheck_NIS_org21.sql                               -> READY
       FAIL lists every mismatch (expected live ids/codes/parents). STOP on FAIL.
  4. 03a_schema_116.sql                                      -> 116_SCHEMA_OK
  5. 03b_sections_NIS_org21.sql                              -> SECTIONS_116_OK (with counts)
       Refuses without a matching backup from the last 2 hours. Re-run prints
       ALREADY_APPLIED and changes nothing.
  6. 04_verify_NIS_org21.sql (right after 5)                 -> ALL_PASS
       Checks: counts per section/sub-group, tag checksum + print history equal to
       the 03b audit snapshot, open requisitions unchanged, zero cross-company
       SectionIds, 1614 gone with zero references, KG Year has the 8 classes,
       no 'Grade N' unit names left, stage roles present.
  7. Publish the build later (separate step, Allan's approval). Old build ignores the
     new column/table, so 03a/03b may run before the publish.

ROLLBACK
  Primary: stop the site, RESTORE the .bak from step 1 (WITH REPLACE), start the site,
  re-publish the previous build if the new one was published.
  rollback\99_ROLLBACK_116_schema_DO_NOT_RUN.sql only drops the schema (needs @confirm
  edited to YES; leaves the stage roles). It does NOT undo the 1614 delete or renames.
  Use only if the old build is live and a restore is not possible.

APPROVAL BEHAVIOUR (document for users)
  The 'Section Head' stage is approved only by the section's head, or its deputy when
  the section setting allows deputy-when-head-away. HOD, admins and the requester can't
  approve that stage. If the section has no eligible approver (no head, or head away in
  head-only mode, or a school-wide unit) the request stays BLOCKED at that stage with a
  visible reason until a head/deputy is set in Settings > Sections.

ASSUMPTIONS TO CONFIRM (Allan)
  - Middle School (Y7-9) is its own section; Senior holds only O levels/A levels.
  - Legacy setting AssetTag.Prefix.Section.Senior is copied to Senior School only.
  - Rooms/classes named like 'Grade 10A' are not renamed (only display wording changes).
  - AuditLog history rows that mention EntityId 1614 are left as history.

LOCAL VALIDATION (local_validation_LOCAL_ONLY\ - NEVER run on live)
  LOCAL_NIS_org21_*, LOCAL_TESTWF_org13_*  : local dev DB, mapped by local ids
  SIM_00_setup_SCRATCH_ONLY + SIM_LIVE_PATH_org21_* : scratch restore only; builds a
  live-shaped 1614 with 8 classes and references and runs the full delete path.
