using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Web.Controllers;
using AssetManagement.Web.Filters;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-12-28 (NANOSEC M1): AssetPhotosController needs Assets.View, and it serves photos only for assets that
    /// AssetService.GetById lets the signed-in user open (same company and department / custodian / approver scope).
    /// </summary>
    [TestFixture]
    public class AssetPhotoAccessTests
    {
        private IDependencyResolver _previous;
        private Mock<IAssetPhotoService> _photos;
        private Mock<IAssetService> _assets;
        private Mock<IFileStorageProvider> _storage;
        private readonly List<int> _summaryRequests = new List<int>();

        [SetUp]
        public void SetUp()
        {
            _previous = DependencyResolver.Current;
            _summaryRequests.Clear();
            _photos = new Mock<IAssetPhotoService>();
            _assets = new Mock<IAssetService>();
            _storage = new Mock<IFileStorageProvider>();

            // Asset 5 is in the user's scope; asset 6 is not (GetById returns null, as for another department or company).
            _assets.Setup(a => a.GetById(5)).Returns(new AssetDetailsVm());
            _assets.Setup(a => a.GetById(6)).Returns((AssetDetailsVm)null);

            _photos.Setup(p => p.GetPhotoSummaries(It.IsAny<IEnumerable<int>>()))
                .Returns((IEnumerable<int> ids) =>
                {
                    var result = new Dictionary<int, AssetPhotoSummary>();
                    foreach (var id in ids)
                    {
                        _summaryRequests.Add(id);
                        result[id] = new AssetPhotoSummary { AssetId = id, PrimaryDocumentId = 70 + id, PhotoCount = 1 };
                    }

                    return result;
                });
            _photos.Setup(p => p.GetPhotos(It.IsAny<int>()))
                .Returns((int id) => new List<AssetPhotoRef> { Photo(id) });
            _photos.Setup(p => p.GetPhoto(It.IsAny<int>(), It.IsAny<int>()))
                .Returns((int id, int doc) => doc == 70 + id ? Photo(id) : null);
            _photos.Setup(p => p.GetPrimaryPhoto(It.IsAny<int>()))
                .Returns((int id) => Photo(id));
            _storage.Setup(s => s.OpenRead(It.IsAny<string>())).Returns(() => new MemoryStream(new byte[] { 1, 2, 3 }));

            var resolver = new Mock<IDependencyResolver>();
            resolver.Setup(r => r.GetService(typeof(IAssetPhotoService))).Returns(_photos.Object);
            resolver.Setup(r => r.GetService(typeof(IAssetService))).Returns(_assets.Object);
            resolver.Setup(r => r.GetService(typeof(IFileStorageProvider))).Returns(_storage.Object);
            resolver.Setup(r => r.GetServices(It.IsAny<Type>())).Returns(Enumerable.Empty<object>());
            DependencyResolver.SetResolver(resolver.Object);
        }

        [TearDown]
        public void TearDown()
        {
            DependencyResolver.SetResolver(_previous);
        }

        private static AssetPhotoRef Photo(int assetId)
        {
            return new AssetPhotoRef
            {
                AssetId = assetId,
                DocumentId = 70 + assetId,
                FilePath = "photos/" + assetId + ".png",
                ContentType = "image/png",
                DocumentType = "Asset photo"
            };
        }

        private static AssetPhotosController Controller()
        {
            var controller = new AssetPhotosController();
            var http = new Mock<HttpContextBase>();
            var response = new Mock<HttpResponseBase>();
            response.Setup(r => r.Cache).Returns(new Mock<HttpCachePolicyBase>().Object);
            http.Setup(h => h.Response).Returns(response.Object);
            controller.ControllerContext = new ControllerContext(http.Object, new RouteData(), controller);
            return controller;
        }

        [Test]
        public void Controller_RequiresAssetsView_LikeAssetsController()
        {
            var photoPermission = typeof(AssetPhotosController)
                .GetCustomAttributes(typeof(PermissionAuthorizeAttribute), true)
                .Cast<PermissionAuthorizeAttribute>()
                .ToList();
            Assert.AreEqual(1, photoPermission.Count, "AssetPhotosController must carry one PermissionAuthorize attribute");

            var assetsPermission = typeof(AssetsController)
                .GetCustomAttributes(typeof(PermissionAuthorizeAttribute), true)
                .Cast<PermissionAuthorizeAttribute>()
                .Single();
            var field = typeof(PermissionAuthorizeAttribute).GetField("_permissionCode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.AreEqual("Assets.View", field.GetValue(assetsPermission));
            Assert.AreEqual(field.GetValue(assetsPermission), field.GetValue(photoPermission[0]), "same permission as AssetsController");
        }

        [Test]
        public void Index_LeavesOutAssetsOutsideTheUsersScope()
        {
            var result = Controller().Index("5,6") as JsonResult;
            Assert.IsNotNull(result);
            CollectionAssert.AreEqual(new[] { 5 }, _summaryRequests, "only the asset in scope is looked up");
            _assets.Verify(a => a.GetById(6), Times.Once());
        }

        [Test]
        public void List_ReturnsNoPhotos_ForAnAssetOutsideTheUsersScope()
        {
            var result = Controller().List(6) as JsonResult;
            Assert.IsNotNull(result);
            _photos.Verify(p => p.GetPhotos(It.IsAny<int>()), Times.Never());

            var allowed = Controller().List(5) as JsonResult;
            Assert.IsNotNull(allowed);
            _photos.Verify(p => p.GetPhotos(5), Times.Once());
        }

        [Test]
        public void ThumbAndFull_Return404_ForAnAssetOutsideTheUsersScope()
        {
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Thumb(6, null, null));
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Thumb(6, 76, 76));
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Full(6, null, null));
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Full(6, 76, 76));
            _photos.Verify(p => p.GetPhoto(It.IsAny<int>(), It.IsAny<int>()), Times.Never());
            _photos.Verify(p => p.GetPrimaryPhoto(It.IsAny<int>()), Times.Never());
            _storage.Verify(s => s.OpenRead(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void Full_ServesThePhoto_ForAnAssetInTheUsersScope()
        {
            var result = Controller().Full(5, 75, 75) as FileContentResult;
            Assert.IsNotNull(result);
            Assert.AreEqual("image/png", result.ContentType);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, result.FileContents);
        }

        [Test]
        public void EveryRead_FailsClosed_WhenTheAssetServiceIsMissing()
        {
            var resolver = new Mock<IDependencyResolver>();
            resolver.Setup(r => r.GetService(typeof(IAssetPhotoService))).Returns(_photos.Object);
            resolver.Setup(r => r.GetService(typeof(IFileStorageProvider))).Returns(_storage.Object);
            resolver.Setup(r => r.GetServices(It.IsAny<Type>())).Returns(Enumerable.Empty<object>());
            DependencyResolver.SetResolver(resolver.Object);

            Controller().Index("5");
            Controller().List(5);
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Thumb(5, null, null));
            Assert.IsInstanceOf<HttpNotFoundResult>(Controller().Full(5, null, null));
            Assert.AreEqual(0, _summaryRequests.Count);
            _photos.Verify(p => p.GetPhotos(It.IsAny<int>()), Times.Never());
            _photos.Verify(p => p.GetPrimaryPhoto(It.IsAny<int>()), Times.Never());
        }
    }
}
