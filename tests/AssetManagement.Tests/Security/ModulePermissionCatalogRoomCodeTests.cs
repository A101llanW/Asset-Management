using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Application.Security;
using NUnit.Framework;

namespace AssetManagement.Tests.Security
{
    [TestFixture]
    public class ModulePermissionCatalogRoomCodeTests
    {
        [Test]
        public void DepartmentsModule_IncludesEditRoomCode_SeparateFromEditAndSettings()
        {
            var departments = ModulePermissionCatalog.Find(ModulePermissionCatalog.Departments);
            Assert.IsNotNull(departments);
            CollectionAssert.Contains(departments.PermissionCodes.ToList(), RoomCodeEditPermissions.Edit);
            CollectionAssert.Contains(departments.PermissionCodes.ToList(), "Departments.Edit");
            Assert.AreEqual("Departments.EditRoomCode", RoomCodeEditPermissions.Edit);
            Assert.AreNotEqual("Departments.Edit", RoomCodeEditPermissions.Edit);
            Assert.AreNotEqual("Settings.Manage", RoomCodeEditPermissions.Edit);
        }

        [Test]
        public void Migration117_SeedsEditRoomCode_ForCompanyAdminOnly_AndFollowsConsoleRules()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "database", "scripts", "004_Migrations", "117_DepartmentsEditRoomCode.sql")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "repo root not found for 117_DepartmentsEditRoomCode.sql");
            var sql = File.ReadAllText(Path.Combine(dir.FullName, "database", "scripts", "004_Migrations", "117_DepartmentsEditRoomCode.sql"));
            StringAssert.Contains("Departments.EditRoomCode", sql);
            StringAssert.Contains("Edit room and class codes", sql);
            StringAssert.Contains("Company Admin", sql);
            StringAssert.Contains("117_DepartmentsEditRoomCode.sql", sql);
            StringAssert.DoesNotContain("Platform Admin", sql);
            Assert.IsFalse(Regex.IsMatch(sql, "<[A-Za-z]"), "live console forbids less-than followed by a letter");
            Assert.IsFalse(sql.Contains("&#"), "live console forbids ampersand-hash");
            StringAssert.Contains("IF NOT EXISTS (SELECT 1 FROM [dbo].[Permission] WHERE [Code] = N'Departments.EditRoomCode')", sql);
            StringAssert.Contains("AND r.[Name] = N'Company Admin'", sql);
        }
    }
}
