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
    }
}