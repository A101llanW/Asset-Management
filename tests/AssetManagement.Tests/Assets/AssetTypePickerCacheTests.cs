using System.Collections.Generic;
using System.Web;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Queries;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// The asset classification picker lists types from the per-organization cached list. A new type
    /// (even one with no assets yet) must reach the picker as soon as the type pages call InvalidateCategories.
    /// </summary>
    [TestFixture]
    public class AssetTypePickerCacheTests
    {
        [Test]
        public void InvalidateCategories_DropsCachedTypeLists_ForThatOrganizationOnly()
        {
            var cache = new ReferenceDataCache(Mock.Of<ISqlConnectionFactory>());
            HttpRuntime.Cache.Insert("org:9201:assettypes:active", new List<AssetTypeLookupVm>());
            HttpRuntime.Cache.Insert("org:9201:assettypes:all", new List<AssetTypeLookupVm>());
            HttpRuntime.Cache.Insert("org:92011:assettypes:all", new List<AssetTypeLookupVm>());
            HttpRuntime.Cache.Insert("org:9201:suppliers:all", new List<string>());

            cache.InvalidateCategories(9201);

            Assert.IsNull(HttpRuntime.Cache["org:9201:assettypes:active"], "Active type list must be dropped.");
            Assert.IsNull(HttpRuntime.Cache["org:9201:assettypes:all"], "Full type list (Edit form) must be dropped.");
            Assert.IsNotNull(HttpRuntime.Cache["org:92011:assettypes:all"], "Other organization (prefix collision) must be untouched.");
            Assert.IsNotNull(HttpRuntime.Cache["org:9201:suppliers:all"], "Unrelated lists must be untouched.");

            HttpRuntime.Cache.Remove("org:92011:assettypes:all");
            HttpRuntime.Cache.Remove("org:9201:suppliers:all");
        }
    }
}