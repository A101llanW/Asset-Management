using System;
using System.IO;
using System.Text.RegularExpressions;
using AssetManagement.Application.Helpers;
using AssetManagement.Infrastructure.Services;
using NUnit.Framework;

namespace AssetManagement.Tests.Feedback
{
    [TestFixture]
    public class FeedbackChatTests
    {
        [Test]
        public void TypesAndStatuses_MatchTheSavedColumns()
        {
            Assert.AreEqual("Error", FeedbackRules.NormalizeType("Error"));
            Assert.AreEqual("ChangeRequest", FeedbackRules.NormalizeType("Change request"));
            Assert.AreEqual("New", FeedbackRules.NormalizeStatus("New"));
            Assert.AreEqual("Seen", FeedbackRules.NormalizeStatus("Seen"));
            Assert.AreEqual("Fixed", FeedbackRules.NormalizeStatus("Fixed"));
        }

        [Test]
        public void Screenshot_ChecksExtensionSizeAndMagicBytes()
        {
            var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            Assert.IsNull(FeedbackRules.ValidateScreenshot("shot.png", "image/png", 79, png));
            Assert.AreEqual("The screenshot file content is not a PNG, JPG or GIF image.",
                FeedbackRules.ValidateScreenshot("shot.png", "image/png", 79, new byte[] { 0x00, 0x01, 0x02, 0x03 }));
            Assert.AreEqual("The screenshot is larger than 5 MB. Use a smaller image.",
                FeedbackRules.ValidateScreenshot("shot.png", "image/png", FeedbackRules.MaxScreenshotBytes + 1, png));
            Assert.AreEqual("The screenshot must be a PNG, JPG or GIF image.",
                FeedbackRules.ValidateScreenshot("shot.bmp", "image/bmp", 79, png));
        }

        [Test]
        public void MissingAlertAddress_UsesTheQaSkipMessage()
        {
            Assert.AreEqual("FeedbackAlertEmail", FeedbackRules.AlertEmailSettingKey);
            Assert.AreEqual("No alert address set (FeedbackAlertEmail).", FeedbackRules.NoAlertAddressMessage);
        }

        [Test]
        public void Migration119_HasFeedbackTablesAndColumns()
        {
            var sql = File.ReadAllText(MigrationPath("119_Feedback.sql"));
            StringAssert.Contains("CREATE TABLE [dbo].[Feedback]", sql);
            StringAssert.Contains("CREATE TABLE [dbo].[FeedbackMessage]", sql);
            StringAssert.Contains("[CreatedByEmail]", sql);
            StringAssert.Contains("[FeedbackType]", sql);
            StringAssert.Contains("[UserLastReadAt]", sql);
            StringAssert.Contains("[AdminLastReadAt]", sql);
            StringAssert.Contains("[ScreenshotStoredName]", sql);
            StringAssert.Contains("[EmailAlertStatus]", sql);
            StringAssert.Contains("119_Feedback.sql", sql);
            Assert.IsFalse(Regex.IsMatch(sql, "<[A-Za-z]"));
            Assert.IsTrue(File.Exists(Path.Combine(RepoRoot(), "database", "scripts", "ops", "119_Rollback_Feedback_PREPARE_DO_NOT_RUN.sql")));
            Assert.IsFalse(File.Exists(MigrationPath("119_Rollback_Feedback_PREPARE_DO_NOT_RUN.sql")));
        }

        [Test]
        public void Purge_DeletesFeedbackMessageThenFeedback_AndHistoryBeforeAsset()
        {
            var tables = OrganizationPurgeSql.GetDeletedTableNames();
            CollectionAssert.Contains(tables, "FeedbackMessage");
            CollectionAssert.Contains(tables, "Feedback");
            CollectionAssert.Contains(tables, "AssetTagHistory");
            Assert.Less(System.Array.IndexOf(tables, "FeedbackMessage"), System.Array.IndexOf(tables, "Feedback"));
            Assert.Less(System.Array.IndexOf(tables, "AssetTagHistory"), System.Array.IndexOf(tables, "Asset"));
        }

        [Test]
        public void EmailService_ReportsFailedSendsAsFailed()
        {
            var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AssetManagement.Infrastructure", "Services", "EmailService.cs"));
            StringAssert.Contains("if (lastError != null)", source);
            StringAssert.DoesNotContain("if (critical && lastError != null)", source);
        }

        [Test]
        public void Layout_IncludesTheSignedInFeedbackWidget()
        {
            var layout = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AssetManagement.Web", "Views", "Shared", "_Layout.cshtml"));
            StringAssert.Contains("_FeedbackChat", layout);
            StringAssert.Contains("feedback-chat.js", layout);
        }

        [Test]
        public void TenantFeedbackController_BlocksImpersonatingAdmins_OnEveryAction()
        {
            var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AssetManagement.Web", "Controllers", "FeedbackController.cs"));
            StringAssert.Contains("scope.IsImpersonating()", source);
            Assert.AreEqual(5, Regex.Matches(source, "if \\(IsImpersonating\\(\\)\\)").Count, "List, Thread, Screenshot, Create and Reply must each block impersonation");
            StringAssert.Contains("Response.StatusCode = 403;", source);
        }

        [Test]
        public void ScreenshotActions_SendNosniff_OnTenantAndPlatformControllers()
        {
            foreach (var parts in new[]
            {
                new[] { "src", "AssetManagement.Web", "Controllers", "FeedbackController.cs" },
                new[] { "src", "AssetManagement.Web", "Areas", "Platform", "Controllers", "FeedbackController.cs" }
            })
            {
                var source = File.ReadAllText(Path.Combine(RepoRoot(), Path.Combine(parts)));
                var start = source.IndexOf("public ActionResult Screenshot(int id)", StringComparison.Ordinal);
                Assert.Greater(start, -1, parts[parts.Length - 1] + " has a Screenshot action");
                var end = source.IndexOf("return File(path, message.ScreenshotContentType", start, StringComparison.Ordinal);
                Assert.Greater(end, start, parts[parts.Length - 1] + " Screenshot returns the file");
                var body = source.Substring(start, end - start);
                StringAssert.Contains("Response.AddHeader(\"X-Content-Type-Options\", \"nosniff\");", body, parts[parts.Length - 1] + " Screenshot sets nosniff");
            }
        }

        [Test]
        public void Rollback119_RefusesToRun_UnlessConfirmRollbackIsYes()
        {
            var sql = File.ReadAllText(Path.Combine(RepoRoot(), "database", "scripts", "ops", "119_Rollback_Feedback_PREPARE_DO_NOT_RUN.sql"));
            StringAssert.Contains("ConfirmRollback=\"YES\"", sql);
            StringAssert.Contains("IF N'$(ConfirmRollback)' <> N'YES'", sql);
            StringAssert.Contains("SET NOEXEC ON;", sql);
            Assert.Less(sql.IndexOf("$(ConfirmRollback)", StringComparison.Ordinal), sql.IndexOf("DROP TABLE", StringComparison.Ordinal), "the guard comes before the drops");
            StringAssert.Contains("IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'", sql);
        }
        private static string MigrationPath(string name)
        {
            return Path.Combine(RepoRoot(), "database", "scripts", "004_Migrations", name);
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
