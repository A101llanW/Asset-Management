using System.IO;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantRule2IndependenceTests
    {
        [Test]
        public void T6_T7_AssistantGuard_DoesNotApplyToSysConsolePaths()
        {
            Assert.IsFalse(AssistantTenantGuard.AppliesToPath("/Sys/Database/Index"));
            Assert.IsFalse(AssistantTenantGuard.AppliesToPath("/Sys/DataConsole/Index"));
            Assert.IsFalse(AssistantTenantGuard.AppliesToPath("/DatabaseConsole/Index"));
        }

        [Test]
        public void T6_T8_DatabaseConsole_StillUsesActualPlatformAdminGate()
        {
            var source = TestRepoFiles.Read("src", "AssetManagement.Web", "Controllers", "DatabaseConsoleController.cs");
            StringAssert.Contains("IsActualPlatformAdmin()", source);
            StringAssert.Contains("DatabaseConsoleAllowedIps", source);
        }

        [Test]
        public void T6_RouteConfig_RegistersSysBeforeTenant()
        {
            var source = TestRepoFiles.Read("src", "AssetManagement.Web", "App_Start", "RouteConfig.cs");
            var sysIndex = source.IndexOf("Sys/Database", System.StringComparison.Ordinal);
            var tenantIndex = source.IndexOf("{tenant}/", System.StringComparison.Ordinal);
            Assert.Greater(sysIndex, 0);
            Assert.Greater(tenantIndex, 0);
            Assert.Less(sysIndex, tenantIndex);
        }

        [Test]
        public void T8_FilterConfig_DoesNotRegisterAssistantGuardGlobally()
        {
            var source = TestRepoFiles.Read("src", "AssetManagement.Web", "App_Start", "FilterConfig.cs");
            StringAssert.DoesNotContain("AssistantTenantGuard", source);
        }
    }
}