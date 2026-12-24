using Microsoft.Data.SqlClient;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Web.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>Section filter on the asset register (list, counts, room groups) and in the list defaults (migration 116: company section ids).</summary>
    [TestFixture]
    public class AssetSectionFilterTests
    {
        [Test]
        public void BuildWhereClause_WithoutSection_HasNoSectionFilter_SoNothingChanges()
        {
            Assert.IsFalse(AssetQueryService.BuildWhereClause(null).Contains("@FilterSection"));
            Assert.IsFalse(AssetQueryService.BuildWhereClause(new AssetFilterVm()).Contains("@FilterSection"));
        }

        [TestCase(7)]
        [TestCase(42)]
        public void BuildWhereClause_WithSection_FiltersByTheUnitsSectionOrItsSubGroups_InTheSameTenant(int sectionId)
        {
            var filter = new AssetFilterVm { Section = sectionId };
            var where = AssetQueryService.BuildWhereClause(filter);

            StringAssert.Contains("a.[DepartmentId] IN (SELECT sd.[Id] FROM [Department] sd", where);
            StringAssert.Contains("sd.[OrganizationId] = a.[OrganizationId]", where);
            StringAssert.Contains("sd.[SectionId] = @FilterSection", where);
            StringAssert.Contains("sg.[ParentSectionId] = @FilterSection", where, "a section includes its sub-groups");
            StringAssert.Contains("sg.[OrganizationId] = a.[OrganizationId]", where, "sub-groups of the same company only");
            StringAssert.DoesNotContain(sectionId.ToString(), where, "the value is a parameter, never inlined");

            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, filter);
                Assert.AreEqual(sectionId, command.Parameters["@FilterSection"].Value);
            }
        }

        [Test]
        public void AddFilterParameters_AlwaysDefinesFilterSection_NullWhenNoSection()
        {
            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, new AssetFilterVm());
                Assert.IsTrue(command.Parameters.Contains("@FilterSection"));
                Assert.AreEqual(System.DBNull.Value, command.Parameters["@FilterSection"].Value);
            }
        }

        [Test]
        public void SectionFilter_IsKeptTogetherWithTheOtherFilters()
        {
            var where = AssetQueryService.BuildWhereClause(new AssetFilterVm { Section = 3, DepartmentId = 5 });
            StringAssert.Contains("a.[DepartmentId] = @FilterDepartmentId", where);
            StringAssert.Contains("sd.[SectionId] = @FilterSection", where);
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", where);
        }

        [Test]
        public void ListDefaults_ASectionFilterIsAnExplicitFilter_SoTheUsersOwnDepartmentIsNotForcedOnTop()
        {
            var user = new UserVm { Id = "u1", DepartmentId = 9 };

            var plain = ListRoleDefaultsHelper.ApplyAssetListDefaults(new AssetFilterVm(), user, true, false);
            Assert.AreEqual(9, plain.DepartmentId, "existing behaviour is unchanged");

            var sectioned = ListRoleDefaultsHelper.ApplyAssetListDefaults(new AssetFilterVm { Section = 4 }, user, true, false);
            Assert.IsFalse(sectioned.DepartmentId.HasValue);
            Assert.IsNull(sectioned.CustodianUserId);
            Assert.AreEqual(4, sectioned.Section);
        }
    }
}
