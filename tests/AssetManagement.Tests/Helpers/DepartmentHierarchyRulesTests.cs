using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Enums;
using NUnit.Framework;

namespace AssetManagement.Tests.Helpers
{
    [TestFixture]
    public class DepartmentHierarchyRulesTests
    {
        [Test]
        public void IsOrganizational_IncludesRoom()
        {
            Assert.IsTrue(DepartmentHierarchyRules.IsOrganizational(DepartmentKind.Room));
            Assert.IsFalse(DepartmentHierarchyRules.IsAcademic(DepartmentKind.Room));
        }

        [Test]
        public void DisplayLabel_Room()
        {
            Assert.AreEqual("Room", DepartmentHierarchyRules.DisplayLabel(DepartmentKind.Room));
        }

        [Test]
        public void DisplayLabel_SubDepartment_IsSubUnit()
        {
            Assert.AreEqual("Sub-unit", DepartmentHierarchyRules.DisplayLabel(DepartmentKind.SubDepartment));
        }

    }
}