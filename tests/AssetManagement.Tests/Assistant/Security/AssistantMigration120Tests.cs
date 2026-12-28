using System;
using System.IO;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantMigration120Tests
    {
        [Test]
        public void T34_MigrationScript_DefinesAllAssistantTables()
        {
            var path = TestRepoFiles.RepoFile("database", "scripts", "004_Migrations", "120_AssistantSecurity.sql");
            var sql = File.ReadAllText(path);
            StringAssert.Contains("TenantAssistantSettings", sql);
            StringAssert.Contains("AssistantConversation", sql);
            StringAssert.Contains("AssistantMessage", sql);
            StringAssert.Contains("AssistantPendingAction", sql);
            StringAssert.Contains("AssistantAuditLog", sql);
            StringAssert.Contains("MaxTurnsPerDay", sql);
            StringAssert.Contains("120_AssistantSecurity.sql", sql);
        }

        [Test]
        public void T34b_MigrationScript_HasNoGoBatchSeparators()
        {
            var path = TestRepoFiles.RepoFile("database", "scripts", "004_Migrations", "120_AssistantSecurity.sql");
            var sql = File.ReadAllText(path);
            foreach (var line in sql.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
            {
                var trimmed = line.Trim();
                if (string.Equals(trimmed, "GO", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Fail("120_AssistantSecurity.sql must not contain GO batch separators (SYS DB console).");
                }
            }
        }
    }
}