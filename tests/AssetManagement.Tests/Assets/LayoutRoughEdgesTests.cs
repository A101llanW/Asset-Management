using System;
using System.Collections.Generic;
using System.IO;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Enums;
using AssetManagement.Web.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-12 16:11 EAT (Allan): rough edges after the filter layout: compact rows (results above the fold at 1440x900),
    /// "No assets match these filters" + Clear filters vs "No assets yet", and the header search text visible while typing.
    /// </summary>
    [TestFixture]
    public class LayoutRoughEdgesTests
    {
        private static string Read(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, Path.Combine(parts));
                if (File.Exists(candidate))
                {
                    return File.ReadAllText(candidate).Replace("\r\n", "\n");
                }

                dir = dir.Parent;
            }

            Assert.Inconclusive("Repo file not found: " + Path.Combine(parts));
            return null;
        }

        [Test]
        public void EmptyState_NoFilters_MeansNoAssetsYet()
        {
            Assert.IsFalse(AssetListEmptyState.HasActiveFilter(null, null));
            Assert.IsFalse(AssetListEmptyState.HasActiveFilter(new AssetFilterVm(), "  "));
            var scopedOnly = new AssetFilterVm { DepartmentIds = new List<int> { 4, 5 }, CategoryIds = new List<int> { 9 }, OrganizationWide = true, ListViewMode = "grouped", GroupBy = "product", IncludeSubUnits = true };
            Assert.IsFalse(AssetListEmptyState.HasActiveFilter(scopedOnly, null), "server scope lists, view and grouping are not user filters");
        }

        [Test]
        public void EmptyState_AnyUserFilter_MeansNoMatch()
        {
            Assert.IsTrue(AssetListEmptyState.HasActiveFilter(null, "ENTART023"));
            var cases = new[]
            {
                new AssetFilterVm { Search = "chair" },
                new AssetFilterVm { DepartmentId = 3 },
                new AssetFilterVm { FilterRoomId = 7 },
                new AssetFilterVm { CategoryId = 147 },
                new AssetFilterVm { AssetTypeId = 1 },
                new AssetFilterVm { AssetSubTypeId = 1 },
                new AssetFilterVm { PurchaseRecordId = 2 },
                new AssetFilterVm { Status = AssetStatus.InStore },
                new AssetFilterVm { Section = DepartmentSection.Prep },
                new AssetFilterVm { UnassignedOnly = true },
                new AssetFilterVm { MissingSubTypeOnly = true },
                new AssetFilterVm { CustodianUserId = "u1" },
                new AssetFilterVm { CreatedFromUtc = new DateTime(2026, 1, 1) },
                new AssetFilterVm { AssignedToUtcExclusive = new DateTime(2026, 1, 1) }
            };
            foreach (var f in cases)
            {
                Assert.IsTrue(AssetListEmptyState.HasActiveFilter(f, null));
            }

            Assert.AreEqual("No assets match these filters", AssetListEmptyState.NoMatchTitle);
            Assert.AreEqual("No assets yet", AssetListEmptyState.NoAssetsTitle);
        }

        [Test]
        public void Register_EmptyState_UsesTheHelper_AndClearFiltersResets()
        {
            var view = Read("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");
            StringAssert.Contains("AssetListEmptyState.HasActiveFilter(listFilter, Model.Search)", view);
            StringAssert.Contains("href=\"@Url.Action(\"Index\", new { view = listViewMode })\" data-am-clear-filters>Clear filters</a>", view);
            StringAssert.DoesNotContain("string.IsNullOrWhiteSpace(Model.Search) ? \"No assets yet\"", view, "the old search-only check is gone");
            var csproj = Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("<Compile Include=\"Helpers\\AssetListEmptyState.cs\" />", csproj);
        }

        [Test]
        public void BulkLabelPrint_EmptyState_MatchesTheRegister()
        {
            var js = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-scan-batch-print.js");
            StringAssert.Contains("function hasActiveCandidateFilter()", js);
            StringAssert.Contains("No assets match these filters", js);
            StringAssert.Contains("data-am-scan-batch-clear-filters href=\"' + escapeAttr(window.location.pathname) + '\">Clear filters</a>", js);
            StringAssert.Contains("data-am-scan-batch-empty=\"none\"><p class=\"fw-semibold mb-1\">No assets yet</p>", js);
            StringAssert.DoesNotContain("No assets matched these filters.", js);
        }

        [Test]
        public void FilterArea_IsCompact()
        {
            var css = Read("src", "AssetManagement.Web", "Content", "css", "site.css");
            var block = css.Substring(css.IndexOf("compact filter rows so the results start above the fold", StringComparison.Ordinal));
            StringAssert.Contains("height: 2rem;", block);
            StringAssert.Contains(".am-filter-field--check", block);
            StringAssert.Contains(".am-filter-footer", block);
            StringAssert.Contains("@media (max-width: 575.98px)", block);
            var panel = Read("src", "AssetManagement.Web", "Views", "AssetLabels", "_BulkPrintPanel.cshtml");
            StringAssert.Contains("<div class=\"am-filter-field am-filter-field--check\">", panel);
            var view = Read("src", "AssetManagement.Web", "Views", "Assets", "Index.cshtml");
            StringAssert.Contains("<div class=\"am-filter-field am-filter-field--check\">", view);
            Assert.Less(view.IndexOf("<div class=\"am-filter-footer\">", StringComparison.Ordinal), view.IndexOf("am-action-bar am-action-bar--register", StringComparison.Ordinal));
        }

        [Test]
        public void HeaderSearch_StaysReadableOnFocus()
        {
            var css = Read("src", "AssetManagement.Web", "Content", "css", "site.css");
            var fix = css.IndexOf("header search text was invisible while typing", StringComparison.Ordinal);
            Assert.Greater(fix, css.LastIndexOf(".form-control:focus, .form-select:focus {", StringComparison.Ordinal), "the fix must come after the global focus rule");
            var block = css.Substring(fix);
            StringAssert.Contains(".am-global-search .form-control:focus,", block);
            StringAssert.Contains("color: #fff;", block);
            StringAssert.Contains("-webkit-text-fill-color: #fff;", block);
            StringAssert.Contains("background-color: rgba(255, 255, 255, 0.2);", block);
        }
    }
}
