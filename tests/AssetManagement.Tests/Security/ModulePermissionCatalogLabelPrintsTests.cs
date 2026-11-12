using System.Linq;
using AssetManagement.Application.Security;
using AssetManagement.Application.Services;
using NUnit.Framework;

namespace AssetManagement.Tests.Security
{
    [TestFixture]
    public class ModulePermissionCatalogLabelPrintsTests
    {
        [Test]
        public void ReportsModule_IncludesLabelPrints_AndResolvesController()
        {
            var reports = ModulePermissionCatalog.Find(ModulePermissionCatalog.Reports);
            Assert.IsNotNull(reports);
            CollectionAssert.Contains(reports.PermissionCodes.ToList(), LabelPrintReportPermissions.View);
            Assert.AreEqual(ModulePermissionCatalog.Reports, ModulePermissionCatalog.ResolveModule("LabelPrints"));
            Assert.AreEqual(ModulePermissionCatalog.Reports, ModulePermissionCatalog.ResolveModule("labelprints"));
        }
    }
}