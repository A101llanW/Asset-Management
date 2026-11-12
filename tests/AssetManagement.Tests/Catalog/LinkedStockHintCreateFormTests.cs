using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Catalog
{
    /// <summary>
    /// Migration 114 (Allan 2026-11-09): the read-only linked-item hint is shown on the requisition create form too,
    /// with the same rule as the details page, and never offers a transfer.
    /// </summary>
    [TestFixture]
    public class LinkedStockHintCreateFormTests
    {
        private static Func<int, IEnumerable<string>> Source(Dictionary<int, string[]> hints, List<int> calls)
        {
            return id =>
            {
                calls.Add(id);
                string[] found;
                return hints.TryGetValue(id, out found) ? found : new string[0];
            };
        }

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "src", "AssetManagement.Web")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive("Repository root not found.");
            return null;
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { RepositoryRoot() }.Concat(parts).ToArray())).Replace("\r\n", "\n");
        }

        [Test]
        public void ForLines_SingleLine_HasNoPrefix()
        {
            var calls = new List<int>();
            var hints = LinkedStockHintRules.ForLines(
                new List<KeyValuePair<int?, string>> { new KeyValuePair<int?, string>(2800, "Teacher table") },
                Source(new Dictionary<int, string[]> { { 2800, new[] { "5 available as linked item Teachers table in KG" } } }, calls));

            CollectionAssert.AreEqual(new[] { "5 available as linked item Teachers table in KG" }, hints);
        }

        [Test]
        public void ForLines_MultipleLines_PrefixesLabelAndAsksEachSubTypeOnce()
        {
            var calls = new List<int>();
            var hints = LinkedStockHintRules.ForLines(
                new List<KeyValuePair<int?, string>>
                {
                    new KeyValuePair<int?, string>(2800, "Teacher table"),
                    new KeyValuePair<int?, string>(null, "Pens"),
                    new KeyValuePair<int?, string>(2800, "Teacher table again"),
                    new KeyValuePair<int?, string>(2282, "Line 4")
                },
                Source(new Dictionary<int, string[]>
                {
                    { 2800, new[] { "5 available as linked item Teachers table in KG" } },
                    { 2282, new[] { "2 available as linked item Desk in Senior school" } }
                }, calls));

            CollectionAssert.AreEqual(
                new[] { "Teacher table: 5 available as linked item Teachers table in KG", "Line 4: 2 available as linked item Desk in Senior school" },
                hints);
            CollectionAssert.AreEqual(new[] { 2800, 2282 }, calls);
        }

        [Test]
        public void ForLines_NoSource_IsEmpty()
        {
            CollectionAssert.IsEmpty(LinkedStockHintRules.ForLines(
                new List<KeyValuePair<int?, string>> { new KeyValuePair<int?, string>(2800, "x") }, null));
            CollectionAssert.IsEmpty(LinkedStockHintRules.ForLines(null, id => new[] { "x" }));
        }

        [Test]
        public void PerLine_MapsLineIndexes_SkipsBlankAndHintless_AsksOnce()
        {
            var calls = new List<int>();
            var result = LinkedStockHintRules.PerLine(
                new List<int?> { 2800, null, 2279, 2800, 0 },
                Source(new Dictionary<int, string[]> { { 2800, new[] { "5 available as linked item Teachers table in KG", " " } } }, calls));

            CollectionAssert.AreEquivalent(new[] { 0, 3 }, result.Keys);
            CollectionAssert.AreEqual(new[] { "5 available as linked item Teachers table in KG" }, result[0]);
            CollectionAssert.AreEqual(result[0], result[3]);
            CollectionAssert.AreEqual(new[] { 2800, 2279 }, calls);
        }

        [Test]
        public void PerLine_NoSource_IsEmpty()
        {
            CollectionAssert.IsEmpty(LinkedStockHintRules.PerLine(new List<int?> { 2800 }, null));
        }

        [Test]
        public void Controller_CreateForm_GetsHintsAndReadOnlyEndpoint()
        {
            var controller = Read("src", "AssetManagement.Web", "Controllers", "PurchaseRequestsController.cs");
            StringAssert.Contains("ViewBag.LineLinkedStockHints = BuildCreateLineLinkedStockHints(model, linkedStockSource);", controller);
            StringAssert.Contains("TenantUrlHelper.TenantRouteUrl(Url, \"LinkedStockHints\", \"PurchaseRequests\")", controller);
            StringAssert.Contains("[PermissionAuthorize(\"Purchases.Create\")]\n        public JsonResult LinkedStockHints(int? assetSubTypeId = null)", controller);
            // Details and the create form share one rule.
            StringAssert.Contains("return LinkedStockHintRules.ForLines(lines, ResolveLinkedStockHintSource());", controller);
            StringAssert.Contains("return LinkedStockHintRules.PerLine(ids, source);", controller);

            var endpoint = controller.Substring(controller.IndexOf("public JsonResult LinkedStockHints(", StringComparison.Ordinal));
            endpoint = endpoint.Substring(0, endpoint.IndexOf("\n        }", StringComparison.Ordinal));
            StringAssert.DoesNotContain("SaveChanges", endpoint);
            StringAssert.Contains("JsonRequestBehavior.AllowGet", endpoint);
        }

        [Test]
        public void CreateView_ShowsReadOnlyHint_WithoutTransferAction()
        {
            var view = Read("src", "AssetManagement.Web", "Views", "PurchaseRequests", "Create.cshtml");
            StringAssert.Contains("ViewBag.LineLinkedStockHints as IDictionary<int, IList<string>>", view);
            StringAssert.Contains("data-am-linked-stock-hint", view);
            StringAssert.Contains("~/Scripts/app/purchase-request-linked-stock.js", view);
            StringAssert.Contains("LinkedStockHintRules.InformationNote", view);

            var start = view.IndexOf("@* Migration 114 (Allan 2026-11-09): read-only, as on Details.", StringComparison.Ordinal);
            Assert.Greater(start, 0);
            var block = view.Substring(start, view.IndexOf("</div>\n                        </div>", start, StringComparison.Ordinal) - start);
            StringAssert.DoesNotContain("<button", block);
            StringAssert.DoesNotContain("<a ", block);
            StringAssert.DoesNotContain("<input", block);
        }

        [Test]
        public void Script_IsGetOnly_TextOnly_AndRegistered()
        {
            var script = Read("src", "AssetManagement.Web", "Scripts", "app", "purchase-request-linked-stock.js");
            StringAssert.Contains("method: \"GET\"", script);
            StringAssert.DoesNotContain("POST", script);
            StringAssert.DoesNotContain("innerHTML", script);
            StringAssert.Contains("textContent = hint", script);
            StringAssert.Contains("assetSubTypeId=", script);
            StringAssert.DoesNotContain("<button", script);
            StringAssert.DoesNotContain("createElement(\"button\")", script);

            var csproj = Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("<Content Include=\"Scripts\\app\\purchase-request-linked-stock.js\" />", csproj);
        }

        [Test]
        public void DetailsView_KeepsSameNote()
        {
            var details = Read("src", "AssetManagement.Web", "Views", "PurchaseRequests", "Details.cshtml");
            StringAssert.Contains(LinkedStockHintRules.InformationNote, details);
        }
    }
}
