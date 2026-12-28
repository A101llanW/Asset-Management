using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Infrastructure.Repositories;
using AssetManagement.Tests.Helpers;
using AssetManagement.Web.Helpers;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-12-08 asset photo column (Allan): a small photo in every asset list and the full photo in a pop-up.
    /// The photo is the newest "Asset photo..." image document of the asset, read only inside the user's company.
    /// 2026-12-08 several photos per asset: all photos (newest first) show in the pop-up slideshow.
    /// </summary>
    [TestFixture]
    public class AssetPhotoTests
    {
        private sealed class RecordingPhotoRepository : IAssetPhotoRepository
        {
            public readonly List<int> OrganizationIds = new List<int>();
            public readonly List<IList<int>> Requests = new List<IList<int>>();
            public readonly List<int> MaxPerAsset = new List<int>();
            public IDictionary<int, IList<AssetPhotoRef>> Result = new Dictionary<int, IList<AssetPhotoRef>>();

            public IDictionary<int, IList<AssetPhotoRef>> FindPhotos(int organizationId, IList<int> assetIds, int maxPerAsset)
            {
                OrganizationIds.Add(organizationId);
                Requests.Add(assetIds.ToList());
                MaxPerAsset.Add(maxPerAsset);
                return Result;
            }

            public void Set(int assetId, params AssetPhotoRef[] photos)
            {
                Result[assetId] = photos.ToList();
            }
        }

        private static AssetPhotoRef Photo(int assetId, int documentId, string type = "Asset photo", string contentType = "image/jpeg")
        {
            return new AssetPhotoRef
            {
                AssetId = assetId,
                DocumentId = documentId,
                FilePath = "assets/" + assetId + "/photo.jpg",
                ContentType = contentType,
                DocumentType = type,
                UploadedAt = new DateTime(2026, 12, 8)
            };
        }

        [Test]
        public void ParseAssetIds_KeepsPositiveDistinctIdsInOrder()
        {
            CollectionAssert.AreEqual(new[] { 12, 15, 3 }, AssetPhotoRules.ParseAssetIds("12, 15,15,x,-3,0, 3"));
            CollectionAssert.IsEmpty(AssetPhotoRules.ParseAssetIds(null));
            CollectionAssert.IsEmpty(AssetPhotoRules.ParseAssetIds("  "));
        }

        [Test]
        public void NormalizeAssetIds_CapsTheRequestSize()
        {
            var ids = AssetPhotoRules.NormalizeAssetIds(Enumerable.Range(1, 500));
            Assert.AreEqual(AssetPhotoRules.MaxIdsPerRequest, ids.Count);
            Assert.AreEqual(1, ids.First());
        }

        [TestCase("desk.jpg", "image/jpeg", 1024, null)]
        [TestCase("desk.JPEG", "image/jpeg", 1024, null)]
        [TestCase("desk.png", "image/png", 1024, null)]
        [TestCase("desk.gif", "", 1024, null)]
        [TestCase("desk.pdf", "application/pdf", 1024, "The photo must be a JPG, PNG or GIF image.")]
        [TestCase("desk.jpg", "application/octet-stream", 1024, "The photo must be a JPG, PNG or GIF image.")]
        [TestCase("desk", "image/jpeg", 1024, "The photo must be a JPG, PNG or GIF image.")]
        [TestCase("desk.jpg", "image/jpeg", 0, "The photo file is empty.")]
        [TestCase("desk.jpg", "image/jpeg", 5L * 1024 * 1024 + 1, "The photo is larger than 5 MB. Use a smaller photo.")]
        public void ValidateUpload_AllowsOnlySmallImages(string fileName, string contentType, long length, string expected)
        {
            Assert.AreEqual(expected, AssetPhotoRules.ValidateUpload(fileName, contentType, length));
        }

        [Test]
        public void ContentTypeForFileName_UsesTheExtension()
        {
            Assert.AreEqual("image/jpeg", AssetPhotoRules.ContentTypeForFileName("a.JPG"));
            Assert.AreEqual("image/png", AssetPhotoRules.ContentTypeForFileName("a.png"));
            Assert.AreEqual("image/gif", AssetPhotoRules.ContentTypeForFileName("a.gif"));
            Assert.IsNull(AssetPhotoRules.ContentTypeForFileName("a.exe"));
        }

        [TestCase(4000, 3000, 160, 160, 120)]
        [TestCase(3000, 4000, 160, 120, 160)]
        [TestCase(100, 50, 160, 100, 50)]
        [TestCase(1601, 1, 1600, 1600, 1)]
        public void FitWithin_ScalesDownAndKeepsTheShape(int width, int height, int max, int expectedWidth, int expectedHeight)
        {
            int w;
            int h;
            AssetPhotoRules.FitWithin(width, height, max, out w, out h);
            Assert.AreEqual(expectedWidth, w);
            Assert.AreEqual(expectedHeight, h);
        }

        [Test]
        public void IsServable_OnlyAssetPhotoImages()
        {
            Assert.IsTrue(AssetPhotoRules.IsServable(Photo(1, 10)));
            Assert.IsTrue(AssetPhotoRules.IsServable(Photo(1, 10, "Asset photo - front")));
            Assert.IsFalse(AssetPhotoRules.IsServable(Photo(1, 10, "Serial plate photo")));
            Assert.IsFalse(AssetPhotoRules.IsServable(Photo(1, 10, "Asset photo", "application/pdf")));
            Assert.IsFalse(AssetPhotoRules.IsServable(Photo(1, 0)));
            Assert.IsFalse(AssetPhotoRules.IsServable(null));
        }

        [Test]
        public void Service_ReadsOnlyTheCurrentCompany()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 77));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 21));

            var versions = service.GetPhotoVersions(new[] { 5, 6, 5, -1 });

            CollectionAssert.AreEqual(new[] { 21 }, repository.OrganizationIds);
            CollectionAssert.AreEqual(new[] { 5, 6 }, repository.Requests.Single());
            Assert.AreEqual(1, versions.Count);
            Assert.AreEqual(77, versions[5]);
        }

        [Test]
        public void Service_WithoutCompany_ReturnsNothingAndDoesNotQuery()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 77));
            var scope = new Mock<IOrganizationScopeService>();
            scope.Setup(x => x.GetCurrentOrganizationId()).Returns((int?)null);
            var service = new AssetPhotoService(repository, scope.Object);

            Assert.AreEqual(0, service.GetPhotoVersions(new[] { 5 }).Count);
            Assert.IsNull(service.GetPrimaryPhoto(5));
            Assert.AreEqual(0, repository.OrganizationIds.Count);
        }

        [Test]
        public void Service_DropsRowsThatAreNotServableOrNotRequested()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 77, "Location photo"));
            repository.Set(6, Photo(6, 78, "Asset photo", "text/html"));
            repository.Set(7, Photo(8, 79));
            repository.Set(9, Photo(9, 80));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 3));

            var versions = service.GetPhotoVersions(new[] { 5, 6, 7 });

            Assert.AreEqual(0, versions.Count);
            Assert.IsNull(service.GetPrimaryPhoto(0));
            Assert.IsNotNull(service.GetPrimaryPhoto(9), "Asset 9 has a valid photo when it is asked for.");
        }

        [Test]
        public void Service_GetPrimaryPhoto_ReturnsThePhotoOfThatAsset()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(9, Photo(9, 80));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 3));

            var photo = service.GetPrimaryPhoto(9);

            Assert.IsNotNull(photo);
            Assert.AreEqual(80, photo.DocumentId);
            CollectionAssert.AreEqual(new[] { 9 }, repository.Requests.Single());
        }

        [Test]
        public void RepositorySql_IsParameterisedAndCompanyScoped()
        {
            var sql = AssetPhotoRepository.BuildSql(3);

            StringAssert.Contains("doc.[AssetId] IN (@a0, @a1, @a2)", sql);
            StringAssert.Contains("doc.[OrganizationId] = @OrganizationId", sql);
            StringAssert.Contains("a.[OrganizationId] = @OrganizationId", sql);
            StringAssert.Contains("doc.[IsActive] = 1", sql);
            StringAssert.Contains("LIKE 'Asset photo%'", sql);
            StringAssert.Contains("ORDER BY doc.[UploadedAt] DESC, doc.[Id] DESC", sql);
            StringAssert.Contains("ph.PhotoRank <= @MaxPhotos", sql);
            StringAssert.DoesNotContain("PhotoRank = 1", sql);
            Assert.Throws<ArgumentOutOfRangeException>(() => AssetPhotoRepository.BuildSql(0));
        }

        [Test]
        public void Summaries_CountAllPhotos_AndUseTheNewestAsTheListPhoto()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 90), Photo(5, 85), Photo(5, 77));
            repository.Set(6, Photo(6, 60));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 21));

            var summaries = service.GetPhotoSummaries(new[] { 5, 6, 7 });

            Assert.AreEqual(2, summaries.Count);
            Assert.AreEqual(90, summaries[5].PrimaryDocumentId);
            Assert.AreEqual(3, summaries[5].PhotoCount);
            Assert.AreEqual(1, summaries[6].PhotoCount);
            Assert.AreEqual(90, service.GetPhotoVersions(new[] { 5 })[5]);
            CollectionAssert.AreEqual(new[] { AssetPhotoRules.MaxPhotosPerAsset }, repository.MaxPerAsset.Distinct());
            CollectionAssert.AreEqual(new[] { 21 }, repository.OrganizationIds.Distinct());
        }

        [Test]
        public void GetPhotos_KeepsTheOrder_AndDropsBadOrRepeatedRows()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 90), Photo(5, 89, "Serial plate photo"), Photo(5, 90), Photo(6, 88), Photo(5, 87, "Asset photo", "application/pdf"), Photo(5, 80));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 3));

            var photos = service.GetPhotos(5);

            CollectionAssert.AreEqual(new[] { 90, 80 }, photos.Select(x => x.DocumentId));
            Assert.AreEqual(90, service.GetPrimaryPhoto(5).DocumentId);
            Assert.AreEqual(2, service.GetPhotoSummaries(new[] { 5 })[5].PhotoCount);
        }

        [Test]
        public void GetPhotos_ShowsAtMostTheSlideshowLimit()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Enumerable.Range(1, AssetPhotoRules.MaxPhotosPerAsset + 5).Select(i => Photo(5, 1000 - i)).ToArray());
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 3));

            Assert.AreEqual(AssetPhotoRules.MaxPhotosPerAsset, service.GetPhotos(5).Count);
        }

        [Test]
        public void GetPhoto_OnlyReturnsAPhotoOfThatAsset()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 90), Photo(5, 80));
            repository.Set(6, Photo(6, 70));
            var service = new AssetPhotoService(repository, new FakeOrganizationScopeService(organizationId: 3));

            Assert.AreEqual(80, service.GetPhoto(5, 80).DocumentId);
            Assert.IsNull(service.GetPhoto(5, 70), "Document 70 belongs to asset 6, so asset 5 must not serve it.");
            Assert.IsNull(service.GetPhoto(5, 0));
            Assert.IsNull(service.GetPhoto(0, 90));
        }

        [Test]
        public void GetPhotos_WithoutCompany_ReturnsNothingAndDoesNotQuery()
        {
            var repository = new RecordingPhotoRepository();
            repository.Set(5, Photo(5, 90), Photo(5, 80));
            var scope = new Mock<IOrganizationScopeService>();
            scope.Setup(x => x.GetCurrentOrganizationId()).Returns((int?)null);
            var service = new AssetPhotoService(repository, scope.Object);

            Assert.AreEqual(0, service.GetPhotos(5).Count);
            Assert.IsNull(service.GetPhoto(5, 80));
            Assert.AreEqual(0, service.GetPhotoSummaries(new[] { 5 }).Count);
            Assert.AreEqual(0, repository.OrganizationIds.Count);
        }

        [Test]
        public void ValidateUploadCount_AllowsUpToTheLimit()
        {
            Assert.IsNull(AssetPhotoRules.ValidateUploadCount(0));
            Assert.IsNull(AssetPhotoRules.ValidateUploadCount(AssetPhotoRules.MaxPhotosPerUpload));
            Assert.AreEqual("Add at most 10 photos at a time.", AssetPhotoRules.ValidateUploadCount(AssetPhotoRules.MaxPhotosPerUpload + 1));
        }

        [Test]
        public void UploadOrder_StoresTheFirstPickedPhotoLast_SoItIsTheListPhoto()
        {
            CollectionAssert.AreEqual(new[] { "c", "b", "a" }, AssetPhotoRules.UploadOrder(new[] { "a", "b", "c" }));
            CollectionAssert.IsEmpty(AssetPhotoRules.UploadOrder<string>(null));
        }

        [Test]
        public void ThumbMarkup_ShowsAPlaceholderAndEncodesTheName()
        {
            var markup = AssetPhotoHtmlHelpers.BuildThumbMarkup(42, "Desk \"A\" <b>", AssetPhotoThumbSize.Normal);

            StringAssert.Contains("data-am-asset-photo=\"42\"", markup);
            StringAssert.Contains("is-empty", markup);
            StringAssert.Contains("<svg", markup);
            StringAssert.DoesNotContain("<b>", markup);
            StringAssert.DoesNotContain("<img", markup);
        }

        [Test]
        public void ThumbMarkup_WithoutAsset_HasNoPhotoLookup()
        {
            var markup = AssetPhotoHtmlHelpers.BuildThumbMarkup(null, "x", AssetPhotoThumbSize.Large);

            StringAssert.Contains("is-none", markup);
            StringAssert.Contains("am-asset-thumb--lg", markup);
            StringAssert.DoesNotContain("data-am-asset-photo", markup);
        }

        [Test]
        [Platform("Win")]
        public void Resizer_MakesASmallJpeg()
        {
            byte[] png;
            using (var bitmap = new Bitmap(400, 200))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            {
                graphics.Clear(Color.SteelBlue);
                bitmap.Save(stream, ImageFormat.Png);
                png = stream.ToArray();
            }

            var thumbnail = AssetPhotoImageResizer.TryResizeToJpeg(png, AssetPhotoRules.ThumbnailEdge);

            Assert.IsNotNull(thumbnail);
            using (var stream = new MemoryStream(thumbnail))
            using (var image = Image.FromStream(stream))
            {
                Assert.AreEqual(ImageFormat.Jpeg.Guid, image.RawFormat.Guid);
                Assert.AreEqual(160, image.Width);
                Assert.AreEqual(80, image.Height);
            }
        }

        [Test]
        [Platform("Win")]
        public void Resizer_NotAnImage_ReturnsNull()
        {
            Assert.IsNull(AssetPhotoImageResizer.TryResizeToJpeg(new byte[] { 1, 2, 3, 4, 5 }, 160));
            Assert.IsNull(AssetPhotoImageResizer.TryResizeToJpeg(null, 160));
        }
    }
}
