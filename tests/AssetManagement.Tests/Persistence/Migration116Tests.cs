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
            Assert.GreaterOrEqual(files.Length, 17);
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
                                      "03b_sections_NIS_org21.sql", "SECTIONS_116_OK", "04_verify_NIS_org21.sql", "ALL_PASS", "RESTORE", "BLOCKED" })
            {
                StringAssert.Contains(s, readme, s);
            }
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
        public void Rollback_IsConfirmGuarded_AndLocalOnlyFilesAreSeparated()
        {
            StringAssert.Contains("@confirm NVARCHAR(10) = N'NO'", Read("rollback", "99_ROLLBACK_116_schema_DO_NOT_RUN.sql"));
            StringAssert.Contains("AssetManagementModuleDb_Scratch116", Read("local_validation_LOCAL_ONLY", "SIM_00_setup_SCRATCH_ONLY.sql"));
            Assert.IsEmpty(Directory.GetFiles(Kit(), "SIM_*.sql"), "Scratch-only files must stay in local_validation_LOCAL_ONLY.");
        }
    }
}
