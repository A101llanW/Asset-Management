using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Domain.Entities;
using AssetManagement.Web.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-12 15:28 EAT (Allan: "Still so messy and un-organised"): Bulk Label Print and the Asset register share one
    /// filter layout: Search (full width) / Where (Department | Room + include checkbox) / What (Category | Type | Sub-type) /
    /// More filters (collapsed, count badge, auto-open) ; Bulk Label Print adds a Print panel (template + Check printer status
    /// pill) and Queue / Print button groups. Behaviour hooks (data-am-scan-batch-*) are unchanged.
    /// </summary>
    [TestFixture]
    public class LabelPrintLayoutTests
    {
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

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(RepoFile(parts)).Replace("\r\n", "\n");
        }

        private static int At(string text, string marker)
        {
            var i = text.IndexOf(marker, StringComparison.Ordinal);
            Assert.That(i, Is.GreaterThanOrEqualTo(0), "missing: " + marker);
            return i;
        }

        private static string Between(string text, string startMarker, string endMarker)
        {
            var start = At(text, startMarker);
            var end = text.IndexOf(endMarker, start, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "missing end: " + endMarker);
            return text.Substring(start, end - start);
        }

        [Test]
        public void BulkLabelPrint_Order_Search_Where_What_MoreFilters_PrintPanel_Buttons()
        {
            var panel = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml");
            var search = At(panel, "<div class=\"am-filter-search\">");
            var where = At(panel, "data-am-filter-group=\"where\"");
            var what = At(panel, "data-am-filter-group=\"what\"");
            var more = At(panel, "<div class=\"am-more-filters\" data-am-more-filters>");
            var print = At(panel, "<div class=\"am-print-panel\" data-am-print-panel>");
            var actions = At(panel, "data-am-scan-batch-actions");
            var results = At(panel, "data-am-scan-batch-candidates");
            Assert.That(new[] { search, where, what, more, print, actions, results }, Is.Ordered);

            Assert.That(At(panel, "data-am-scan-batch-search"), Is.GreaterThan(search).And.LessThan(where), "search box on top");
            var whereBlock = panel.Substring(where, what - where);
            StringAssert.Contains("@Html.Partial(\"_DepartmentRoomPicker\"", whereBlock);
            StringAssert.Contains("ColumnClass = \"am-filter-field\"", whereBlock);
            StringAssert.Contains("data-am-scan-batch-include-sub checked", whereBlock);
            StringAssert.Contains(">Include sub-departments and rooms</label>", whereBlock);

            var whatBlock = panel.Substring(what, more - what);
            Assert.That(new[] { At(whatBlock, "data-am-scan-batch-category-text"), At(whatBlock, "data-am-scan-batch-type-text"), At(whatBlock, "data-am-scan-batch-subtype-text") }, Is.Ordered);
            Assert.AreEqual(3, Regex.Matches(whatBlock, "<div class=\"am-filter-field\">").Count, "Category | Type | Sub-type in one row of equal fields");
        }

        [Test]
        public void BulkLabelPrint_MoreFilters_ClosedByDefault_WithCountedFields()
        {
            var panel = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml");
            var more = Between(panel, "<div class=\"am-more-filters\" data-am-more-filters>", "<div class=\"am-print-panel\"");
            StringAssert.Contains("aria-expanded=\"false\"", more);
            StringAssert.Contains("am-more-filters__body d-none", more, "closed by default");
            StringAssert.Contains("data-am-more-filters-count", more);
            foreach (var hook in new[] { "data-am-scan-batch-po data-am-more-filter", "data-am-scan-batch-status data-am-more-filter", "data-am-scan-batch-sort data-am-more-filter data-am-more-default=\"created|desc\"",
                "data-am-scan-batch-date-field", "data-am-scan-batch-from data-am-more-filter data-am-more-group=\"date\"", "data-am-scan-batch-to data-am-more-filter data-am-more-group=\"date\"",
                "data-am-scan-batch-take", "data-am-more-default=\"@defaultTake\"", "data-am-scan-batch-preset=\"today\"", "data-am-scan-batch-preset=\"7\"", "data-am-scan-batch-preset=\"30\"", "data-am-scan-batch-preset=\"clear\"" })
            {
                StringAssert.Contains(hook, more);
            }

            StringAssert.Contains("var defaultTake = Model.InitialPurchaseId.HasValue ? 100 : 50;", panel, "Max default matches the server value, so it only counts when changed");
            var page = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "BulkPrint.cshtml");
            Assert.Less(page.IndexOf("filter-layout.js", StringComparison.Ordinal), page.IndexOf("asset-scan-batch-print.js", StringComparison.Ordinal));
        }

        [Test]
        public void BulkLabelPrint_PrintPanel_HasTemplateAndCheckPrinterPill_AndOnlyPrintButtonsArePrimary()
        {
            var panel = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml");
            var print = Between(panel, "<div class=\"am-print-panel\" data-am-print-panel>", "<div class=\"am-action-bar\"");
            StringAssert.Contains("data-am-scan-batch-template", print);
            StringAssert.Contains("data-am-scan-batch-check-printer", print);
            StringAssert.Contains("data-am-scan-batch-printer-check-result", print);
            StringAssert.Contains("am-printer-pill am-printer-pill--muted", print);

            var actions = Between(panel, "<div class=\"am-action-bar\" data-am-scan-batch-actions>", "<div class=\"am-scan-batch-progress");
            var queue = Between(actions, "data-am-action-group=\"queue\"", "data-am-action-group=\"print\"");
            var printGroup = actions.Substring(At(actions, "data-am-action-group=\"print\""));
            foreach (var hook in new[] { "data-am-scan-batch-select-all", "data-am-scan-batch-add-all", "data-am-scan-batch-add-selected", "data-am-scan-batch-clear disabled", "data-am-scan-batch-clear-count" })
            {
                StringAssert.Contains(hook, queue);
            }

            StringAssert.DoesNotContain("btn-primary", queue);
            StringAssert.DoesNotContain("btn-success", actions);
            StringAssert.Contains("btn btn-sm btn-primary\" data-am-scan-batch-print-selected-qr", printGroup);
            StringAssert.Contains("btn btn-sm btn-primary\" data-am-scan-batch-run-print", printGroup);
            Assert.AreEqual(2, Regex.Matches(actions, "btn-primary").Count, "only the two print buttons are primary");
            Assert.AreEqual(1, Regex.Matches(panel, "data-am-scan-batch-check-printer").Count);
        }

        [Test]
        public void CheckPrinter_StillStatusOnly_AndRendersAPill()
        {
            var js = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-scan-batch-print.js");
            StringAssert.Contains("AmLabelPrinterCheck.renderPill(node, result, busy)", js);
            StringAssert.Contains("[data-am-scan-batch-clear-count]", js);
            var check = Read("src", "AssetManagement.Web", "Scripts", "app", "label-printer-check.js");
            var code = Regex.Replace(check, @"^\s*//.*$", string.Empty, RegexOptions.Multiline);
            foreach (var forbidden in new[] { ".send(", ".sendUrl(", ".sendThenRead(", ".read(", "~HS", "~HQES", "innerHTML" })
            {
                StringAssert.DoesNotContain(forbidden, code);
            }

            StringAssert.Contains("getLocalDevices", check);
            StringAssert.Contains("tone: \"ok\", text: \"Connected\"", check);
            StringAssert.Contains("tone: \"bad\", text: \"Not found\"", check);
            StringAssert.Contains("tone: \"warn\", text: \"Offline\"", check);
        }

        [Test]
        public void AssetRegister_UsesTheSameStructure_WithClassificationBoxes()
        {
            var view = Read("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");
            var form = Between(view, "id=\"amAssetListFilterForm\"", "</form>");
            var search = At(form, "<div class=\"am-filter-search\">");
            var where = At(form, "data-am-filter-group=\"where\"");
            var what = At(form, "data-am-filter-group=\"what\"");
            var more = At(form, "<div class=\"am-more-filters\" data-am-more-filters>");
            var bar = At(form, "am-action-bar am-action-bar--register");
            Assert.That(new[] { search, where, what, more, bar }, Is.Ordered);

            StringAssert.Contains("data-am-asset-include-sub", form);
            foreach (var name in new[] { "CategoryId", "AssetTypeId", "AssetSubTypeId" })
            {
                StringAssert.Contains("<input type=\"hidden\" name=\"" + name + "\"", form);
            }

            StringAssert.Contains("name=\"CategoryId\" id=\"amAssetFilterCategoryId\" data-live-filter-watch", form);
            var moreBlock = form.Substring(more, bar - more);
            foreach (var hook in new[] { "amAssetFilterSection", "name=\"PurchaseRecordId\"", "name=\"UnassignedOnly\"", "name=\"MissingSubTypeOnly\"", "data_am_more_filter", "data-am-more-filter" })
            {
                StringAssert.Contains(hook, moreBlock);
            }

            StringAssert.Contains("am-more-filters__body d-none", moreBlock);
            StringAssert.Contains("name=\"view\"", form.Substring(bar));
            StringAssert.Contains("name=\"pageSize\"", form.Substring(bar));
            foreach (var script in new[] { "classification-cascade.js", "asset-class-filter.js", "filter-layout.js" })
            {
                StringAssert.Contains("~/Scripts/app/" + script, view);
            }

            var controller = Read("src", "AssetManagement.Web", "Controllers", "AssetsController.cs");
            StringAssert.Contains("ViewBag.ClassificationSuggestUrl = TenantUrlHelper.TenantRouteUrl(Url, \"ClassificationSuggest\", \"AssetLabels\");", controller);
            StringAssert.Contains("ClassificationSuggestions.ResolveSelection(", controller);

            var classJs = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-class-filter.js");
            StringAssert.Contains("dispatchEvent(new Event(\"change\", { bubbles: true }))", classJs);
            StringAssert.Contains("amAssetFilterAssetSubTypeId", classJs);
            var deptJs = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-dept-room-filter.js");
            StringAssert.Contains("amAssetFilterIncludeSub", deptJs);
            StringAssert.Contains("includeBox && !includeBox.checked ? \"false\" : \"true\"", deptJs);

            var csproj = Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("<Content Include=\"Scripts\\app\\filter-layout.js\" />", csproj);
            StringAssert.Contains("<Content Include=\"Scripts\\app\\asset-class-filter.js\" />", csproj);
        }

        [Test]
        public void Layout_IsResponsive()
        {
            var css = Read("src", "AssetManagement.Web", "Content", "css", "site.css");
            var block = css.Substring(At(css, "shared filter layout for Bulk Label Print and the"));
            StringAssert.Contains("grid-template-columns: repeat(3, minmax(0, 1fr));", block);
            StringAssert.Contains("@media (max-width: 991.98px)", block);
            StringAssert.Contains("@media (max-width: 575.98px)", block);
            StringAssert.Contains(".am-printer-pill--ok", block);
            StringAssert.Contains(".am-printer-pill--bad", block);
            StringAssert.Contains(".am-printer-pill--warn", block);
        }

        private static AssetCategory Cat(int id, int org, string name, bool active = true)
        {
            return new AssetCategory { Id = id, OrganizationId = org, Name = name, IsActive = active };
        }

        [Test]
        public void ResolveSelection_NamesOnlyFromTheCurrentCompany()
        {
            var cats = new[] { Cat(1, 13, "Furniture"), Cat(2, 21, "Other org"), Cat(3, 13, "Old", false) };
            var types = new[] { new AssetType { Id = 10, OrganizationId = 13, AssetCategoryId = 1, Name = "Chair", IsActive = true } };
            var subs = new[] { new AssetSubType { Id = 100, OrganizationId = 13, AssetTypeId = 10, Name = "Foldable chair", IsActive = true } };

            var picked = ClassificationSuggestions.ResolveSelection(13, cats, types, subs, 1, 10, 100);
            Assert.AreEqual("Furniture", picked.CategoryName);
            Assert.AreEqual("Chair", picked.AssetTypeName);
            Assert.AreEqual(1, picked.TypeCategoryId);
            Assert.AreEqual("Foldable chair", picked.AssetSubTypeName);
            Assert.AreEqual(10, picked.SubTypeTypeId);

            var foreign = ClassificationSuggestions.ResolveSelection(13, cats, types, subs, 2, null, null);
            Assert.IsNull(foreign.CategoryId);
            Assert.IsNull(foreign.CategoryName, "another company's category name is never shown");
            Assert.IsNull(ClassificationSuggestions.ResolveSelection(13, cats, types, subs, 3, null, null).CategoryName, "inactive rows are not offered");
            Assert.IsNull(ClassificationSuggestions.ResolveSelection(null, cats, types, subs, 1, null, null).CategoryName, "unknown company: nothing");
            Assert.IsNull(ClassificationSuggestions.ResolveSelection(13, cats, types, subs, null, null, null).CategoryName);
        }

        [Test]
        public void JsTests_FilterLayout()
        {
            var script = RepoFile("tests", "js", "filter-layout.test.js");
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
                Assert.Ignore("node is not installed; run tests/js/filter-layout.test.js by hand.");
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
    }
}
