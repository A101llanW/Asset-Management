Migration 116 - company-managed Sections (NIS org 21) + Grade -> Year unit names (all companies)
STAGED - NOT RUN ON LIVE
=====================================================================================
Branch feature/company-sections. Nothing here has been run on live. Run only when Allan approves the publish window,
via the app console /Sys/Database (skill live-db-console-script-run).
16 Nov 2026: validated end to end on throwaway restores of AssetManagementModuleDb_pre_116_20261116_120014.bak only
(never on the dev DB AssetManagementModuleDb, never on live; the copies were dropped). Results:
docs/LIVE-DEPLOY-CHANGELOG.md (latest 2026-11-16 entry).

SCOPE
  Sections are not departments. They group units for filters, reports, tag prefixes and ONE optional approval
  step. The Section Head step is OFF by default: it is used only where a company places the role
  "Section Head" (or "Section Head (incl. person requests)") as a stage in an approval flow.

  03a  Schema (whole DB, additive, idempotent): new table OrganizationSection,
       new nullable Department.SectionId (+ composite FK to OrganizationSection on
       (SectionId, OrganizationId)), indexes, SchemaMigrationHistory row 116, and
       CK_OrganizationSection_SubGroupNoOwnSettings (a sub-group has no head, deputy, approval / visibility flags
       or tag prefix of its own; added WITH CHECK also on a database that already has the table).
       Old columns (Department.Section, *HeadUserId) are left in place, unused by code.
  03b  Data for ONE company: NIS, OrganizationId 21, matched by Id (not by name).
       - creates sections KG, Prep, Middle School (Years 7-9, confirmed by Allan), Senior School; sub-groups
         O levels and A levels under Senior School (one level deep). Sub-groups are grouping / filtering only:
         approval, head visibility and the tag prefix come from Senior School.
       - creates a KG Year (code KG) from unit 1614's settings (live has no KG Year)
       - moves the 8 classes 1616-1623 (GALAXYA..RAINBOW) under the KG Year and
         repoints EVERY reference to 1614 (all FKs to Department + all int
         *DepartmentId columns) to the KG Year; THROWs and rolls back if any remain.
         Only AuditLog history is ignored (old audit rows for 1614 are kept as history; AuditLog stores
         the id as text). Bak_ snapshot rows that point at 1614 are CLEARED first (Allan 2026-11-16
         12:59 EAT: OK to clear): a nullable column is set to NULL, a NOT NULL column has only those rows
         deleted; counts per table are returned (bak_refs_cleared) and logged (AuditLog
         Migration116.BakRefsCleared); a count that differs from the precount THROWs. 02 lists them in
         bak_refs_to_clear_in_03b (report only, not a FAIL). Recovery of those rows = the step 01 backup.
       - deletes old unit 1614 'Prep' (G00)
       - assigns Years 2-6 + their homerooms -> Prep; the 10 Prep rooms 1582-1591 -> Prep;
         Years 7-9 -> Middle School; Years 10-11 -> O levels; Years 12-13 -> A levels;
         everything else (Bursary, Transport, Admin, shared rooms) -> school-wide (NULL)
       - renames stored 'Grade N' -> 'Year N' and 'Grade N homerooms' -> 'Year N homerooms' for NIS
         (codes G02..G13 unchanged; rooms / classes are step 03c); creates stage roles 'Section Head' and
         'Section Head (incl. person requests)' (not placed in any approval flow)
       - asset tags, print history and requisitions are NOT touched; a before/after
         snapshot (tag checksum, print counts, open requisitions) must match or it THROWs
  03c  Unit names, ALL companies that have them, by Id, set-based (Department.Name / Description only):
       Name 'Grade nX' -> 'Year nX' (e.g. 'Grade 10A' -> 'Year 10A', also any remaining 'Grade N' Years and
       'Grade N homerooms'); descriptions containing 'Grade n' get 'Grade ' -> 'Year '. Codes, parents, kinds,
       tag initials, asset tags and print history are never changed (checked: unit count + structure checksum
       per company, whole-database tag / print / requisition snapshot). One AuditLog row per changed name or
       description keeps the exact old text (used by 99c). Refuses on a name collision (same company + parent)
       or on 'Grade' text the rules would not fix in a company in scope (fix those by hand first).
  KEPT AS IS (Allan 2026-11-16 13:53 EAT "IGNORE"): Test-WF (OrganizationId 13) QA unit 1613 'ZZ-QA3-Grade-1'
       and its classes 1611 'ZZ-QA3-Class-1S', 1614 'ZZ-QA3-Class-1Q', 1615 'ZZ-QA3-Class-1R' (with their test asset
       and Bak_SmokeDept_20261027 rows) are never touched by 03b or 03c: no rename, no description change, no
       section, no delete; 02c / 04c do not count their 'Grade' text. Matched by Id AND company AND exact name
       (@keep in every file), so nothing else is excluded. The NIS 1614 delete in 03b acts only on NIS org 21
       'Prep' (G00, a top-level Year): 02 / 03b refuse otherwise and 03b re-checks it (THROW 51170) inside the
       transaction before the Bak_ clear, so it can never act on the local Test-WF class 1614.
  Heads/deputies, visibility flags, approval mode and tag prefixes are set afterwards
  in the app (Settings > Sections). Nothing is set by default (flags off).

