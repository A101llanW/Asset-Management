using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Security;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    [TestFixture]
    public class AssetTagRetireReuseTests
    {
        [Test]
        public void ParkedTag_MatchesQaShape()
        {
            Assert.AreEqual("SS-MU-158~R87740", AssetTagRetireRules.ParkedTag("SS-MU-158", 87740));
            Assert.IsTrue(AssetTagRetireRules.IsParkedTag("SS-MU-158~R87740"));
            Assert.IsFalse(AssetTagRetireRules.IsParkedTag("SS-MU-158"));
        }

        [Test]
        public void Retire_RequiresReasonConfirm_AndNoteForOther()
        {
            Assert.AreEqual("Tick the confirm box to retire this asset and free its tag.", AssetTagRetireRules.Validate("Other", "QA test", false));
            Assert.AreEqual("Add a short note when the reason is Other.", AssetTagRetireRules.Validate("Other", " ", true));
            Assert.IsNull(AssetTagRetireRules.Validate("Other", "QA test", true));
            Assert.IsNull(AssetTagRetireRules.Validate("Stolen", null, true));
            Assert.AreEqual("Scrapped", AssetTagRetireRules.NormalizeReason("Scrapped / written off"));
        }

        [Test]
        public void OldWayRetiredTags_StayLocked()
        {
            var retired = new AssetManagement.Domain.Entities.Asset
            {
                Id = 83159,
                AssetTag = "PR-Y6B-016",
                AssetName = "Student desk (locker)",
                CurrentStatus = AssetManagement.Domain.Enums.AssetStatus.Retired,
                IsActive = true
            };
            var result = AssetTagReuseRules.Check("PR-Y6B-016", null, new[] { retired }, false, x => true);
            Assert.AreEqual(AssetTagReuseRules.Outcome.Retired, result.Outcome);
            StringAssert.Contains("belonged to a retired asset", result.Message);
        }

        [Test]
        public void Catalog_IncludesRetireTagPermission()
        {
            var assets = ModulePermissionCatalog.Find(ModulePermissionCatalog.Assets);
            CollectionAssert.Contains(assets.PermissionCodes.ToList(), "Assets.RetireTag");
            Assert.AreEqual("Assets", ModulePermissionCatalog.ResolveModule("RetiredAssets"));
        }

        [Test]
        public void Migration118_CreatesHistoryAndPermission_AndFollowsConsoleRules()
        {
            var sql = ReadMigration("118_AssetTagHistory.sql");
            StringAssert.Contains("AssetTagHistory", sql);
            StringAssert.Contains("Assets.RetireTag", sql);
            StringAssert.Contains("Company Admin", sql);
            StringAssert.Contains("OriginalTag", sql);
            StringAssert.Contains("ParkedTag", sql);
            StringAssert.Contains("ReusedByAssetId", sql);
            StringAssert.Contains("118_AssetTagHistory.sql", sql);
            Assert.IsFalse(Regex.IsMatch(sql, "<[A-Za-z]"), "live console forbids less-than followed by a letter");
            Assert.IsFalse(sql.Contains("&#"), "live console forbids ampersand-hash");
            Assert.IsTrue(File.Exists(Path.Combine(RepoRoot(), "database", "scripts", "ops", "118_Rollback_AssetTagHistory_PREPARE_DO_NOT_RUN.sql")));
            Assert.IsFalse(File.Exists(MigrationPath("118_Rollback_AssetTagHistory_PREPARE_DO_NOT_RUN.sql")));
        }

        [Test]
        public void Rollback118_RefusesToRun_UnlessConfirmRollbackIsYes()
        {
            var sql = File.ReadAllText(Path.Combine(RepoRoot(), "database", "scripts", "ops", "118_Rollback_AssetTagHistory_PREPARE_DO_NOT_RUN.sql"));
            StringAssert.Contains("ConfirmRollback=\"YES\"", sql);
            StringAssert.Contains("IF N'$(ConfirmRollback)' <> N'YES'", sql);
            StringAssert.Contains("SET NOEXEC ON;", sql);
            Assert.Less(sql.IndexOf("$(ConfirmRollback)", StringComparison.Ordinal), sql.IndexOf("DROP TABLE", StringComparison.Ordinal), "the guard comes before the drop");
            StringAssert.Contains("IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'", sql);
        }
        [Test]
        public void DetailsPage_HasReuseIconClass_AndRetireLink()
        {
            var view = ReadRepo("src", "AssetManagement.Web", "Views", "Assets", "Details.cshtml");
            StringAssert.Contains("am-tag-reuse-icon", view);
            StringAssert.Contains("This tag was used before on a retired asset", view);
            StringAssert.Contains("RetiredAssets", view);
        }

        private static string ReadMigration(string name)
        {
            return File.ReadAllText(MigrationPath(name));
        }

        private static string MigrationPath(string name)
        {
            return Path.Combine(RepoRoot(), "database", "scripts", "004_Migrations", name);
        }

        private static string ReadRepo(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(RepoRoot(), Path.Combine(parts)));
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AssetManagementModule.sln")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "repo root not found");
            return dir.FullName;
        }
    }
}
