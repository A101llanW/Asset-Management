using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Web.Controllers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// Asset tag search ignores hyphens (Allan, 2026-11-12 14:10 EAT) and every asset search box is live as you type
    /// (14:12 EAT). "ACADEMEXAMINAT154" and "EXAMINAT15" find ACADEM-EXAMINAT-154; a typed hyphen still works.
    /// </summary>
    [TestFixture]
    public class AssetTagSearchTests
    {
        private const string Tag = "ACADEM-EXAMINAT-154";

        [TestCase("ACADEMEXAMINAT154", true)]
        [TestCase("academexaminat154", true)]
        [TestCase("EXAMINAT15", true)]
        [TestCase("MEXAM", true)]
        [TestCase("ACADEM-EXAMINAT-154", true)]
        [TestCase("ACADEM-EXAMINAT", true)]
        [TestCase("EXAMINAT-15", true)]
        [TestCase("AC", true)]
        [TestCase("EX", false)]
        [TestCase("EXAMINAT155", false)]
        [TestCase("", false)]
        [TestCase("---", false)]
        public void Matches_IgnoresHyphens_PartialsFromThreeCharacters(string term, bool expected)
        {
            Assert.AreEqual(expected, AssetTagSearch.Matches(Tag, term));
        }

        [Test]
        public void CompactPattern_ContainsFromThreeCharacters_PrefixBelow_WildcardsEscaped()
        {
            Assert.AreEqual("%ACADEMEXAMINAT154%", AssetTagSearch.BuildCompactPattern(" ACADEM-EXAMINAT-154 "));
            Assert.AreEqual("%EXAMINAT15%", AssetTagSearch.BuildCompactPattern("EXAMINAT15"));
            Assert.AreEqual("AC%", AssetTagSearch.BuildCompactPattern("AC"));
            Assert.AreEqual("%A[_]B[%]C[[]%", AssetTagSearch.BuildCompactPattern("A_B%C["));
            Assert.IsNull(AssetTagSearch.BuildCompactPattern("  - "));
            Assert.IsNull(AssetTagSearch.BuildCompactPattern(null));
            Assert.AreEqual(AssetTagSearch.MaxTermLength + 2, AssetTagSearch.BuildCompactPattern(new string('A', 500)).Length);
            Assert.AreEqual("REPLACE(a.[AssetTag], N'-', N'') LIKE @SearchTagCompact", AssetTagSearch.SqlPredicate("a.[AssetTag]"));
        }

        [Test]
        public void Register_And_BulkLabelPrint_Sql_MatchesTagsWithoutHyphens_InTheTenant()
        {
            // AssetQueryService.BuildWhereClause is shared by the Asset Register (flat, grouped, members, totals),
            // Bulk Label Print (PrintCandidates), custody lists, sub-type details and both asset picker modals.
            var filter = new AssetFilterVm { Search = "ACADEMEXAMINAT154" };
            var where = AssetQueryService.BuildWhereClause(filter);
            StringAssert.Contains("a.[AssetTag] LIKE @SearchPrefix", where, "a typed hyphen still matches as before");
            StringAssert.Contains("REPLACE(a.[AssetTag], N'-', N'') LIKE @SearchTagCompact", where);
            StringAssert.Contains("REPLACE(al.[AliasTag], N'-', N'') LIKE @SearchTagCompact", where, "old tags kept as aliases too");
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", where, "company scoping kept");
            StringAssert.DoesNotContain("ACADEM", where, "the term is a parameter, never inlined");

            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, filter);
                Assert.AreEqual("%ACADEMEXAMINAT154%", command.Parameters["@SearchTagCompact"].Value);
                Assert.AreEqual("ACADEMEXAMINAT154%", command.Parameters["@SearchPrefix"].Value);
            }

            using (var command = new SqlCommand())
            {
                AssetQueryService.AddFilterParameters(command, new AssetFilterVm());
                Assert.AreEqual(DBNull.Value, command.Parameters["@SearchTagCompact"].Value);
                StringAssert.DoesNotContain("SearchTagCompact", AssetQueryService.BuildWhereClause(new AssetFilterVm()));
            }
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

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(RepoFile(parts)).Replace("\r\n", "\n");
        }

        [Test]
        public void OtherAssetSearches_UseTheHyphenFreeTagMatch()
        {
            var header = Read("src", "AssetManagement.Infrastructure", "Queries", "SearchQueryService.cs");
            StringAssert.Contains("AssetTagSearch.SqlPredicate(\"a.[AssetTag]\")", header);
            StringAssert.Contains("AssetTagSearch.ParameterName, AssetTagSearch.BuildCompactPattern(query)", header);

            var movements = Read("src", "AssetManagement.Infrastructure", "Queries", "AssetMovementQueryRepository.cs");
            StringAssert.Contains("REPLACE(sa.[AssetTag], N'-', N'') LIKE @SearchTagCompact", movements);
            StringAssert.Contains("AssetTagSearch.BuildCompactPattern(filter.AssetSearch)", movements);

            var operations = Read("src", "AssetManagement.Infrastructure", "Queries", "OperationsQueryRepository.cs");
            StringAssert.Contains("AssetTagSearch.SqlPredicate(\"r.[RequestedAssetTag]\")", operations);
            StringAssert.Contains("AssetTagSearch.SqlPredicate(\"a.[AssetTag]\")", operations);
            Assert.AreEqual(2, operations.Split(new[] { "AssetTagSearch.ParameterName" }, StringSplitOptions.None).Length - 1);

            foreach (var service in new[] { "ClaimService.cs", "IncidentService.cs", "MaintenanceService.cs" })
            {
                StringAssert.Contains("AssetTagSearch.Matches(assets[x.AssetId].AssetTag, term)",
                    Read("src", "AssetManagement.Application", "Services", service), service);
            }
        }

        [Test]
        public void SubmitOnlyAssetSearchBoxes_AreNowLive()
        {
            foreach (var view in new[]
            {
                new[] { "Assets", "CustodyList.cshtml", "#amCustodyLiveResults" },
                new[] { "Assignments", "List.cshtml", "#amAssignmentsLiveResults" },
                new[] { "AssetSubTypes", "Details.cshtml", "#amSubTypeAssetsLiveResults" }
            })
            {
                var html = Read("src", "AssetManagement.Web", "Views", view[0], view[1]);
                StringAssert.Contains("data-live-filter-form data-live-filter-debounce=\"300\" data-live-results=\"" + view[2] + "\"", html, view[1]);
                StringAssert.Contains("id=\"" + view[2].Substring(1) + "\" data-live-results", html, view[1]);
                StringAssert.Contains("data-live-filter-apply", html, view[1] + ": the button hides once live search runs");
            }

            StringAssert.DoesNotContain("data-am-table-filter", Read("src", "AssetManagement.Web", "Views", "Assets", "CustodyList.cshtml"),
                "the page-only row filter would hide server matches typed without hyphens");

            foreach (var js in new[] { "purchase-request-create.js", "supplier-create.js" })
            {
                var src = Read("src", "AssetManagement.Web", "Scripts", "app", js);
                StringAssert.Contains("liveInput.addEventListener(\"input\"", src, js);
                StringAssert.Contains("}, 300);", src, js);
                StringAssert.Contains("if (seq !== liveSeq)", src, js + ": stale responses dropped");
            }

            StringAssert.Contains("data-am-asset-suggest=", Read("src", "AssetManagement.Web", "Views", "Shared", "_GlobalSearch.cshtml"));
            var layout = Read("src", "AssetManagement.Web", "Views", "Shared", "_Layout.cshtml");
            StringAssert.Contains("data-am-asset-suggest=", layout);
            StringAssert.Contains("asset-search-suggest.js", layout);
            StringAssert.Contains("data-am-asset-suggest=\"@lookupSuggestUrl\"", Read("src", "AssetManagement.Web", "Views", "AssetScan", "Lookup.cshtml"));
            StringAssert.Contains("<Content Include=\"Scripts\\app\\asset-search-suggest.js\" />", Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj"));
        }

        [Test]
        public void LiveResults_AreVisibleAfterASwap()
        {
            // The register / custody / assignments results cards use .am-fade-content (opacity 0 until am-animations'
            // scroll observer marks them); nodes swapped in by live-filter.js were never observed and stayed invisible.
            var src = Read("src", "AssetManagement.Web", "Scripts", "app", "live-filter.js");
            var swap = src.IndexOf("results.innerHTML = next.innerHTML;", StringComparison.Ordinal);
            var reveal = src.IndexOf("results.querySelectorAll(\".am-fade-content\")", StringComparison.Ordinal);
            Assert.That(swap, Is.GreaterThan(0));
            Assert.That(reveal, Is.GreaterThan(swap), "fade cards revealed after the swap");
            StringAssert.Contains("el.classList.add(\"is-visible\")", src);
        }

        private static object Prop(object data, string name)
        {
            return data.GetType().GetProperty(name).GetValue(data, null);
        }

        [Test]
        public void Suggest_ShortTerm_DoesNotSearch_LongTerm_ReturnsScopedHits()
        {
            var search = new Mock<ISearchService>(MockBehavior.Strict);
            var controller = new SearchController(search.Object);
            Assert.AreEqual(0, Prop(controller.Suggest("a").Data, "total"));

            search.Setup(s => s.Search("ACADEMEXAMINAT154", SearchController.SuggestTake)).Returns(new GlobalSearchResultVm
            {
                Query = "ACADEMEXAMINAT154",
                TotalCount = 1,
                Assets = new List<GlobalSearchHitVm> { new GlobalSearchHitVm { AssetId = 7, AssetTag = Tag, AssetName = "Chair", DepartmentName = "Grade 7" } }
            });
            var data = controller.Suggest(" ACADEMEXAMINAT154 ").Data;
            Assert.AreEqual(1, Prop(data, "total"));
            var items = ((System.Collections.IEnumerable)Prop(data, "items")).Cast<object>().ToList();
            Assert.AreEqual(Tag, Prop(items[0], "tag"));
            Assert.AreEqual("Year 7", Prop(items[0], "department"));
            Assert.AreEqual(JsonRequestBehavior.AllowGet, controller.Suggest("a").JsonRequestBehavior);
        }

        [Test]
        public void JsTests_AssetSearchSuggest()
        {
            var script = RepoFile("tests", "js", "asset-search-suggest.test.js");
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
                Assert.Ignore("node is not installed; run tests/js/asset-search-suggest.test.js by hand.");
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
