using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Controllers;
using AssetManagement.Web.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-12: Bulk Label Print type-ahead Category / Type / Sub-type, auto-load + paged search, removed Code type picker,
    /// Check printer, and the Asset register Load button. No test here prints or contacts a printer: Check printer is
    /// exercised with a fake Browser Print (tests/js) and source guards; printing tests elsewhere use DryRunLabelPrintDispatcher.
    /// </summary>
    [TestFixture]
    public class LabelPrintTypeaheadTests
    {
        private const int Org = 13;
        private const int OtherOrg = 99;

        private static AssetCategory[] Categories()
        {
            return new[]
            {
                new AssetCategory { Id = 1, OrganizationId = Org, Name = "ICT", IsActive = true },
                new AssetCategory { Id = 2, OrganizationId = Org, Name = "Furniture", IsActive = true },
                new AssetCategory { Id = 3, OrganizationId = Org, Name = "Retired", IsActive = false },
                new AssetCategory { Id = 9, OrganizationId = OtherOrg, Name = "ICT other school", IsActive = true }
            };
        }

        private static AssetType[] Types()
        {
            return new[]
            {
                new AssetType { Id = 10, OrganizationId = Org, AssetCategoryId = 1, Name = "Laptop", IsActive = true },
                new AssetType { Id = 11, OrganizationId = Org, AssetCategoryId = 1, Name = "Projector", IsActive = true },
                new AssetType { Id = 20, OrganizationId = Org, AssetCategoryId = 2, Name = "Desk", IsActive = true },
                new AssetType { Id = 30, OrganizationId = Org, AssetCategoryId = 3, Name = "Under retired", IsActive = true },
                new AssetType { Id = 90, OrganizationId = OtherOrg, AssetCategoryId = 9, Name = "Laptop other school", IsActive = true }
            };
        }

        private static AssetSubType[] SubTypes()
        {
            return new[]
            {
                new AssetSubType { Id = 100, OrganizationId = Org, AssetTypeId = 10, Name = "Dell Latitude", IsActive = true },
                new AssetSubType { Id = 101, OrganizationId = Org, AssetTypeId = 10, Name = "HP ProBook", IsActive = true },
                new AssetSubType { Id = 110, OrganizationId = Org, AssetTypeId = 11, Name = "Epson", IsActive = true },
                new AssetSubType { Id = 200, OrganizationId = Org, AssetTypeId = 20, Name = "Teacher desk", IsActive = true },
                new AssetSubType { Id = 201, OrganizationId = Org, AssetTypeId = 20, Name = "Old desk", IsActive = false },
                new AssetSubType { Id = 900, OrganizationId = OtherOrg, AssetTypeId = 90, Name = "Dell other school", IsActive = true }
            };
        }

        private static IList<ClassificationSuggestion> Suggest(string level, string q = null, int? categoryId = null, int? typeId = null, int? take = null, int? org = Org)
        {
            return ClassificationSuggestions.Build(org, Categories(), Types(), SubTypes(), level, q, categoryId, typeId, take);
        }

        private static int[] Ids(IEnumerable<ClassificationSuggestion> items)
        {
            return items.Select(x => x.Id).ToArray();
        }

        // ---- cascading suggestion endpoint logic ----

        [Test]
        public void Categories_AreActive_OrgOnly_AndSortedByName()
        {
            CollectionAssert.AreEqual(new[] { 2, 1 }, Ids(Suggest("category")));
        }

        [Test]
        public void Types_WithoutCategory_ListEveryActiveTypeOfTheOrg_WithTheirCategory()
        {
            var types = Suggest("type");
            CollectionAssert.AreEqual(new[] { 20, 10, 11 }, Ids(types));
            var laptop = types.Single(x => x.Id == 10);
            Assert.AreEqual(1, laptop.CategoryId);
            Assert.AreEqual("ICT", laptop.CategoryName);
            Assert.AreEqual(ClassificationSuggestions.LevelType, laptop.Level);
        }

        [Test]
        public void Category_LimitsTypesAndSubTypes()
        {
            CollectionAssert.AreEqual(new[] { 10, 11 }, Ids(Suggest("type", categoryId: 1)));
            CollectionAssert.AreEqual(new[] { 100, 110, 101 }, Ids(Suggest("subtype", categoryId: 1)));
            CollectionAssert.AreEqual(new[] { 200 }, Ids(Suggest("subtype", categoryId: 2)));
        }

        [Test]
        public void Type_LimitsSubTypes()
        {
            CollectionAssert.AreEqual(new[] { 100, 101 }, Ids(Suggest("subtype", typeId: 10)));
            CollectionAssert.IsEmpty(Ids(Suggest("subtype", categoryId: 2, typeId: 10)), "a type outside the chosen category matches nothing");
        }

        [Test]
        public void SubType_CarriesItsTypeAndCategory_ForAutoFill()
        {
            var dell = Suggest("subtype", "dell").Single();
            Assert.AreEqual(100, dell.Id);
            Assert.AreEqual(10, dell.TypeId);
            Assert.AreEqual("Laptop", dell.TypeName);
            Assert.AreEqual(1, dell.CategoryId);
            Assert.AreEqual("ICT", dell.CategoryName);
        }

        [Test]
        public void CompanyScoped_OtherTenantRowsNeverSuggested_AndUnknownTenantGetsNothing()
        {
            foreach (var level in new[] { "category", "type", "subtype" })
            {
                var all = Suggest(level, take: 50);
                Assert.IsFalse(all.Any(x => x.Id >= 9 && x.Id < 10 || x.Id >= 90 && x.Id < 100 || x.Id >= 900), level + " leaked another tenant");
                Assert.IsFalse(all.Any(x => (x.Name ?? "").Contains("other school")), level);
                CollectionAssert.IsEmpty(Suggest(level, org: null), level + " with no tenant");
                CollectionAssert.IsEmpty(Suggest(level, org: 0), level + " with tenant 0");
            }

            // Another tenant's parent id used as a filter matches nothing.
            CollectionAssert.IsEmpty(Suggest("type", categoryId: 9));
            CollectionAssert.IsEmpty(Suggest("subtype", typeId: 90));
            // The other tenant sees only its own rows.
            CollectionAssert.AreEqual(new[] { 9 }, Ids(Suggest("category", org: OtherOrg)));
        }

        [Test]
        public void InactiveRows_AndChildrenOfInactiveParents_AreNotSuggested()
        {
            Assert.IsFalse(Suggest("category", take: 50).Any(x => x.Id == 3));
            Assert.IsFalse(Suggest("type", take: 50).Any(x => x.Id == 30));
            Assert.IsFalse(Suggest("subtype", take: 50).Any(x => x.Id == 201));
        }

        [Test]
        public void Search_IsCaseInsensitiveContains_StartsWithFirst()
        {
            CollectionAssert.AreEqual(new[] { 100 }, Ids(Suggest("subtype", "LATI")));
            // "desk": "Teacher desk" contains it; nothing starts with it among active sub-types.
            CollectionAssert.AreEqual(new[] { 200 }, Ids(Suggest("subtype", "desk")));
            // "p": Projector starts with p (first), Laptop contains p.
            CollectionAssert.AreEqual(new[] { 11, 10 }, Ids(Suggest("type", "p")));
            CollectionAssert.IsEmpty(Suggest("type", "zzz"));
        }

        [Test]
        public void Take_IsClamped_AndLevelIsValidated()
        {
            Assert.AreEqual(1, Suggest("subtype", take: 1).Count);
            Assert.AreEqual(ClassificationSuggestions.DefaultTake, ClassificationSuggestions.NormalizeTake(null));
            Assert.AreEqual(1, ClassificationSuggestions.NormalizeTake(-5));
            Assert.AreEqual(ClassificationSuggestions.MaxTake, ClassificationSuggestions.NormalizeTake(5000));
            Assert.IsNull(ClassificationSuggestions.NormalizeLevel("department"));
            Assert.AreEqual("subtype", ClassificationSuggestions.NormalizeLevel("Sub-Type"));
            CollectionAssert.IsEmpty(Suggest("department"));
        }

        [Test]
        public void ClassificationSuggest_Endpoint_HasSameAccessAsThePage()
        {
            var method = typeof(AssetLabelsController).GetMethod("ClassificationSuggest");
            Assert.IsNotNull(method);
            foreach (var name in new[] { "HttpGetAttribute", "AuthorizeAttribute", "TenantAuthorizeAttribute", "PermissionAuthorizeAttribute" })
            {
                Assert.IsTrue(method.GetCustomAttributesData().Any(a => a.Constructor.DeclaringType.Name == name), "missing " + name);
            }

            var permission = method.GetCustomAttributesData().First(a => a.Constructor.DeclaringType.Name == "PermissionAuthorizeAttribute");
            Assert.AreEqual("Assets.View", permission.ConstructorArguments[0].Value);
        }

        // ---- auto-load, paging and server-side search (AssetScan/PrintCandidates) ----

        private static object Prop(object data, string name)
        {
            return data.GetType().GetProperty(name).GetValue(data, null);
        }

        private static object Candidates(Mock<IAssetService> assets, string search, int take, int page, int total = 120)
        {
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns(new AssetListPageVm { TotalCount = total });
            var controller = new AssetScanController(assets.Object, null);
            var result = controller.PrintCandidates(null, null, search, take: take, page: page);
            return result.Data;
        }

        [Test]
        public void PrintCandidates_PassesPageTakeAndTrimmedSearch_ToTheTenantScopedQuery()
        {
            var assets = new Mock<IAssetService>();
            AssetFilterVm seen = null;
            int seenPage = 0, seenSize = 0;
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback<AssetFilterVm, string, string, int, int>((f, s, d, p, n) => { seen = f; seenPage = p; seenSize = n; })
                .Returns(new AssetListPageVm { TotalCount = 120 });

            var data = new AssetScanController(assets.Object, null).PrintCandidates(null, null, "  LT-00  ", take: 25, page: 3).Data;

            Assert.AreEqual(3, seenPage);
            Assert.AreEqual(25, seenSize);
            Assert.AreEqual("LT-00", seen.Search);
            Assert.IsFalse(seen.OrganizationWide, "candidates follow the user's department scope inside the tenant");
            Assert.AreEqual(3, Prop(data, "Page"));
            Assert.AreEqual(120, Prop(data, "TotalCount"));
            Assert.AreEqual(true, Prop(data, "HasMore"), "3 x 25 = 75 < 120 means more");
        }

        [Test]
        public void PrintCandidates_HasMore_AndPageClamping()
        {
            Assert.AreEqual(true, Prop(Candidates(new Mock<IAssetService>(), null, 25, 1), "HasMore"));
            Assert.AreEqual(false, Prop(Candidates(new Mock<IAssetService>(), null, 25, 5), "HasMore"));
            Assert.AreEqual(1, Prop(Candidates(new Mock<IAssetService>(), null, 25, 0), "Page"));
            Assert.AreEqual(1, Prop(Candidates(new Mock<IAssetService>(), null, 25, -7), "Page"));
            Assert.AreEqual(PrintCandidateQuery.MaxPage, Prop(Candidates(new Mock<IAssetService>(), null, 25, int.MaxValue), "Page"));
            Assert.AreEqual(1, PrintCandidateQuery.NormalizePage(null));
        }

        [Test]
        public void PrintCandidates_BlankSearch_IsNoFilter()
        {
            var assets = new Mock<IAssetService>();
            AssetFilterVm seen = null;
            assets.Setup(a => a.GetAssetListPage(It.IsAny<AssetFilterVm>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback<AssetFilterVm, string, string, int, int>((f, s, d, p, n) => seen = f)
                .Returns(new AssetListPageVm());
            new AssetScanController(assets.Object, null).PrintCandidates(null, null, "   ");
            Assert.IsNull(seen.Search);
        }

        // ---- removed Code type picker ----

        [Test]
        public void DefaultCodeType_IsQr_HardCoded_NotASetting()
        {
            Assert.AreEqual("Qr", LabelPrintSupport.BulkPrintDefaultCodeType);
            Assert.AreEqual(LabelPrinterSettingsHelper.CodeTypeQr, LabelPrintSupport.BulkPrintDefaultCodeType);
            Assert.AreEqual(LabelPrintSupport.BulkPrintDefaultCodeType, ZplLabelBuilder.ResolveCodeType(null));
            Assert.AreEqual("Qr", LabelPrintSupport.NormalizeCodeType(null));
            Assert.AreEqual("Qr", LabelPrintSupport.NormalizeCodeType("  "));
            Assert.AreEqual("Qr", LabelPrintSupport.NormalizeCodeType("junk"));
            Assert.AreEqual("Barcode", LabelPrintSupport.NormalizeCodeType("barcode"), "an explicit Barcode (other pages) is kept");
            // No setting key exists for the code type.
            Assert.IsFalse(typeof(LabelPrinterSettingsHelper).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.Name.EndsWith("Key")).Any(f => ((string)f.GetValue(null)).IndexOf("Code", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        [Test]
        public void BulkPrintPanel_HasNoCodeTypePicker_NoLoadButton_AndCarriesTheDefault()
        {
            var panel = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml"));
            StringAssert.DoesNotContain("data-am-scan-batch-code-type", panel);
            StringAssert.DoesNotContain("amScanBatchCodeType", panel);
            StringAssert.DoesNotContain("data-am-scan-batch-load", panel);
            StringAssert.DoesNotContain("Load assets", panel);
            StringAssert.Contains("data-am-scan-batch-default-code-type", panel);
            StringAssert.Contains("LabelPrintSupport.BulkPrintDefaultCodeType", panel);
            StringAssert.Contains("data-am-scan-batch-category-text", panel);
            StringAssert.Contains("data-am-scan-batch-type-text", panel);
            StringAssert.Contains("data-am-scan-batch-subtype-text", panel);
            StringAssert.Contains("data-am-scan-batch-check-printer", panel);

            var js = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Scripts", "app", "asset-scan-batch-print.js"));
            StringAssert.DoesNotContain("data-am-scan-batch-code-type", js);
            StringAssert.DoesNotContain("data-am-scan-batch-load", js);
            StringAssert.Contains("config.defaultCodeType", js);
            StringAssert.Contains("SEARCH_DEBOUNCE_MS = 300", js);
            StringAssert.Contains("seq !== candidateSeq", js, "stale responses are ignored");
        }

        // ---- Check printer: status query only ----

        private static string WithoutComments(string js)
        {
            js = Regex.Replace(js, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return string.Join("\n", js.Split('\n').Where(l => !l.TrimStart().StartsWith("//")));
        }

        [Test]
        public void CheckPrinter_Code_OnlyListsDevices_NeverSendsZplCommandsOrJobs()
        {
            var code = WithoutComments(File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Scripts", "app", "label-printer-check.js")));
            StringAssert.Contains("getLocalDevices", code);
            foreach (var forbidden in new[] { ".send(", "sendUrl", "sendThenRead", ".read(", "~HS", "~HQ", "^XA", "^XZ", "/write", "fetch(", "XMLHttpRequest", "RecordPrint", "CreateBatch", "LabelZpl", "printZpl", "printToZebra" })
            {
                StringAssert.DoesNotContain(forbidden, code, "Check printer must not use " + forbidden);
            }

            // The bulk page's check handler only calls the checker (no ZPL fetch or print in that function).
            var bulk = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Scripts", "app", "asset-scan-batch-print.js"));
            var start = bulk.IndexOf("function checkPrinter()", StringComparison.Ordinal);
            Assert.Greater(start, 0);
            var end = bulk.IndexOf("function setProgress(", start, StringComparison.Ordinal);
            var body = bulk.Substring(start, end - start);
            StringAssert.Contains("AmLabelPrinterCheck.check", body);
            foreach (var forbidden in new[] { "printZplDirectly", "fetchZpl", "buildZplUrl", "ensurePrintBatch", "recordPrinted", ".send(" })
            {
                StringAssert.DoesNotContain(forbidden, body, "checkPrinter must not use " + forbidden);
            }
        }

        [Test]
        public void JsTests_CascadeAndCheckPrinter_WithFakeBrowserPrint_SendNothing()
        {
            var script = RepoFile("tests", "js", "label-print-typeahead.test.js");
            var info = new ProcessStartInfo("node", "\"" + script + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Win32Exception)
            {
                Assert.Ignore("node is not installed; run tests/js/label-print-typeahead.test.js by hand.");
                return;
            }

            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            if (!process.WaitForExit(60000))
            {
                process.Kill();
                Assert.Fail("node tests timed out");
            }

            Console.WriteLine(output);
            Assert.AreEqual(0, process.ExitCode, output);
            StringAssert.Contains("failed=0", output);
        }

        // ---- Asset register: no Load/Apply button, 300 ms live search ----

        [Test]
        public void AssetRegister_HasNoApplyButton_AndUses300msLiveFilter()
        {
            var view = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml"));
            StringAssert.Contains("data-live-filter-form", view);
            StringAssert.Contains("data-live-filter-debounce=\"300\"", view);
            StringAssert.DoesNotContain("data-live-filter-apply", view);
            var withoutNoscript = Regex.Replace(view, "<noscript>.*?</noscript>", string.Empty, RegexOptions.Singleline);
            StringAssert.DoesNotContain(">Apply</button>", withoutNoscript);
            // Room filter, view, status, section and page size stay in the same GET form (URL state).
            foreach (var name in new[] { "name=\"FilterRoomId\"", "name=\"view\"", "\"Status\"", "\"Section\"", "name=\"pageSize\"", "name=\"Search\"" })
            {
                StringAssert.Contains(name, view);
            }

            var live = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Scripts", "app", "live-filter.js"));
            StringAssert.Contains("data-live-filter-debounce", live);
            StringAssert.Contains("seq !== requestSeq", live, "stale responses are ignored");
            StringAssert.Contains("replaceState", live, "URL keeps the filter state");
        }

        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, Path.Combine(parts));
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            Assert.Inconclusive("Repo file not found: " + Path.Combine(parts));
            return null;
        }
    }
}
