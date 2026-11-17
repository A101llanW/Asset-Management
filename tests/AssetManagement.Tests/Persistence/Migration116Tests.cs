using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace AssetManagement.Tests.Persistence
{
    /// <summary>Migration 116 (company-managed sections): schema file rules and the live console kit rules.</summary>
    [TestFixture]
    public class Migration116Tests
    {
        private const string ScriptName = "116_OrganizationSection.sql";
        private const string KitFolder = "LiveDB_Update_20261116_116";

        private static string ScriptsDir()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                var candidate = Path.Combine(directory.FullName, "database", "scripts");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive("database/scripts not found.");
            return null;
        }

        private static string Kit()
        {
            return Path.Combine(ScriptsDir(), "ops", KitFolder);
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { Kit() }.Concat(parts).ToArray()));
        }

        [Test]
        public void MigrationNumber_IsUniqueInTheMigrationsFolder()
        {
            Assert.AreEqual(1, Directory.GetFiles(Path.Combine(ScriptsDir(), "004_Migrations"), "116_*.sql").Length);
        }

        [Test]
        public void Migration_IsAdditive_Idempotent_AndTransactional()
        {
            var sql = File.ReadAllText(Path.Combine(ScriptsDir(), "004_Migrations", ScriptName));
            StringAssert.Contains("SET XACT_ABORT ON;", sql);
            StringAssert.Contains("BEGIN TRANSACTION;", sql);
            StringAssert.Contains("COMMIT TRANSACTION;", sql);
            StringAssert.Contains("WHERE [ScriptName] = N'" + ScriptName + "'", sql);
            StringAssert.Contains("116_SCHEMA_OK", sql);
            StringAssert.Contains("FK_Department_OrganizationSection", sql);
            StringAssert.Contains("UX_OrganizationSection_Org_Code", sql);
            StringAssert.Contains("UX_OrganizationSection_Org_Name", sql);
            StringAssert.Contains("CK_OrganizationSection_SubGroupNoOwnSettings", sql);
            StringAssert.Contains("[ParentSectionId] IS NULL OR ([HeadUserId] IS NULL AND [DeputyHeadUserId] IS NULL AND [TagPrefix] IS NULL", sql);

            var executable = string.Join("\n", sql.Split('\n').Where(x => !x.TrimStart().StartsWith("--", StringComparison.Ordinal)));
            foreach (var banned in new[] { "DROP COLUMN", "DROP TABLE", "DELETE ", "TRUNCATE", "\nGO" })
            {
                StringAssert.DoesNotContain(banned, executable, banned);
            }

            var kit = Read("03a_schema_116.sql");
            StringAssert.Contains("is_copy_only", kit, "Kit 03a adds the backup guard.");
            foreach (var part in new[] { "116_SCHEMA_OK", "FK_Department_OrganizationSection", "UX_OrganizationSection_Org_Code", "N'" + ScriptName + "'" })
            {
                StringAssert.Contains(part, kit, part);
            }
        }

        [Test]
        public void EveryKitFile_FollowsTheConsoleRules_AndEndsInAResult()
        {
            var files = Directory.GetFiles(Kit(), "*.sql", SearchOption.AllDirectories);
            Assert.GreaterOrEqual(files.Length, 21);
            foreach (var f in files)
            {
                var sql = File.ReadAllText(f);
                var name = Path.GetFileName(f);
                Assert.IsFalse(Regex.IsMatch(sql, "<[A-Za-z]"), name + ": '<' followed by a letter");
                StringAssert.DoesNotContain("&#", sql, name);
                Assert.IsFalse(Regex.IsMatch(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase), name + ": GO");
                StringAssert.DoesNotContain("\\", sql, name + ": use NCHAR(92) for backslashes");
                StringAssert.Contains("RESULT", sql, name);
            }
        }

        [Test]
        public void ReadmeRunOrder_ListsEveryStep_AndTheRollback()
        {
            var readme = Read("README_RUN_ORDER.txt");
            foreach (var s in new[] { "01_backup.sql", "BACKUP_OK", "02_precheck_NIS_org21.sql", "READY", "03a_schema_116.sql", "116_SCHEMA_OK",
                                      "03b_sections_NIS_org21.sql", "SECTIONS_116_OK", "04_verify_NIS_org21.sql", "ALL_PASS", "RESTORE", "BLOCKED",
                                      "02c_precheck_unit_names.sql", "03c_unit_names.sql", "UNIT_NAMES_116_OK", "04c_verify_unit_names.sql",
                                      "99c_ROLLBACK_unit_names_DO_NOT_RUN.sql", "OFF by default", "Only AuditLog history is ignored",
                                      "bak_refs_to_clear_in_03b", "Migration116.BakRefsCleared", "KEPT AS IS", "ZZ-QA3-Grade-1" })
            {
                StringAssert.Contains(s, readme, s);
            }

            StringAssert.DoesNotContain("03t_", readme, "the Test-WF 1613 delete step was removed (Allan: IGNORE)");
            StringAssert.DoesNotContain("SIM_01t", readme);
        }

        [Test]
        public void LiveChange_RequiresARecentBackup_MatchesById_AndThrowsOnLeftoverReferences()
        {
            var sql = Read("03b_sections_NIS_org21.sql");
            StringAssert.Contains("msdb", sql);
            StringAssert.Contains("is_copy_only", sql);
            StringAssert.Contains("SET XACT_ABORT ON;", sql);
            StringAssert.Contains("1614", sql);
            StringAssert.Contains("THROW", sql);
            StringAssert.Contains("Migration116.Sections", sql);
            StringAssert.Contains("@org INT = 21", sql);
        }

        [Test]
        public void DeleteGuard_IgnoresOnlyAuditHistory_AndClearsBakSnapshotReferencesInsideTheTransaction()
        {
            foreach (var file in new[] { "02_precheck_NIS_org21.sql", "03b_sections_NIS_org21.sql", "04_verify_NIS_org21.sql" })
            {
                var sql = Read(file);
                StringAssert.Contains("t.[name] <> N'AuditLog'", sql, file);
                StringAssert.DoesNotContain("t.[name] NOT LIKE N'Bak[_]%'", sql, file + ": Bak_ tables are counted");
                StringAssert.Contains("CASE WHEN t.[name] LIKE N'Bak[_]%' THEN 1 ELSE 0 END, c.[is_nullable]", sql, file);
            }

            // Allan 2026-11-16 12:59 EAT: Bak_ rows that point at 1614 may be cleared. 02 reports them (not a problem).
            var pre = Read("02_precheck_NIS_org21.sql");
            StringAssert.Contains("bak_refs_to_clear_in_03b", pre);
            StringAssert.DoesNotContain("Reference in a Bak_ snapshot table", pre);

            var change = Read("03b_sections_NIS_org21.sql");
            StringAssert.Contains("FROM @refCols WHERE [Snapshot] = 0);", change, "Bak_ snapshot rows are never repointed");
            StringAssert.Contains("WHERE rc.[Snapshot] = 1 AND n.[Rows] > 0", change, "only Bak_ columns the precount found are cleared");
            StringAssert.Contains(" = NULL WHERE ", change, "nullable column -> NULL");
            StringAssert.Contains("N'DELETE FROM ' + QUOTENAME(rc.[SchemaName])", change, "NOT NULL column -> only those rows deleted");
            StringAssert.Contains("ORDER BY rc.[Nullable] DESC", change, "nullable updates run before deletes");
            StringAssert.Contains("THROW 51169", change, "cleared counts must match the precount");
            StringAssert.Contains("Migration116.BakRefsCleared", change);
            StringAssert.Contains("bak_refs_cleared", change);
            Assert.Less(change.IndexOf("BEGIN TRANSACTION;", StringComparison.Ordinal), change.IndexOf("INSERT INTO @bakCleared", StringComparison.Ordinal), "the clear is inside the transaction");
            Assert.Less(change.IndexOf("INSERT INTO @bakCleared", StringComparison.Ordinal), change.IndexOf("THROW 51164", StringComparison.Ordinal), "cleared before the leftover check");
            StringAssert.Contains("THROW 51164", change, "any remaining reference after the move still throws");
            StringAssert.DoesNotContain("DELETE FROM [dbo].[AuditLog]", change, "audit history is kept");

            var verify = Read("04_verify_NIS_org21.sql");
            StringAssert.Contains("CK_OrganizationSection_SubGroupNoOwnSettings", verify);
            StringAssert.Contains("refs_left_to_deleted_unit", verify);
            StringAssert.Contains("bak_refs_cleared_by_03b", verify);
        }

        [Test]
        public void KeptTestWfUnits_AreExcludedByIdCompanyAndName_FromEveryRenameAndGradeCheck_AndNoStepDeletesThem()
        {
            const string keep = "INSERT INTO @keep ([Id], [OrganizationId], [Name]) VALUES (1611, 13, N'ZZ-QA3-Class-1S'), (1613, 13, N'ZZ-QA3-Grade-1'), (1614, 13, N'ZZ-QA3-Class-1Q'), (1615, 13, N'ZZ-QA3-Class-1R');";
            const string notKeptD = "NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = d.[Id] AND k.[OrganizationId] = d.[OrganizationId] AND k.[Name] = d.[Name])";
            foreach (var f in new[] { "02c_precheck_unit_names.sql", "03c_unit_names.sql", "04c_verify_unit_names.sql", "03b_sections_NIS_org21.sql" })
            {
                StringAssert.Contains(keep, Read(f), f);
            }

            StringAssert.Contains(keep, Read("rollback", "99c_ROLLBACK_unit_names_DO_NOT_RUN.sql"));
            StringAssert.Contains(keep, Read("local_validation_LOCAL_ONLY", "LOCAL_TESTWF_org13_03b_sections.sql"));

            var change = Read("03c_unit_names.sql");
            StringAssert.Contains("WHERE d.[OrganizationId] IS NOT NULL AND " + notKeptD + " AND (d.[Name] LIKE N'Grade [0-9]%'", change, "never renamed");
            StringAssert.Contains("FROM @orgs) AND " + notKeptD, change, "not a leftover-Grade problem");
            StringAssert.Contains("FROM @orgs) AND " + notKeptD, Read("02c_precheck_unit_names.sql"));
            StringAssert.Contains("kept_units_left_as_is", Read("02c_precheck_unit_names.sql"));
            var verify = Read("04c_verify_unit_names.sql");
            StringAssert.Contains("WHERE " + notKeptD + " AND (", verify, "04c skips them in the Grade check");
            StringAssert.Contains("has a 03c audit row (it must stay untouched)", verify);
            var rollback = Read("rollback", "99c_ROLLBACK_unit_names_DO_NOT_RUN.sql");
            StringAssert.Contains("a.[OldValues] IS NOT NULL AND " + notKeptD, rollback);

            var testwf = Read("local_validation_LOCAL_ONLY", "LOCAL_TESTWF_org13_03b_sections.sql");
            StringAssert.Contains("WHERE [OrganizationId] = @org AND NOT EXISTS (SELECT 1 FROM @keep k WHERE k.[Id] = [dbo].[Department].[Id]", testwf, "03b names / descriptions skip them");
            StringAssert.Contains("FROM tree t JOIN [dbo].[Department] d ON d.[Id] = t.[Id] WHERE " + notKeptD, testwf, "no section for them");
            StringAssert.Contains("DECLARE @delId INT = NULL;", testwf, "no delete for Test-WF");

            Assert.IsEmpty(Directory.GetFiles(Kit(), "0?t_*.sql", SearchOption.AllDirectories), "the 1613 delete step was removed");
            Assert.IsEmpty(Directory.GetFiles(Kit(), "SIM_01t*.sql", SearchOption.AllDirectories));
            foreach (var f in Directory.GetFiles(Kit(), "*.sql", SearchOption.AllDirectories))
            {
                var sql = File.ReadAllText(f);
                StringAssert.DoesNotContain("@delId INT = 1613", sql, f);
                StringAssert.DoesNotContain("Migration116.TestWFUnitDelete", sql, f);
            }
        }

        [Test]
        public void Nis1614Delete_ActsOnlyOnNisOrg21PrepG00_ReCheckedInsideTheTransaction()
        {
            var change = Read("03b_sections_NIS_org21.sql");
            StringAssert.Contains("DECLARE @org INT = 21;", change);
            StringAssert.Contains("DECLARE @delId INT = 1614;", change);
            StringAssert.Contains("DECLARE @delCode NVARCHAR(80) = N'G00';", change);
            StringAssert.Contains("DECLARE @delName NVARCHAR(400) = N'Prep';", change);
            StringAssert.Contains("THROW 51170", change);
            Assert.Less(change.IndexOf("BEGIN TRANSACTION;", StringComparison.Ordinal), change.IndexOf("THROW 51170", StringComparison.Ordinal));
            Assert.Less(change.IndexOf("THROW 51170", StringComparison.Ordinal), change.IndexOf("INSERT INTO @bakCleared", StringComparison.Ordinal), "re-checked before the Bak_ clear");
            StringAssert.Contains("DELETE FROM [dbo].[Department] WHERE [Id] = @delId AND [OrganizationId] = @org AND [Code] = @delCode;", change);
            foreach (var v in new[] { "LOCAL_TESTWF_org13_03b_sections.sql", "LOCAL_NIS_org21_03b_sections.sql" })
            {
                StringAssert.Contains("DECLARE @delId INT = NULL;", Read("local_validation_LOCAL_ONLY", v), v);
            }
        }

        [Test]
        public void UnitNames03c_IsSetBasedById_Audited_GuardedAndNeverTouchesCodesOrTags()
        {
            var sql = Read("03c_unit_names.sql");
            StringAssert.Contains("SET XACT_ABORT ON;", sql);
            StringAssert.Contains("is_copy_only", sql);
            StringAssert.Contains("LIKE N'Grade [0-9]%' THEN N'Year' + SUBSTRING(d.[Name], 6, 400)", sql);
            StringAssert.Contains("REPLACE(d.[Description], N'Grade ', N'Year ')", sql);
            StringAssert.Contains("JOIN @rn r ON r.[Id] = d.[Id]", sql, "by Id");
            StringAssert.Contains("Migration116.UnitNames.Name", sql);
            StringAssert.Contains("Migration116.UnitNames.Description", sql);
            StringAssert.Contains("THROW 51175", sql, "snapshot (tags / print / requisitions / units) must not change");
            StringAssert.Contains("THROW 51174", sql, "unit count / structure (codes) must not change");
            StringAssert.Contains("Name collision", sql);
            StringAssert.Contains("UNIT_NAMES_116_OK", sql);
            StringAssert.DoesNotContain("[Code] =", sql.Replace("x.[Code]", string.Empty));
            StringAssert.DoesNotContain("UPDATE [dbo].[Asset]", sql);
            StringAssert.DoesNotContain("AssetTag] =", sql);

            var pre = Read("02c_precheck_unit_names.sql");
            StringAssert.Contains("READY", pre);
            StringAssert.DoesNotContain("UPDATE ", pre);
            StringAssert.DoesNotContain("INSERT INTO [dbo]", pre);

            var verify = Read("04c_verify_unit_names.sql");
            StringAssert.Contains("ALL_PASS", verify);
            StringAssert.Contains("Grade text remains", verify);
            StringAssert.Contains("unit count or structure changed since 03c", verify);
            StringAssert.Contains("snapshot differs from 03c", verify);
            StringAssert.DoesNotContain("UPDATE ", verify);

            var rollback = Read("rollback", "99c_ROLLBACK_unit_names_DO_NOT_RUN.sql");
            StringAssert.Contains("@confirm NVARCHAR(10) = N'NO'", rollback);
            StringAssert.Contains("ROLLBACK_UNIT_NAMES_OK", rollback);
        }

        [Test]
        public void Rollback_IsConfirmGuarded_AndLocalOnlyFilesAreSeparated()
        {
            StringAssert.Contains("@confirm NVARCHAR(10) = N'NO'", Read("rollback", "99_ROLLBACK_116_schema_DO_NOT_RUN.sql"));
            StringAssert.Contains("AssetManagementModuleDb[_]Scratch116%", Read("local_validation_LOCAL_ONLY", "SIM_00_setup_SCRATCH_ONLY.sql"));
            StringAssert.Contains("Migration116.UnitNames.Name', N'Migration116.UnitNames.Description')", Read("rollback", "99c_ROLLBACK_unit_names_DO_NOT_RUN.sql"), "99c also marks the per-row audit rows");
            Assert.IsEmpty(Directory.GetFiles(Kit(), "SIM_*.sql"), "Scratch-only files must stay in local_validation_LOCAL_ONLY.");
        }
    }
}