RUN ORDER (one file per console run; each ends in a one-row RESULT)
  1. Stop nothing yet. Run 01_backup.sql                     -> BACKUP_OK  (note the .bak path)
  2. 01b_backup_check.sql                                    -> BACKUP_OK  (copy_only, checksum, <2h)
  3. 02_precheck_NIS_org21.sql                               -> READY
       FAIL lists every mismatch (expected live ids/codes/parents). STOP on FAIL.
       bak_refs_to_clear_in_03b lists Bak_ rows that point at 1614 (report only; 03b clears them).
  4. 03a_schema_116.sql                                      -> 116_SCHEMA_OK
  5. 03b_sections_NIS_org21.sql                              -> SECTIONS_116_OK (with counts)
       Refuses without a matching backup from the last 2 hours. Re-run prints
       ALREADY_APPLIED and changes nothing.
       Result also has bak_rows_set_null, bak_rows_deleted and bak_refs_cleared (per table).
  6. 04_verify_NIS_org21.sql (right after 5)                 -> ALL_PASS
       Checks: counts per section/sub-group, tag checksum + print history equal to
       the 03b audit snapshot, open requisitions unchanged, zero cross-company
       SectionIds, 1614 gone with zero references (incl. Bak_ tables; refs_left_to_deleted_unit = 0),
       KG Year has the 8 classes, no 'Grade N' Year names left, stage roles present, the sub-group check
       constraint is trusted and no sub-group has own head / deputy / flags / prefix. bak_refs_cleared_by_03b
       shows the logged per-table counts.
 7. 02c_precheck_unit_names.sql                              -> READY (counts per company, first renames;
       kept_units_left_as_is = 4 where the Test-WF QA units exist, else 0)
 8. 03c_unit_names.sql                                       -> UNIT_NAMES_116_OK (companies, names, descriptions)
       Same backup guard (pre_116 backup from the last 2 hours). Re-run prints ALREADY_APPLIED.
 9. 04c_verify_unit_names.sql (right after 8)                -> ALL_PASS
       Zero 'Grade' in unit names / descriptions of every company in scope (except the kept Test-WF QA
       units), unit counts and structure (codes) unchanged, tag checksum / print history / open requisitions
       unchanged, every audited name still has its new value, no kept unit has a 03c audit row.
10. Publish the build later (separate step, Allan's approval). Old build ignores the
    new column/table, so 03a/03b/03c may run before the publish.

ROLLBACK
  Primary: stop the site, RESTORE the .bak from step 1 (WITH REPLACE), start the site,
  re-publish the previous build if the new one was published.
  rollback\99_ROLLBACK_116_schema_DO_NOT_RUN.sql only drops the schema (needs @confirm
  edited to YES; leaves the stage roles). It does NOT undo the 1614 delete or renames.
  Use only if the old build is live and a restore is not possible.
  rollback\99c_ROLLBACK_unit_names_DO_NOT_RUN.sql undoes step 03c only: puts back the exact old
  names / descriptions from the 03c audit rows where the unit still has the 03c value (needs @confirm
  = YES). The 03b Year / homeroom renames are undone only by the restore.
  03b step 3a (Bak_ rows of 1614 set NULL / deleted) is undone only by the restore.
  99c never touches the kept Test-WF units (03c never audits them; 99c also skips them by @keep).

APPROVAL BEHAVIOUR (document for users)
  The Section Head step is OPTIONAL and OFF by default. A flow without a Section Head stage is never
  held for a section head, even when no head or deputy is set (nothing is added to any flow by 116).
  Only where a company places the stage in the flow being evaluated: it is approved only by the
  section's head, or its deputy when the section allows deputy-when-head-away. HOD, admins and the
  requester can't approve that stage. If there is then no eligible approver (no head, or head away in
  head-only mode, or a school-wide unit in a flow with no other stage) the request stays BLOCKED at that
  stage with a visible reason until a head/deputy is set in Settings > Sections.
  Sub-groups (O levels, A levels) have no head, deputy, approval or visibility of their own: Senior
  School's head / deputy / settings apply to their units, and they share Senior School's tag prefix.

ASSUMPTIONS TO CONFIRM (Allan)
  - Middle School (Y7-9) is its own section; Senior holds only O levels/A levels (confirmed by Allan).
  - Legacy setting AssetTag.Prefix.Section.Senior is copied to Senior School only.
  - Rooms/classes 'Grade 10A' -> 'Year 10A' (03c, all companies; the UI still shows the short form 10A).
  - AuditLog history rows that mention EntityId 1614 are left as history (confirmed by Allan).

The local dev DB AssetManagementModuleDb was migrated before these changes (it has no
  CK_OrganizationSection_SubGroupNoOwnSettings) and is left as it is.

LOCAL VALIDATION (local_validation_LOCAL_ONLY\ - NEVER run on live)
  LOCAL_NIS_org21_*, LOCAL_TESTWF_org13_*  : local dev DB, mapped by local ids
  LOCAL run order on a scratch restore: 01, 01b, LOCAL_NIS_org21 02/03a/03b/04, LOCAL_TESTWF_org13 02/03b/04,
  02c/03c/04c (03a once; 02c/03c/04c are the kit-root files).
  SIM_00_setup_SCRATCH_ONLY + SIM_LIVE_PATH_org21_* : scratch restore only (DB name AssetManagementModuleDb_Scratch116*);
  builds a live-shaped 1614 (3814) with 8 classes, references and Bak_ rows (nullable and NOT NULL) and runs the full
  delete path including the Bak_ clear (never a row of the kept Test-WF units).
