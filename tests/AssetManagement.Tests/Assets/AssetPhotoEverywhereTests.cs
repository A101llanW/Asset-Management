using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetManagement.Application.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// Asset photo everywhere (2026-12-14): every screen that lists an asset shows the same thumbnail and hover slideshow
    /// (Html.AssetPhotoThumb / Scripts/app/asset-photo.js), reports show it in the on-screen preview only.
    /// File rules and HTML rules: nothing here touches a database, and no new photo query exists (the photo endpoints stay company-scoped).
    /// </summary>
    [TestFixture]
    public class AssetPhotoEverywhereTests
    {
        private static readonly string[] Headers = { "Tag", "Name", "Status" };

        private static IList<IList<string>> Rows(int count)
        {
            var rows = new List<IList<string>>();
            for (var i = 1; i <= count; i++)
            {
                rows.Add(new[] { "T-" + i, "Desk " + i + " <b>", "InStore" });
            }

            return rows;
        }

        private static string Fragment(IList<IList<string>> rows, IList<int?> ids)
        {
            return ReportHtmlBuilder.BuildReportFragment("Report", "Sub", "#0d6efd", "tester", "AM-X", "period", "filters",
                new List<ReportStatCard>(), Headers, rows, "note", null, ids);
        }

        [Test]
        public void Report_WithAssetIds_GetsAPhotoColumn_ThatThePdfCanDrop()
        {
            var html = Fragment(Rows(2), new int?[] { 11, 12 });
            StringAssert.Contains("<th class=\"report-photo-col am-photo-col\" scope=\"col\">Photo</th>", html);
            StringAssert.Contains("data-am-asset-photo=\"11\"", html);
            StringAssert.Contains("data-am-asset-photo=\"12\"", html);
            StringAssert.Contains("data-am-asset-name=\"Desk 1 &lt;b&gt;\"", html, "the asset name is encoded");
            Assert.AreEqual(3, html.Split(new[] { "report-photo-col am-photo-col" }, StringSplitOptions.None).Length - 1, "header + 2 cells");
        }

        [Test]
        public void Report_RowWithoutAnAsset_GetsAnEmptyPhotoCell()
        {
            var html = Fragment(Rows(2), new int?[] { 11, null });
            StringAssert.Contains("data-am-asset-photo=\"11\"", html);
            Assert.AreEqual(1, html.Split(new[] { "data-am-asset-photo=" }, StringSplitOptions.None).Length - 1);
            StringAssert.Contains("<td class=\"report-photo-col am-photo-col\"></td>", html);
        }

        [Test]
        public void Report_WithoutAssetIds_IsUnchanged()
        {
            var plain = Fragment(Rows(2), null);
            StringAssert.DoesNotContain("report-photo-col am-photo-col", plain);
            StringAssert.DoesNotContain("data-am-asset-photo", plain);
            Assert.AreEqual(plain, Fragment(Rows(2), new int?[] { null, null }), "no asset anywhere = no column");
            Assert.AreEqual(plain, Fragment(Rows(2), new int?[] { 5 }), "ids that do not line up with the rows are ignored");
        }

        [Test]
        public void Report_EmptyRows_KeepTheMessageCellFullWidth()
        {
            var html = Fragment(new List<IList<string>>(), new int?[0]);
            StringAssert.Contains("colspan=\"3\"", html);
            StringAssert.DoesNotContain("report-photo-col am-photo-col", html);
        }

        [Test]
        public void WideReport_PhotoColumnHasItsOwnColumnWidth()
        {
            var headers = new[] { "Tag", "Name", "A", "B", "C", "D", "E" };
            var rows = new List<IList<string>> { new[] { "T-1", "Desk", "1", "2", "3", "4", "5" } };
            var html = ReportHtmlBuilder.BuildReportFragment("R", "S", "#0d6efd", "t", "C", "p", "f",
                new List<ReportStatCard>(), headers, rows, "n", null, new int?[] { 7 });
            StringAssert.Contains("<colgroup><col class=\"report-photo-col\" style=\"width:52px\" />", html);
        }

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "AssetManagementModule.sln")))
            {
                directory = directory.Parent;
            }

            Assert.IsNotNull(directory, "repository root not found");
            return directory.FullName;
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { RepositoryRoot() }.Concat(parts).ToArray()));
        }

        [TestCase("Claims", "Details")]
        [TestCase("Incidents", "Details")]
        [TestCase("Maintenance", "Details")]
        [TestCase("AuditLogs", "Index")]
        public void DetailScreens_ShowTheAssetThumbnail(string folder, string view)
        {
            var text = Read("src", "AssetManagement.Web", "Views", folder, view + ".cshtml");
            StringAssert.Contains("Html.AssetPhotoThumb(", text);
        }

        [TestCase("PurchaseRequests", "_TargetAssetPickerModal")]
        [TestCase("Suppliers", "_CatalogAssetPickerModal")]
        public void AssetPickerModals_HaveAPhotoColumn(string folder, string view)
        {
            var text = Read("src", "AssetManagement.Web", "Views", folder, view + ".cshtml");
            StringAssert.Contains("Html.AssetPhotoHeader()", text);
        }

        [Test]
        public void PickerScripts_AddAThumbnailToEveryRow_WithTheSharedMarkup()
        {
            var requisition = Read("src", "AssetManagement.Web", "Scripts", "app", "purchase-request-create.js");
            var supplier = Read("src", "AssetManagement.Web", "Scripts", "app", "supplier-create.js");
            foreach (var js in new[] { requisition, supplier })
            {
                StringAssert.Contains("am-asset-thumb is-empty", js);
                StringAssert.Contains("data-am-asset-photo", js);
                StringAssert.Contains("am-photo-col", js);
            }

            StringAssert.Contains("function syncLineThumb(", requisition, "a tagged requisition line shows the asset photo");
            StringAssert.Contains("am-asset-thumb--sm", requisition);
        }

        [Test]
        public void NoCopyOfThePhotoScript_AndNoNewPhotoEndpoint()
        {
            var scripts = Path.Combine(RepositoryRoot(), "src", "AssetManagement.Web", "Scripts");
            var photoScripts = Directory.GetFiles(scripts, "*.js", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("AmAssetPhoto = {")).ToList();
            Assert.AreEqual(1, photoScripts.Count, "one asset photo script, no copies");

            var controllers = Directory.GetFiles(Path.Combine(RepositoryRoot(), "src", "AssetManagement.Web", "Controllers"), "*.cs")
                .Where(f => File.ReadAllText(f).Contains("AssetPhotoService")).Select(Path.GetFileName).ToList();
            CollectionAssert.AreEquivalent(new[] { "AssetPhotosController.cs" }, controllers, "the photo service is only used by the company-scoped photo controller");
        }

        [Test]
        public void ReportService_PassesAssetIds_ToTheHtmlBuilder_ForTheAssetReports()
        {
            var service = Read("src", "AssetManagement.Application", "Services", "ReportDocumentService.cs");
            StringAssert.Contains("context.RowAssetIds", service);
            Assert.GreaterOrEqual(service.Split(new[] { "RowAssetIds = rowAssetIds," }, StringSplitOptions.None).Length - 1, 7,
                "asset register, custody movement, pending approvals, general ledger, warranty, insurance, depreciation");
            var pdf = Read("src", "AssetManagement.Web", "Scripts", "app", "document-pdf.js");
            StringAssert.Contains(".report-photo-col", pdf);
        }
    }
}
